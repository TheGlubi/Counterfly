/*
 * FlySim: the native connectome step of FlyWire Arena (like RocketSim for Rocket League bots).
 *
 * It runs exactly the equations of Brain.Step in src/Neural.cs, in the same order of operations,
 * so a FlySim brain and a managed Brain end every step with the same bits. src/FlySim.cs proves
 * that at startup on the machine it runs on and falls back to the managed step if anything differs.
 *
 * Speed comes from three things that do not change any result:
 *   - neurons are renumbered so the busiest ones sit together in memory (src/FlySim.cs builds the
 *     renumbered graph; the order of every operation stays the original one),
 *   - one spike's targets are all different neurons, so 16 of them are updated at once with AVX-512
 *     gathers and scatters (each lane does the same double-precision maths as the scalar code),
 *   - no managed list bookkeeping.
 *
 * Build: native/build.sh  (libflysim.so for Mono on Linux, flysim.dll for .NET on Windows / Wine).
 * The library has no C runtime dependency: all memory belongs to the managed caller.
 */
#include <stdint.h>
#include <stddef.h>

#if defined(_WIN32)
#define FS_EXPORT __declspec(dllexport)
int _fltused = 0;
/* The DLL links without a C runtime; the compiler may still emit calls to these. */
void *memset(void *d, int c, size_t n) { unsigned char *p = d; while (n--) *p++ = (unsigned char)c; return d; }
void *memcpy(void *d, const void *s, size_t n) { unsigned char *p = d; const unsigned char *q = s; while (n--) *p++ = *q++; return d; }
void *memmove(void *d, const void *s, size_t n) {
    unsigned char *p = d; const unsigned char *q = s;
    if (p < q) while (n--) *p++ = *q++; else { p += n; q += n; while (n--) *--p = *--q; }
    return d;
}
#else
#define FS_EXPORT __attribute__((visibility("default")))
#endif

#define FS_VERSION 1
#define TABLE 4097 /* Brain.Ev / Brain.Eg length: decay is exact up to 4096 ticks, zero after */

typedef struct { float V, G; int32_t Last; } fs_cell; /* Brain.Cell */

/* Mirrors FlySim.State in src/FlySim.cs (sequential layout, natural alignment). */
typedef struct {
    int32_t Tick, Nw, Nr0, Nr1, WindowSpikes, Disconnect;
    uint32_t Rng;
    int32_t Mode; /* 0 = fastest available, 1 = scalar only */
    int64_t TotalSpikes;
    double Signal[6];
    int32_t HasCue, Pad;
    double Cue[6];  /* sensory drive per channel, used when HasCue != 0 */
} fs_state;

typedef struct {
    int32_t n;
    const int32_t *off, *post; const float *w;
    const double *ev, *eg;
    const int32_t *drive, *read; /* 6 x 64 and 6 x 16, renumbered */
    fs_state *s; fs_cell *c; uint8_t *watching; int32_t *watch; int32_t *ring[2];
    int64_t *touch; /* optional: deliveries per target (used to choose the neuron order) */
} fs_ctx;

static inline double rnd(fs_state *s) { /* Brain.Random01 */
    uint32_t x = s->Rng; x ^= x << 13; x ^= x >> 17; x ^= x << 5; s->Rng = x; return x / 4294967296.0;
}
static inline void advance(const fs_ctx *k, fs_cell *c, int32_t tick) { /* Brain.Advance */
    int32_t n = tick - c->Last;
    if (n <= 0) return;
    if (n >= TABLE) { c->V = c->G = 0; }
    else {
        double vm = k->ev[n], gs = k->eg[n];
        c->V = (float)(c->V * vm + c->G * (vm - gs) / 3.0);
        c->G = (float)(c->G * gs);
    }
    c->Last = tick;
}
static inline void fire(fs_ctx *k, int32_t i, int32_t tick) { /* Brain.Fire */
    fs_cell *c = &k->c[i];
    c->V = c->G = 0; c->Last = tick + 2;
    int r = tick & 1; int32_t *nr = r ? &k->s->Nr1 : &k->s->Nr0;
    k->ring[r][(*nr)++] = i;
    k->s->WindowSpikes++; k->s->TotalSpikes++;
}
static inline void watch_add(fs_ctx *k, int32_t t) {
    if (!k->watching[t]) { k->watching[t] = 1; k->watch[k->s->Nw++] = t; }
}

