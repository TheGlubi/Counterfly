using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;

namespace FlyWireArena {
// FlySim: the native connectome step (native/flysim.c), like RocketSim for Rocket League bots.
// It runs Brain.Step's equations in the same order of operations, so a brain stepped by FlySim
// holds the same bits as one stepped by the managed code: checkpoints, policies and validation
// results move freely between them. The first brain built on a graph runs a self-check that steps
// both engines side by side and compares their full saved state; FlySim is used only if they match.
// Without the library, on a failed check or with FLYSIM=off, every brain uses the managed step.
// FLYSIM=scalar keeps FlySim but skips its AVX-512 path.
[SuppressUnmanagedCodeSecurity] internal static class FlySim {
    [StructLayout(LayoutKind.Sequential)] internal struct Cell { public float V,G; public int Last; }
    [StructLayout(LayoutKind.Sequential)] internal struct State {
        public int Tick,Nw,Nr0,Nr1,WindowSpikes,Disconnect; public uint Rng; public int Mode; public long TotalSpikes;
        public double S0,S1,S2,S3,S4,S5;
        public int HasCue,Pad; public double C0,C1,C2,C3,C4,C5;
    }
    [DllImport("flysim",CallingConvention=CallingConvention.Cdecl)] static extern int fs_version();
    [DllImport("flysim",CallingConvention=CallingConvention.Cdecl)] static extern int fs_features();
    // Every array is pinned for its lifetime and passed as a pointer: no runtime copies anything per call.
    [DllImport("flysim",CallingConvention=CallingConvention.Cdecl)] static extern void fs_step(int n,IntPtr off,IntPtr post,IntPtr w,IntPtr ev,IntPtr eg,
        IntPtr drive,IntPtr read,ref State s,IntPtr cells,IntPtr watching,IntPtr watch,IntPtr ring0,IntPtr ring1,IntPtr touch,int steps);
    static IntPtr Pin(Array a,List<GCHandle> owner){if(a==null)return IntPtr.Zero;var h=GCHandle.Alloc(a,GCHandleType.Pinned);owner.Add(h);return h.AddrOfPinnedObject();}
    static readonly List<GCHandle> tables=new List<GCHandle>();
    static IntPtr ev,eg;

    // The graph renumbered so that the neurons that receive the most spikes sit together in memory.
    // Perm[new]=original index, Inv[original]=new index. Connection order per neuron is unchanged.
    internal sealed class Layout {
        public readonly Graph Graph; public readonly int N;
        public int[] Perm,Inv,Off,Post,Drive,Read; public float[] W; public int Mode;
        internal IntPtr pOff,pPost,pW,pDrive,pRead; readonly List<GCHandle> pins=new List<GCHandle>();
        void PinAll(){pOff=Pin(Off,pins);pPost=Pin(Post,pins);pW=Pin(W,pins);pDrive=Pin(Drive,pins);pRead=Pin(Read,pins);}
        internal void Release(){foreach(var h in pins)h.Free();pins.Clear();}
        internal Layout(Graph g,int[] perm){
            Graph=g;N=g.N;
            if(perm==null){ // original numbering: share the graph's own arrays
                Perm=Inv=new int[N];for(int i=0;i<N;i++)Perm[i]=i;Off=g.Offset;Post=g.Post;W=new float[g.E];
                for(int e=0;e<g.E;e++)W[e]=g.Signed[e]*Brain.WeightMv;
                Drive=new int[6*64];Read=new int[6*16];
                for(int k=0;k<6;k++){Array.Copy(g.Drive[k],0,Drive,k*64,64);Array.Copy(g.Read[k],0,Read,k*16,16);}
                PinAll();return;
            }
            Perm=perm;Inv=new int[N];for(int i=0;i<N;i++)Inv[perm[i]]=i;
            Off=new int[N+1];Post=new int[g.E];W=new float[g.E];
            for(int n=0,at=0;n<N;n++){
                int o=perm[n];
                for(int e=g.Offset[o];e<g.Offset[o+1];e++,at++){Post[at]=Inv[g.Post[e]];W[at]=g.Signed[e]*Brain.WeightMv;}
                Off[n+1]=at;
            }
            Drive=new int[6*64];Read=new int[6*16];
            for(int k=0;k<6;k++){for(int q=0;q<64;q++)Drive[k*64+q]=Inv[g.Drive[k][q]];for(int q=0;q<16;q++)Read[k*16+q]=Inv[g.Read[k][q]];}
            PinAll();
        }
    }

    // The state of one FlySim brain, in renumbered order. Brain keeps Tick, spike counts, the random
    // stream and the readouts in its own public fields; they are copied in and out around each step.
    internal sealed class Core {
        readonly Layout L; readonly Cell[] cells; readonly byte[] watching; readonly int[] watch,ring0,ring1;
        State s; IntPtr pCells,pWatching,pWatch,pRing0,pRing1,pTouch; readonly List<GCHandle> pins=new List<GCHandle>();
        internal Core(Layout l){
            L=l;cells=new Cell[l.N];watching=new byte[l.N];watch=new int[l.N];ring0=new int[2*l.N+2];ring1=new int[2*l.N+2];s.Mode=l.Mode;
            pCells=Pin(cells,pins);pWatching=Pin(watching,pins);pWatch=Pin(watch,pins);pRing0=Pin(ring0,pins);pRing1=Pin(ring1,pins);
        }
        ~Core(){foreach(var h in pins)h.Free();}
        internal void CountTouches(long[] counts){pTouch=Pin(counts,pins);}
        internal int Mode{get{return s.Mode;}set{s.Mode=value;}} // 0 fastest, 1 scalar
        internal void Step(Brain b,double[] cue,int steps){
            s.Tick=b.Tick;s.WindowSpikes=b.WindowSpikes;s.TotalSpikes=b.TotalSpikes;s.Rng=b.Rng;s.Disconnect=b.Disconnect?1:0;
            var x=b.Signal;s.S0=x[0];s.S1=x[1];s.S2=x[2];s.S3=x[3];s.S4=x[4];s.S5=x[5];
            s.HasCue=cue==null?0:1;if(cue!=null){s.C0=cue[0];s.C1=cue[1];s.C2=cue[2];s.C3=cue[3];s.C4=cue[4];s.C5=cue[5];}
            fs_step(L.N,L.pOff,L.pPost,L.pW,ev,eg,L.pDrive,L.pRead,ref s,pCells,pWatching,pWatch,pRing0,pRing1,pTouch,steps);
            b.Tick=s.Tick;b.WindowSpikes=s.WindowSpikes;b.TotalSpikes=s.TotalSpikes;b.Rng=s.Rng;
            x[0]=s.S0;x[1]=s.S1;x[2]=s.S2;x[3]=s.S3;x[4]=s.S4;x[5]=s.S5;
        }
        void Advance(int p,int tick){ // Brain.Advance
            int n=tick-cells[p].Last;
            if(n<=0)return;
            if(n>=Brain.Ev.Length){cells[p].V=cells[p].G=0;}
            else{double vm=Brain.Ev[n],gs=Brain.Eg[n];cells[p].V=(float)(cells[p].V*vm+cells[p].G*(vm-gs)/3.0);cells[p].G=(float)(cells[p].G*gs);}
            cells[p].Last=tick;
        }
        internal void Current(Brain b,int i,float value){ // Brain.AddCurrent
            int p=L.Inv[i];if(cells[p].Last>b.Tick)return;
            Advance(p,b.Tick);
            float g=cells[p].G+value;
            if(g>20000f)g=20000f;else if(g< -20000f)g=-20000f;
            cells[p].G=g;
            if(g>7&&watching[p]==0){watching[p]=1;watch[s.Nw++]=p;}
        }
        internal void Pulse(Brain b,int i){ // Brain.Pulse / Brain.Fire
            int p=L.Inv[i];if(cells[p].Last>b.Tick)return;
            cells[p].V=cells[p].G=0;cells[p].Last=b.Tick+2;
            if(b.Tick%2==0)ring0[s.Nr0++]=p;else ring1[s.Nr1++]=p;
            b.WindowSpikes++;b.TotalSpikes++;
        }
        internal double Voltage(Brain b,int i){int p=L.Inv[i];Advance(p,b.Tick);return cells[p].V;}
        internal void Reset(){Array.Clear(cells,0,cells.Length);Array.Clear(watching,0,watching.Length);s.Nw=s.Nr0=s.Nr1=0;}
        // Same layout as Brain.Save after its header: three columns in original neuron order, the
        // readouts and learning arrays, then the watch list and the two delay rings in original indices.
        internal void Save(BinaryWriter w,Brain b){
            int n=L.N;var column=new float[n];var ticks=new int[n];
            for(int i=0;i<n;i++)column[i]=cells[L.Inv[i]].V;
            Files.ArrayOut(w,column);
            for(int i=0;i<n;i++){var c=cells[L.Inv[i]];column[i]=c.G;ticks[i]=c.Last;}
            foreach(Array a in new Array[]{column,ticks,b.Signal,b.Gain,b.Eligibility})Files.ArrayOut(w,a);
            WriteList(w,watch,s.Nw);WriteList(w,ring0,s.Nr0);WriteList(w,ring1,s.Nr1);
        }
        void WriteList(BinaryWriter w,int[] list,int count){w.Write(count);for(int j=0;j<count;j++)w.Write(L.Perm[list[j]]);}
        internal void Load(BinaryReader r,Brain b){
            int n=L.N;var column=new float[n];var ticks=new int[n];
            Files.ArrayIn(r,column);for(int i=0;i<n;i++)cells[L.Inv[i]].V=column[i];
            Files.ArrayIn(r,column);Files.ArrayIn(r,ticks);
            for(int i=0;i<n;i++){int p=L.Inv[i];cells[p].G=column[i];cells[p].Last=ticks[i];}
            foreach(Array a in new Array[]{b.Signal,b.Gain,b.Eligibility})Files.ArrayIn(r,a);
            s.Nw=ReadList(r,watch,n);s.Nr0=ReadList(r,ring0,2*n);s.Nr1=ReadList(r,ring1,2*n);
            Array.Clear(watching,0,watching.Length);for(int j=0;j<s.Nw;j++)watching[watch[j]]=1;
        }
        int ReadList(BinaryReader r,int[] list,int max){
            int count=r.ReadInt32();if(count<0||count>L.N*2||count>max)throw new InvalidDataException();
            for(int j=0;j<count;j++){int i=r.ReadInt32();if(i<0||i>=L.N)throw new InvalidDataException();list[j]=L.Inv[i];}
            return count;
        }
    }

    static readonly object gate=new object();
    static readonly Dictionary<Graph,Layout> layouts=new Dictionary<Graph,Layout>();
    public static volatile string Status="Managed brain step (FlySim not started)";
    public static volatile bool Active,Wide;
    public static volatile bool ForceManaged; // new brains use the managed step (CounterflySim bench)
    public static double PrepareSeconds;

    // The FlySim layout for this graph, or null when brains on it use the managed step.
    internal static Layout For(Graph g){
        if(ForceManaged)return null;
        lock(gate){
            Layout l;if(layouts.TryGetValue(g,out l))return l;
            l=Prepare(g);layouts[g]=l;Active=l!=null;return l;
        }
    }
    static Layout Prepare(Graph g){
        string mode=(Environment.GetEnvironmentVariable("FLYSIM")??"").Trim().ToLowerInvariant();
        if(mode=="off"||mode=="0"||mode=="managed"){Status="Managed brain step (FLYSIM=off)";return null;}
        var clock=Stopwatch.StartNew();
        try{
            if(fs_version()!=1){Status="Managed brain step (FlySim library is a different version; rebuild it)";return null;}
            Wide=fs_features()==1&&mode!="scalar";
            if(ev==IntPtr.Zero){ev=Pin(Brain.Ev,tables);eg=Pin(Brain.Eg,tables);}
        }catch(Exception e){
            Status="Managed brain step (no FlySim library: "+e.GetType().Name+")";return null;
        }
        Layout l;string why;
        try{l=new Layout(g,BusiestFirst(g));l.Mode=Wide?0:1;why=SelfCheck(g,l);}
        catch(Exception e){l=null;why=e.GetType().Name+": "+e.Message;}
        PrepareSeconds=clock.Elapsed.TotalSeconds;
        if(why!=null){Status="Managed brain step (FlySim self-check failed: "+why+")";Wide=false;return null;}
        Status=string.Format("FlySim native step · {0} · self-check passed",Wide?"AVX-512":"scalar");
        return l;
    }
    // Neuron order: deliveries per neuron during a short scripted run with every sensory channel used.
    static int[] BusiestFirst(Graph g){
        var plain=new Layout(g,null);plain.Mode=1;try{
        var counts=new long[g.N];var probe=new Brain(g,0x5EEDu,plain);probe.Core.CountTouches(counts);
        var cue=new double[6];
        for(int t=0;t<1200;t++){
            for(int k=0;k<6;k++)cue[k]=.15+.45*(.5+.5*Math.Sin(t*.004*(k+1)+k));
            cue[4]=(t/300)%2;probe.Step(cue);
        }
        var keys=new long[g.N];
        for(int i=0;i<g.N;i++)keys[i]=((long)(int.MaxValue-(int)Math.Min(counts[i],int.MaxValue))<<21)|(long)i;
        Array.Sort(keys);
        var perm=new int[g.N];for(int n=0;n<g.N;n++)perm[n]=(int)(keys[n]&((1L<<21)-1));
        return perm;
        }finally{plain.Release();}
    }
    // Managed and FlySim brains (wide and scalar) from the same seed, stepped side by side through
    // decays longer than the 4096-tick table, injected currents, pulses and a disconnected stretch;
    // then a FlySim checkpoint is loaded into a managed brain and both continue. Every saved byte must match.
    static string SelfCheck(Graph g,Layout l){
        var brains=new[]{new Brain(g,0xC0FFEEu,null),new Brain(g,0xC0FFEEu,l),new Brain(g,0xC0FFEEu,l)};brains[2].Core.Mode=1;
        foreach(var b in brains)b.Tick=4000;
        var cue=new double[6];int probe=g.Read[2][0],other=g.Drive[0][5];
        for(int t=0;t<360;t++){
            for(int k=0;k<6;k++)cue[k]=.2+.5*(.5+.5*Math.Sin(t*.03*(k+2)));
            cue[4]=t>200?1:0;cue[5]=t%50<10?.9:.05;
            foreach(var b in brains){
                if(t==90){b.Current(probe,25f);b.Pulse(other);b.Pulse(other);}
                if(t==150)b.Disconnect=true;if(t==170)b.Disconnect=false;
                b.Step(t%40==7?null:cue);
            }
            if(t==120&&!(brains[0].Voltage(probe)==brains[1].Voltage(probe)&&brains[0].Voltage(probe)==brains[2].Voltage(probe)))return "voltage readout differs";
        }
        string a=Bytes(brains[0]);
        if(Bytes(brains[1])!=a)return Wide?"AVX-512 step differs":"step differs";
        if(Bytes(brains[2])!=a)return "scalar step differs";
        // Checkpoints both ways: FlySim into a managed brain and managed into a FlySim brain.
        var managed=new Brain(g,1u,null);var native=new Brain(g,2u,l);
        Copy(brains[1],managed);Copy(brains[0],native);
        for(int t=0;t<40;t++)foreach(var b in new[]{managed,native,brains[0],brains[1]})b.Steps(cue,1);
        a=Bytes(brains[0]);
        if(Bytes(managed)!=a||Bytes(native)!=a||Bytes(brains[1])!=a)return "checkpoint round trip differs";
        if(brains[0].Random01()!=brains[1].Random01())return "random stream differs";
        return null;
    }
    static void Copy(Brain from,Brain to){
        using(var m=new MemoryStream()){using(var w=new BinaryWriter(m))from.Save(w);using(var r=new BinaryReader(new MemoryStream(m.ToArray())))to.Load(r);}
    }
    static string Bytes(Brain b){
        using(var m=new MemoryStream()){using(var w=new BinaryWriter(m))b.Save(w);return Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(m.ToArray()));}
    }
}
}
