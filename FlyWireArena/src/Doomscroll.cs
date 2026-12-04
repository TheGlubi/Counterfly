using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FlyWireArena {
// Doomscrolling: every fly carries a big phone with FlyTube Shorts (a made-up short-video app).
// Each fly has a personality (Vibe) that decides when it scrolls, how fast it swipes and what it gets
// out of it, and its own recommendation algorithm (Scroller.Taste) that learns from its watch time.
// The Scroll Lab (ArenaMode.ScrollLab, src/ScrollLab.cs) trains the algorithms by hand; what a fly
// watches there (brainrot, bomb tips, lock-in edits) carries into Bomb Defusal.
// Written for C# 5: Build.cmd uses the .NET Framework compiler.
public enum Vibe { LockedIn, Doomscroll, Brainrot, OneMore, Lurker }

/// <summary>One fly's phone. The first block is its lasting profile (saved in experiments/doomscroll.json),
/// the rest is what happens on screen right now.</summary>
public sealed class Scroller {
    public Vibe Vibe;
    /// <summary>The algorithm: what the feed thinks this fly wants, one logit per category.</summary>
    public double[] Taste=new double[Feed.Count];
    /// <summary>What the fly really enjoys, 0..1. Starts at its personality and drifts with what it watches.</summary>
    public double[] Liking=new double[Feed.Count];
    /// <summary>Watch time per category, seconds, over the fly's whole life.</summary>
    public double[] Watched=new double[Feed.Count];
    public double Rot,Tips;   // brainrot 0..1, bomb knowledge from tips 0..1
    public int Shorts,Likes,Lockins; public double Seconds;

    public bool Phone;                         // phone out
    public int Cat=-1,Clip,ClipFrame,ClipEnd,ClipLength,Prev=-1,PrevClip;
    public double Dopamine,Focus,Impulse;      // tank 0..1, pull towards locking in, appetitive impulse this tick
    public int LockUntil=-1,LockStart,CrashUntil=-1,NextUrge,NextCheck,GrassUntil=-1,RoundNumber=-1;
    public int MatchShorts,RoundShorts; public double MatchSeconds;
    public uint Rng=1;
    public Scroller Copy(){var c=(Scroller)MemberwiseClone();c.Taste=(double[])Taste.Clone();c.Liking=(double[])Liking.Clone();c.Watched=(double[])Watched.Clone();return c;}
    /// <summary>The feed's chance of each category for the next short.</summary>
    public double[] Share(){
        double max=Taste.Max(),sum=0;var p=new double[Feed.Count];
        for(int k=0;k<p.Length;k++){p[k]=Math.Exp(Taste[k]-max);sum+=p[k];}
        for(int k=0;k<p.Length;k++)p[k]=Feed.Explore/Feed.Count+(1-Feed.Explore)*p[k]/sum;
        return p;
    }
}

internal static class Feed {
    public const int Count=8;
    public const double Explore=.12;
    public static readonly string[] Names={"Lock-in edits","Bomb tips","Brainrot","Sugar water ASMR","Fly fails","Rage bait","Satisfying","Clutch clips"};
    /// <summary>Dopamine per watched second before personality.</summary>
    public static readonly double[] Hit={.5,.3,1,.65,.75,.55,.45,.65};
    /// <summary>Brainrot change per watched second.</summary>
    public static readonly double[] RotRate={-.006,-.005,.006,.001,.002,.003,-.001,0};
    public static readonly double[] TipRate={0,.007,0,0,0,0,0,.002};
    /// <summary>Pull towards locking in per watched second.</summary>
    public static readonly double[] FocusRate={.045,.012,0,0,0,0,0,.02};
    public static readonly int[] Tint={0x2B2F3A,0xC9A86A,0xE040C8,0xF39BB5,0x5DB8E8,0xD9412F,0x7FD6C2,0x3E5C7A};
    public static readonly int[] Accent={0xF2C14E,0x6B4F2A,0x50F0FF,0xFFFFFF,0xFFFFFF,0xFFE36B,0xF6E7A1,0x9BF06B};
    public static readonly string[][] Titles={
        new[]{"Day 1 of locking in","POV: you put the phone down","Discipline > dopamine","5 AM wing routine","No more distractions (part 47)","They laughed. Now they defuse."},
        new[]{"Plant B in 3 seconds","Why the kit halves your defuse","Never peek A long","Eco rounds explained","Where to plant on Dust II","Stand still, shoot better"},
        new[]{"wing wing wing 10 hours","bro thinks he's a mosquito","sigma fly vs beta fly","what is bro doing","buzz buzz ohio edition","fly rizz compilation"},
        new[]{"Sugar water drip ASMR","Ripe banana mukbang","Rating fruit peels","Honey pour 4K","Crunchy crumb sounds","Peach skin tapping"},
        new[]{"Fly vs window (part 12)","Landed in the soup","Landing fails compilation","When the door closes","Tried to bite a lamp","Zero gravity fail"},
        new[]{"Mosquitoes are better than flies","Walking > flying, fight me","Amber team is mid","Your aim is cooked","Teal only wins on eco","Unpopular opinion: rifles are bad"},
        new[]{"Soap cutting","Perfect web spin","Kinetic sand 1 hour","Pressure washing a leaf","Peeling the film off","Marble run forever"},
        new[]{"1v4 clutch on B","Ninja defuse","Ace with a pistol","Last second plant","No-scope across mid","Bite knockout, 1 HP"}};
    public static readonly string[][] Handles={
        new[]{"@lockin.fly","@grindset.wings","@5am.buzz"},
        new[]{"@tactics.by.fly","@dust2.school","@bombsite.b"},
        new[]{"@ohio.buzz","@brainrot.daily","@wingwingwing"},
        new[]{"@sugarwater.asmr","@fruitfly.eats","@sticky.sounds"},
        new[]{"@flyfails","@window.victims","@oops.wings"},
        new[]{"@hot.takes.fly","@ratio.machine","@mid.detector"},
        new[]{"@so.satisfying","@calm.wings","@peel.it"},
        new[]{"@clutch.kings","@ace.only","@1hp.gang"}};
    public static string Title(int cat,int clip){var t=Titles[cat];return t[(clip&0x7fffffff)%t.Length];}
    public static string Handle(int cat,int clip){var t=Handles[cat];return t[((clip>>8)&0x7fffff)%t.Length];}
    public static int Likes(int clip){return 1200+(int)((uint)(clip*2654435761u)%980000);}
    public static int Comments(int clip){return 40+(int)((uint)(clip*40503u)%9600);}
}

internal sealed class VibeInfo {
    public string Kind,Blurb,InMatch;
    public double Urge,SpanMin,SpanMax,Dope,LockAt,LockSeconds,WalkScroll,Pocket,Chain;
    public double[] Liking;
}

internal static class Vibes {
    static readonly string[] names={"Locked-in Fly","Doomscroll Fly","Brainrot Fly","One-more Fly","Lurker Fly",
        "Tryhard Fly","Dopamine Fly","Sigma Fly","Five-min Fly","Comment Fly","Ratio Fly","NPC Fly"};
    /// <summary>The fly's name. Slots 0-4 are Teal, 5-9 Amber; both teams get one fly of each personality.</summary>
    public static string Name(int i){return i>=0&&i<names.Length?names[i]:"Fly "+(i+1);}
    public static Vibe Of(int i){return i<10?(Vibe)(i%5):i==10?Vibe.Brainrot:Vibe.Doomscroll;}
    static readonly VibeInfo[] table={
        new VibeInfo{Kind="Locked in",Blurb="Does the important stuff. The phone only comes out when there is nothing to do.",
            InMatch="Never scrolls with the bomb, an enemy in sight or a site to defuse. Aims 10% better.",
            Urge=.05,SpanMin=6,SpanMax=12,Dope=.3,LockAt=0,LockSeconds=15,WalkScroll=0,Pocket=1,Chain=.35,Liking=new[]{.9,1,.05,.2,.3,.1,.35,.8}},
        new VibeInfo{Kind="Doomscroller",Blurb="Scrolls until the dopamine tank is full, then locks in completely.",
            InMatch="Locked in: phone away, 30% faster, 35% better aim, plants and defuses 25% faster.",
            Urge=.45,SpanMin=1.5,SpanMax=4,Dope=1,LockAt=1,LockSeconds=25,WalkScroll=.45,Pocket=.5,Chain=.85,Liking=new[]{.6,.4,.8,.7,.8,.6,.6,.7}},
        new VibeInfo{Kind="Brainrotted",Blurb="Just brainrotted. Phone out at all times, even in a fight.",
            InMatch="Walks at a third of its speed while scrolling and rarely looks up, even when shot.",
            Urge=.8,SpanMin=.6,SpanMax=2,Dope=.35,LockAt=0,LockSeconds=15,WalkScroll=.35,Pocket=.15,Chain=.95,Liking=new[]{.15,.05,1,.5,.85,.7,.4,.3}},
        new VibeInfo{Kind="Just one more",Blurb="Checks one short in every quiet moment. It is never one.",
            InMatch="Only pulls the phone out when nobody is around, but finishes every short before looking up.",
            Urge=.3,SpanMin=3,SpanMax=7,Dope=.6,LockAt=0,LockSeconds=15,WalkScroll=.55,Pocket=.7,Chain=.75,Liking=new[]{.4,.5,.5,.6,.9,.4,.8,.6}},
        new VibeInfo{Kind="Lurker",Blurb="Parks somewhere quiet and reads the comments.",
            InMatch="Stops walking to scroll, so it often holds a corner for a long time.",
            Urge=.35,SpanMin=5,SpanMax=10,Dope=.4,LockAt=0,LockSeconds=15,WalkScroll=0,Pocket=.8,Chain=.7,Liking=new[]{.3,.6,.4,.5,.5,.9,.7,.5}}};
    public static VibeInfo Info(Vibe v){return table[(int)v];}
    public static Scroller Fresh(int i,int seed){
        var v=Of(i);var p=new Scroller{Vibe=v,Rng=unchecked((uint)seed*2246822519u+(uint)i*3266489917u+374761393u)|1u};
        Array.Copy(table[(int)v].Liking,p.Liking,Feed.Count);return p;
    }
}

/// <summary>Saved profiles: the algorithm and what each fly has become, by slot.</summary>
public sealed class FeedProfile { public int Slot; public double[] Taste,Liking,Watched; public double Rot,Tips,Seconds; public int Shorts,Likes,Lockins; }
public sealed class FeedFile { public string Version="doomscroll-1"; public FeedProfile[] Flies; }

internal static class Doomscroll {
    static string FileName{get{return Files.PathOf("experiments/doomscroll.json");}}
    static bool Valid(double[] a){return a!=null&&a.Length==Feed.Count&&a.All(v=>!double.IsNaN(v)&&!double.IsInfinity(v));}
    static void Take(Scroller to,FeedProfile from){
        if(Valid(from.Taste))for(int k=0;k<Feed.Count;k++)to.Taste[k]=World.Clamp(from.Taste[k],-3,3);
        if(Valid(from.Liking))for(int k=0;k<Feed.Count;k++)to.Liking[k]=World.Clamp(from.Liking[k]);
        if(Valid(from.Watched))for(int k=0;k<Feed.Count;k++)to.Watched[k]=Math.Max(0,from.Watched[k]);
        to.Rot=World.Clamp(from.Rot);to.Tips=World.Clamp(from.Tips);to.Seconds=Math.Max(0,from.Seconds);
        to.Shorts=Math.Max(0,from.Shorts);to.Likes=Math.Max(0,from.Likes);to.Lockins=Math.Max(0,from.Lockins);
    }
    static FeedProfile Give(Scroller p,int slot){
        return new FeedProfile{Slot=slot,Taste=(double[])p.Taste.Clone(),Liking=(double[])p.Liking.Clone(),Watched=(double[])p.Watched.Clone(),
            Rot=p.Rot,Tips=p.Tips,Seconds=p.Seconds,Shorts=p.Shorts,Likes=p.Likes,Lockins=p.Lockins};
    }
    /// <summary>Loads the saved algorithms into a new world (the game only, not the checks).</summary>
    public static void Restore(World w){
        if(w.Phones==null||!File.Exists(FileName))return;
        try{
            var file=Files.Read<FeedFile>(FileName);if(file==null||file.Flies==null)return;
            foreach(var f in file.Flies)if(f!=null&&f.Slot>=0&&f.Slot<w.Phones.Length)Take(w.Phones[f.Slot],f);
        }catch(Exception){} // a damaged file only costs the training, never the game
    }
    public static void Store(World w){
        if(w.Phones==null)return;
        FeedFile file=null;
        try{if(File.Exists(FileName))file=Files.Read<FeedFile>(FileName);}catch(Exception){}
        var bySlot=new SortedDictionary<int,FeedProfile>();
        if(file!=null&&file.Flies!=null)foreach(var f in file.Flies)if(f!=null)bySlot[f.Slot]=f;
        for(int i=0;i<w.Phones.Length;i++)bySlot[i]=Give(w.Phones[i],i);
        Files.JsonFile(FileName,new FeedFile{Flies=bySlot.Values.ToArray()});
    }
    /// <summary>A new match keeps each slot's algorithm and habits.</summary>
    public static void Carry(World from,World to){
        if(from.Phones==null||to.Phones==null)return;
        for(int i=0;i<Math.Min(from.Phones.Length,to.Phones.Length);i++)Take(to.Phones[i],Give(from.Phones[i],i));
    }
}

internal sealed partial class World {
    public Scroller[] Phones;
    internal bool IsLab{get{return Config.Mode==ArenaMode.ScrollLab;}}
    /// <summary>Phones are in play: Bomb Defusal with doomscrolling on, or the Scroll Lab.</summary>
    internal bool Scrolls{get{return Phones!=null&&(IsLab||IsCounter&&Config.Doomscrolling);}}
    internal bool Scrolling(int i){return Scrolls&&Phones[i].Phone;}
    internal bool LockedIn(int i){return Scrolls&&Frame<Phones[i].LockUntil;}
    void InitPhones(){Phones=new Scroller[Bodies.Length];for(int i=0;i<Phones.Length;i++)Phones[i]=Vibes.Fresh(i,Config.Seed);}
    static int Ticks(double seconds){return (int)Math.Round(seconds/Dt);}
    static double Roll(Scroller p){uint x=p.Rng;x^=x<<13;x^=x>>17;x^=x<<5;p.Rng=x==0?1u:x;return x/4294967296.0;}

    // ---------- effects in Bomb Defusal ----------
    /// <summary>Walking speed multiplier: slow while scrolling, fast while locked in.</summary>
    internal double ScrollPace(int i){
        if(!Scrolls)return 1;if(LockedIn(i))return 1.3;
        return Phones[i].Phone?Vibes.Info(Phones[i].Vibe).WalkScroll:1;
    }
    /// <summary>Shot acceptance multiplier from lock-in, brainrot and personality.</summary>
    internal double ScrollAim(int i){
        if(!Scrolls)return 1;var p=Phones[i];
        return (LockedIn(i)?1.35:1)*(p.Vibe==Vibe.LockedIn?1.1:1)*(1-.25*p.Rot);
    }
    /// <summary>Plant and defuse time multiplier: bomb tips and lock-in make it faster.</summary>
    internal double ScrollWork(int i){
        if(!Scrolls)return 1;return (LockedIn(i)?.75:1)*(1-.2*Phones[i].Tips);
    }
    /// <summary>Appetitive (dopamine) impulse for the brain this tick: a hit at every new short.</summary>
    internal double ScrollImpulse(int i){return Scrolls?Phones[i].Impulse:0;}
    /// <summary>The bright screen flickers into both visual channels.</summary>
    void ScreenGlow(int i){
        if(!Scrolling(i))return;var b=Bodies[i];double glow=.07+.05*Math.Sin(Frame*.9+i);
        b.Cue[2]=Clamp(b.Cue[2]+glow);b.Cue[3]=Clamp(b.Cue[3]+glow);
    }

    // ---------- the feed ----------
    /// <summary>Applies what watching category c for some seconds does to the fly. Returns the dopamine gained.</summary>
    double Watch(Scroller p,int c,double seconds){
        var v=Vibes.Info(p.Vibe);double like=p.Liking[c];
        p.Seconds+=seconds;p.MatchSeconds+=seconds;p.Watched[c]+=seconds;
        p.Rot=Clamp(p.Rot+Feed.RotRate[c]*seconds*(Feed.RotRate[c]>0?1+p.Rot:1));
        p.Tips=Clamp(p.Tips+Feed.TipRate[c]*seconds*(.3+like));
        p.Liking[c]=Clamp(like+.004*seconds);   // acquired taste: you start to like what you are shown
        p.Focus=Clamp(p.Focus+Feed.FocusRate[c]*seconds*(.4+like),0,1.2);
        return v.Dope*Feed.Hit[c]*(.4+like)*(1-.6*p.Rot)*.07*seconds;
    }
    int PickCategory(Scroller p){
        var share=p.Share();double x=Roll(p),sum=0;
        for(int k=0;k<Feed.Count;k++){sum+=share[k];if(x<sum)return k;}
        return Feed.Count-1;
    }
    void NextShort(int i,int forced=-1){
        var p=Phones[i];var v=Vibes.Info(p.Vibe);
        p.Prev=p.Cat;p.PrevClip=p.Clip;
        int c=forced>=0?forced:PickCategory(p);
        p.Cat=c;p.Clip=(int)(Roll(p)*int.MaxValue);p.ClipFrame=Frame;
        double length=8+Roll(p)*37,span=v.SpanMin+(v.SpanMax-v.SpanMin)*Roll(p);
        double watch=Math.Max(.5,span*(.35+1.3*p.Liking[c])*(1-.6*p.Rot));
        p.ClipLength=Ticks(length);p.ClipEnd=Frame+Math.Max(10,Math.Min(p.ClipLength,Ticks(watch)));
        p.Shorts++;p.MatchShorts++;p.RoundShorts++;
        p.Impulse=Clamp(.25*v.Dope*(.4+p.Liking[c])*(1-.6*p.Rot)); // the swipe itself is the hit
    }
    /// <summary>The algorithm learns from watch time like the real ones: finished shorts get more, skipped ones less.</summary>
    void Learn(Scroller p,double factor=1){
        if(p.Cat<0)return;
        double fraction=Clamp((Frame-p.ClipFrame)/(double)Math.Max(1,p.ClipLength));
        p.Taste[p.Cat]=Clamp(p.Taste[p.Cat]+.45*factor*(fraction-.3),-3,3);
        if(Roll(p)<.2*p.Liking[p.Cat]){p.Likes++;p.Taste[p.Cat]=Clamp(p.Taste[p.Cat]+.25,-3,3);}
    }
    void PullOut(int i){var p=Phones[i];p.Phone=true;NextShort(i);}
    void Pocket(int i){var p=Phones[i];p.Phone=false;p.NextUrge=Frame+Ticks(IsLab?.5:2);}
    void LockIn(int i){
        var p=Phones[i];var v=Vibes.Info(p.Vibe);if(p.Phone)Learn(p);
        p.Phone=false;p.LockStart=Frame;p.LockUntil=Frame+Ticks(IsLab?Math.Min(10,v.LockSeconds):v.LockSeconds);p.Lockins++;
        Log(i,-1,"locked in");
    }
    /// <summary>Something matters right now: the bomb, an enemy, a site to plant or defuse.</summary>
    bool Important(int i){
        if(!IsCounter)return false;var r=Round;var b=Bodies[i];
        if(b.Out||(r.Phase!=RoundPhase.Live&&r.Phase!=RoundPhase.Planted))return false;
        return b.Target>=0||r.Carrier==i||r.Flies[i].Working||(r.Phase==RoundPhase.Planted&&!Attacks(i))||Frame-b.StruckAt<Ticks(1.5);
    }
    double Urge(int i){
        var p=Phones[i];var v=Vibes.Info(p.Vibe);
        if(IsLab)return Frame<p.GrassUntil?0:1;
        var r=Round;var b=Bodies[i];var f=r.Flies[i];
        if(f.Working)return 0;
        double u=v.Urge+.35*p.Rot+(Frame<p.CrashUntil?.3:0);
        bool live=(r.Phase==RoundPhase.Live||r.Phase==RoundPhase.Planted)&&!b.Out;
        if(!live){
            if(r.Phase==RoundPhase.Buy&&!b.Out){
                if(p.Vibe==Vibe.LockedIn)return (r.Deadline-Frame)*Dt<Config.BuyTime*.4?.25:0; // shops first
                return Clamp(u*1.6);
            }
            return Math.Max(u,p.Vibe==Vibe.LockedIn?.35:.6); // between rounds and while out, everyone scrolls
        }
        if(p.Vibe==Vibe.LockedIn)return 0; // a live round is always important to it
        if(b.Target>=0)u*=p.Vibe==Vibe.Brainrot?.5:.05;
        if(r.Carrier==i||r.Phase==RoundPhase.Planted&&!Attacks(i))u*=p.Vibe==Vibe.Brainrot?.7:p.Vibe==Vibe.Doomscroll?.3:.15;
        if(p.Vibe==Vibe.Lurker&&f.Moving)u*=.25;
        return Clamp(u);
    }
    /// <summary>Chance to look up while the phone is out, checked five times a second.</summary>
    double LookUp(int i){
        var p=Phones[i];var v=Vibes.Info(p.Vibe);if(IsLab)return 0;
        if(p.Vibe==Vibe.LockedIn&&(Round.Phase==RoundPhase.Live||Round.Phase==RoundPhase.Planted)&&!Bodies[i].Out)return 1;
        if(!Important(i))return 0;
        if(p.Vibe==Vibe.OneMore)return 0; // finishes the short first
        var b=Bodies[i];double hit=Frame-b.StruckAt<3?(p.Vibe==Vibe.Brainrot?.2:.6):0;
        return Math.Max(hit,v.Pocket*.3);
    }
    double KeepGoing(int i){
        var p=Phones[i];var v=Vibes.Info(p.Vibe);if(IsLab)return Frame<p.GrassUntil?0:1;
        if(Important(i))return p.Vibe==Vibe.LockedIn||p.Vibe==Vibe.OneMore?0:v.Chain*.3;
        var r=Round;bool live=(r.Phase==RoundPhase.Live||r.Phase==RoundPhase.Planted)&&!Bodies[i].Out;
        return live?v.Chain:Math.Max(v.Chain,.8);
    }
    /// <summary>One tick of one fly's phone.</summary>
    internal void ScrollStep(int i){
        var p=Phones[i];var v=Vibes.Info(p.Vibe);p.Impulse=0;
        if(IsCounter&&p.RoundNumber!=Round.Number){p.RoundNumber=Round.Number;p.RoundShorts=0;}
        if(p.LockUntil>=0){
            if(Frame<p.LockUntil){p.Phone=false;p.Dopamine=Math.Max(0,p.Dopamine-Dt/Math.Max(1,(p.LockUntil-p.LockStart)*Dt));return;}
            p.LockUntil=-1;p.Dopamine=0;p.Focus=0;p.CrashUntil=Frame+Ticks(8);p.NextUrge=Frame;Log(i,-1,"came down from lock-in");
        }
        if(!p.Phone){
            p.Dopamine=Math.Max(0,p.Dopamine-.01*Dt);p.Focus=Math.Max(0,p.Focus-.004*Dt);
            if(Frame>=p.GrassUntil&&p.GrassUntil>=0){p.GrassUntil=-1;p.Rot=Clamp(p.Rot-.12);}
            if(Frame<p.NextUrge)return;p.NextUrge=Frame+25;
            if(Roll(p)<Urge(i))PullOut(i);
            return;
        }
        p.Dopamine=Clamp(p.Dopamine+Watch(p,p.Cat,Dt),0,1);
        if(v.LockAt>0&&p.Dopamine>=v.LockAt||p.Focus>=1){LockIn(i);return;}
        if(Frame>=p.NextCheck){p.NextCheck=Frame+10;if(Roll(p)<LookUp(i)){Learn(p,.5);Pocket(i);return;}}
        if(Frame<p.ClipEnd)return;
        Learn(p);
        if(Roll(p)<KeepGoing(i))NextShort(i);else Pocket(i);
    }
    void ScrollAll(){if(Scrolls)for(int i=0;i<Phones.Length;i++)ScrollStep(i);}

    /// <summary>Training from the Scroll Lab (or the watched fly's phone): like, skip, swipe, search, touch grass, binge, reset.</summary>
    internal string FeedCommand(int i,string command,int category){
        if(Phones==null||i<0||i>=Phones.Length)return "No phone";
        var p=Phones[i];string name=Vibes.Name(i);
        if(Frame<p.LockUntil&&command!="reset"&&command!="binge")return name+" is locked in";
        switch(command){
            case "like":
                if(!p.Phone||p.Cat<0)return "Nothing on screen";
                p.Taste[p.Cat]=Clamp(p.Taste[p.Cat]+.8,-3,3);p.Liking[p.Cat]=Clamp(p.Liking[p.Cat]+.03);p.Likes++;
                return "Liked · more "+Feed.Names[p.Cat];
            case "skip":
                if(!p.Phone||p.Cat<0)return "Nothing on screen";
                {int c=p.Cat;p.Taste[c]=Clamp(p.Taste[c]-1.1,-3,3);NextShort(i);return "Not interested in "+Feed.Names[c];}
            case "swipe":
                if(!p.Phone){p.GrassUntil=-1;PullOut(i);return "Phone out";}
                Learn(p);NextShort(i);return "Swiped";
            case "search":
                if(category<0||category>=Feed.Count)return "Unknown category";
                p.Taste[category]=Clamp(p.Taste[category]+.7,-3,3);p.GrassUntil=-1;
                if(!p.Phone)p.Phone=true;else Learn(p);
                NextShort(i,category);return "Searched "+Feed.Names[category];
            case "grass":
                if(p.Phone)Learn(p,.5);p.Phone=false;p.GrassUntil=Frame+Ticks(12);p.NextUrge=p.GrassUntil;
                return name+" is touching grass";
            case "binge":{
                double dopamine=0;int[] count=new int[Feed.Count];
                for(int n=0;n<50;n++){
                    int c=PickCategory(p);var v=Vibes.Info(p.Vibe);
                    double length=8+Roll(p)*37,span=v.SpanMin+(v.SpanMax-v.SpanMin)*Roll(p);
                    double watch=Math.Min(length,Math.Max(.5,span*(.35+1.3*p.Liking[c])*(1-.6*p.Rot)));
                    dopamine+=Watch(p,c,watch);p.Shorts++;count[c]++;
                    p.Taste[c]=Clamp(p.Taste[c]+.45*(watch/length-.3),-3,3);
                    if(Roll(p)<.2*p.Liking[c]){p.Likes++;p.Taste[c]=Clamp(p.Taste[c]+.25,-3,3);}
                }
                int top=Array.IndexOf(count,count.Max());
                return name+" binged 50 shorts · mostly "+Feed.Names[top];}
            case "reset":
                Array.Clear(p.Taste,0,Feed.Count);return name+"'s algorithm was reset";
            case "rehab":
                Array.Clear(p.Taste,0,Feed.Count);Array.Copy(Vibes.Info(p.Vibe).Liking,p.Liking,Feed.Count);Array.Clear(p.Watched,0,Feed.Count);
                p.Rot=p.Tips=p.Seconds=0;p.Shorts=p.Likes=p.Lockins=0;return name+" starts over";
        }
        return "Unknown command";
    }

    // ---------- the Scroll Lab ----------
    internal static V3 LabSpot(int i){double a=Math.PI*2*(i+.5)/10;return new V3(6.2*Math.Cos(a),6.2*Math.Sin(a),0);}
    void InitLab(){
        for(int i=0;i<Bodies.Length;i++){
            var b=Bodies[i];var spot=LabSpot(i);b.Team=i<10?i/5:-1;b.X=spot.X;b.Y=spot.Y;b.Z=0;
            b.Angle=Math.Atan2(spot.Y,spot.X);b.Action="Scrolling";b.Recent="Entered the Scroll Lab";
            Phones[i].NextUrge=i*7;
        }
        Log(-1,-1,"Scroll Lab opened");
    }
    void LabStep(){
        for(int i=0;i<Bodies.Length;i++){
            ScrollStep(i);var b=Bodies[i];var p=Phones[i];var home=LabSpot(i);double face=Math.Atan2(home.Y,home.X);
            double x=b.X,y=b.Y;
            if(Frame<p.LockUntil){
                // Locked in: laps around its spot.
                double t=(Frame-p.LockStart)*Dt*1.6;
                b.X=home.X+1.1*Math.Cos(t+face)-1.1*Math.Cos(face);b.Y=home.Y+1.1*Math.Sin(t+face)-1.1*Math.Sin(face);
                b.Angle=t+face+Math.PI/2;b.Action="Locked in";
            }else if(Frame<p.GrassUntil){b.Action="Touching grass";b.Angle+=Dt*.6;}
            else{
                b.X+=(home.X-b.X)*.08;b.Y+=(home.Y-b.Y)*.08;
                b.Angle+=City.Wrap(face+.25*Math.Sin(Frame*.01+i)-b.Angle)*.06;
                b.Action=p.Phone?"Scrolling":"Waiting";
            }
            double d=Math.Sqrt((b.X-x)*(b.X-x)+(b.Y-y)*(b.Y-y));b.Distance+=d;b.Speed=d/Dt;
        }
        Frame++;
    }
}
}