/* Brain.AddCurrent for every outgoing connection of the arriving spikes, in their original order. */
static void deliver_scalar(fs_ctx *k, const int32_t *ring, int32_t arrivals, int32_t tick) {
    fs_cell *C = k->c;
    for (int32_t j = 0; j < arrivals; j++) {
        int32_t src = ring[j], end = k->off[src + 1];
        for (int32_t e = k->off[src]; e < end; e++) {
            int32_t t = k->post[e];
            if (k->touch) k->touch[t]++;
            fs_cell *c = &C[t];
            if (c->Last > tick) continue;
            advance(k, c, tick);
            float g = c->G + k->w[e];
            if (g > 20000.f) g = 20000.f; else if (g < -20000.f) g = -20000.f;
            c->G = g;
            if (g > 7) watch_add(k, t);
        }
    }
}

#if defined(__x86_64__) || defined(_M_X64)
#include <immintrin.h>
#include <cpuid.h>
#define FS_AVX512 __attribute__((target("avx512f,avx512dq,avx512bw,avx512vl")))

static int has_avx512(void) {
    unsigned a, b, c, d;
    if (!__get_cpuid(1, &a, &b, &c, &d) || !(c & (1u << 27))) return 0; /* OSXSAVE */
    unsigned lo, hi; __asm__ volatile("xgetbv" : "=a"(lo), "=d"(hi) : "c"(0));
    if ((lo & 0xE6) != 0xE6) return 0; /* the OS saves XMM, YMM, opmask and all ZMM state */
    if (!__get_cpuid_count(7, 0, &a, &b, &c, &d)) return 0;
    return (b & (1u << 16)) && (b & (1u << 17)) && (b & (1u << 30)) && (b & (1u << 31)); /* F DQ BW VL */
}

/* One spike's targets are distinct, so 16 of them can be updated at once. Every lane computes
   what deliver_scalar computes for that connection; lanes never touch the same cell. */
FS_AVX512 static void deliver_avx512(fs_ctx *k, const int32_t *ring, int32_t arrivals, int32_t tick) {
    fs_cell *C = k->c;
    const __m512i vT = _mm512_set1_epi32(tick), lim = _mm512_set1_epi32(TABLE), zero = _mm512_setzero_si512(), three_i = _mm512_set1_epi32(3);
    const __m512d three = _mm512_set1_pd(3.0), one = _mm512_set1_pd(1.0);
    const __m512 hi = _mm512_set1_ps(20000.f), lo = _mm512_set1_ps(-20000.f), seven = _mm512_set1_ps(7.f), fzero = _mm512_setzero_ps();
    for (int32_t j = 0; j < arrivals; j++) {
        int32_t src = ring[j], first = k->off[src], cnt = k->off[src + 1] - first;
        const int32_t *post = k->post + first; const float *w = k->w + first;
        for (int32_t q = 0; q < cnt; q += 16) {
            __mmask16 live = cnt - q >= 16 ? (__mmask16)0xFFFF : (__mmask16)((1u << (cnt - q)) - 1);
            __m512i t = _mm512_maskz_loadu_epi32(live, post + q);
            __m512 wv = _mm512_maskz_loadu_ps(live, w + q);
            __m512i t3 = _mm512_mullo_epi32(t, three_i);
            __m512i last = _mm512_mask_i32gather_epi32(zero, live, t3, (const int *)C + 2, 4);
            __m512i n = _mm512_sub_epi32(vT, last);
            __mmask16 ok = _mm512_mask_cmpge_epi32_mask(live, n, zero); /* not refractory */
            if (!ok) continue;
            __m512 V = _mm512_mask_i32gather_ps(fzero, ok, t3, (const float *)C, 4);
            __m512 G = _mm512_mask_i32gather_ps(fzero, ok, t3, (const float *)C + 1, 4);
            __mmask16 adv = _mm512_mask_cmpgt_epi32_mask(ok, n, zero);
            __mmask16 far = _mm512_mask_cmpge_epi32_mask(adv, n, lim);
            __mmask16 mid = adv & (__mmask16)~far;
            __m512 nv = V, ng = G;
            if (mid) {
                __m512i m = _mm512_min_epi32(n, lim);
                __m256i mlo = _mm512_castsi512_si256(m), mhi = _mm512_extracti64x4_epi64(m, 1);
                __mmask8 klo = (__mmask8)mid, khi = (__mmask8)(mid >> 8);
                __m512d vm0 = _mm512_mask_i32gather_pd(one, klo, mlo, k->ev, 8), gs0 = _mm512_mask_i32gather_pd(one, klo, mlo, k->eg, 8);
                __m512d vm1 = _mm512_mask_i32gather_pd(one, khi, mhi, k->ev, 8), gs1 = _mm512_mask_i32gather_pd(one, khi, mhi, k->eg, 8);
                __m512d V0 = _mm512_cvtps_pd(_mm512_castps512_ps256(V));
                __m512d V1 = _mm512_cvtps_pd(_mm256_castpd_ps(_mm512_extractf64x4_pd(_mm512_castps_pd(V), 1)));
                __m512d G0 = _mm512_cvtps_pd(_mm512_castps512_ps256(G));
                __m512d G1 = _mm512_cvtps_pd(_mm256_castpd_ps(_mm512_extractf64x4_pd(_mm512_castps_pd(G), 1)));
                /* V*vm + G*(vm-gs)/3.0 and G*gs, in double, then rounded to float: as in Advance */
                __m512d v0 = _mm512_add_pd(_mm512_mul_pd(V0, vm0), _mm512_div_pd(_mm512_mul_pd(G0, _mm512_sub_pd(vm0, gs0)), three));
                __m512d v1 = _mm512_add_pd(_mm512_mul_pd(V1, vm1), _mm512_div_pd(_mm512_mul_pd(G1, _mm512_sub_pd(vm1, gs1)), three));
                __m512 vv = _mm512_insertf32x8(_mm512_castps256_ps512(_mm512_cvtpd_ps(v0)), _mm512_cvtpd_ps(v1), 1);
                __m512 gg = _mm512_insertf32x8(_mm512_castps256_ps512(_mm512_cvtpd_ps(_mm512_mul_pd(G0, gs0))), _mm512_cvtpd_ps(_mm512_mul_pd(G1, gs1)), 1);
                nv = _mm512_mask_mov_ps(nv, mid, vv); ng = _mm512_mask_mov_ps(ng, mid, gg);
            }
            nv = _mm512_mask_mov_ps(nv, far, fzero); ng = _mm512_mask_mov_ps(ng, far, fzero);
            __m512 g = _mm512_add_ps(ng, wv);
            g = _mm512_mask_mov_ps(g, _mm512_cmp_ps_mask(g, hi, _CMP_GT_OQ), hi);
            g = _mm512_mask_mov_ps(g, _mm512_cmp_ps_mask(g, lo, _CMP_LT_OQ), lo);
            _mm512_mask_i32scatter_ps((float *)C, ok, t3, nv, 4);
            _mm512_mask_i32scatter_ps((float *)C + 1, ok, t3, g, 4);
            _mm512_mask_i32scatter_epi32((int *)C + 2, ok, t3, vT, 4);
            __mmask16 big = _mm512_mask_cmp_ps_mask(ok, g, seven, _CMP_GT_OQ);
            if (big) { /* watch list appends in connection order, as AddCurrent does */
                int32_t tt[16]; _mm512_storeu_si512(tt, t); unsigned bits = big;
                while (bits) { int l = __builtin_ctz(bits); bits &= bits - 1; watch_add(k, tt[l]); }
            }
        }
    }
}
static int cpu_avx512 = -1;
#endif

FS_EXPORT int32_t fs_version(void) { return FS_VERSION; }

/* 1 when the AVX-512 path runs on this CPU. */
FS_EXPORT int32_t fs_features(void) {
#if defined(__x86_64__) || defined(_M_X64)
    if (cpu_avx512 < 0) cpu_avx512 = has_avx512();
    return cpu_avx512;
#else
    return 0;
#endif
}

/* `steps` calls of Brain.Step(cue), with cue = s->Cue, or null when s->HasCue is 0. */
FS_EXPORT void fs_step(int32_t n, const int32_t *off, const int32_t *post, const float *w,
                       const double *ev, const double *eg, const int32_t *drive, const int32_t *read,
                       fs_state *s, fs_cell *cells, uint8_t *watching, int32_t *watch,
                       int32_t *ring0, int32_t *ring1, int64_t *touch, int32_t steps) {
    const double *cue = s->HasCue ? s->Cue : 0;
    fs_ctx k = {n, off, post, w, ev, eg, drive, read, s, cells, watching, watch, {ring0, ring1}, touch};
#if defined(__x86_64__) || defined(_M_X64)
    int wide = s->Mode == 0 && !touch && fs_features();
#endif
    for (int32_t step = 0; step < steps; step++) {
        int32_t tick = ++s->Tick;
        int r = tick & 1;
        int32_t *ring = k.ring[r], *nr = r ? &s->Nr1 : &s->Nr0;
        int32_t arrivals = *nr;
        /* Integrate to the boundary and detect spikes: the watch list, last entry first. */
        for (int32_t j = s->Nw - 1; j >= 0; j--) {
            int32_t i = watch[j]; fs_cell *c = &cells[i];
            advance(&k, c, tick);
            if (c->V > 7) fire(&k, i, tick);
            if (c->G <= 7 || c->Last > tick) { watching[i] = 0; watch[j] = watch[--s->Nw]; }
        }
        /* Deliver the spikes fired two ticks ago. */
        if (!s->Disconnect) {
#if defined(__x86_64__) || defined(_M_X64)
            if (wide) deliver_avx512(&k, ring, arrivals, tick); else
#endif
            deliver_scalar(&k, ring, arrivals, tick);
        }
        for (int32_t j = arrivals; j < *nr; j++) ring[j - arrivals] = ring[j];
        *nr -= arrivals;
        /* Sensory drive: one draw per drive neuron, always. */
        if (cue) for (int ch = 0; ch < 6; ch++) {
            double p = cue[ch] * .14;
            for (int q = 0; q < 64; q++) {
                int32_t i = drive[ch * 64 + q];
                if (rnd(s) < p && cells[i].Last <= tick) fire(&k, i, tick);
            }
        }
        /* Readouts: 30 ms moving average of the 16 readout neurons per channel. */
        for (int ch = 0; ch < 6; ch++) {
            double sum = 0;
            for (int q = 0; q < 16; q++) {
                fs_cell *c = &cells[read[ch * 16 + q]];
                advance(&k, c, tick);
                double x;
                if (c->Last > tick) x = 1;
                else { double y = c->V / 7.0; double m = 1 < y ? 1 : y; x = 0 > m ? 0 : m; } /* Math.Max(0,Math.Min(1,y)) */
                sum += x;
            }
            s->Signal[ch] += (sum / 16 - s->Signal[ch]) * .0327838995;
        }
    }
}
