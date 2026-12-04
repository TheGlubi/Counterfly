using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace FlyWireArena {
internal static class Files {
    public static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
    public static string PathOf(string name) { return Path.Combine(Home,name); }
    public static string Hash(string path) {
        using(var algo=SHA256.Create()) using(var s=File.OpenRead(path))
            return BitConverter.ToString(algo.ComputeHash(s)).Replace("-","").ToLowerInvariant();
    }
    public static JavaScriptSerializer Json() { return new JavaScriptSerializer {MaxJsonLength=16000000}; }
    public static T Read<T>(string path) { return Json().Deserialize<T>(File.ReadAllText(path)); }
    public static void Atomic(string path, Action<FileStream> write) {
        string part=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var f=File.Create(part)) write(f);
            if(File.Exists(path)) File.Replace(part,path,null); else File.Move(part,path);
        } finally { if(File.Exists(part)) File.Delete(part); }
    }
    public static void JsonFile(string path,object data) {
        byte[] bytes=Encoding.UTF8.GetBytes(Json().Serialize(data));
        Atomic(path,f=>f.Write(bytes,0,bytes.Length));
    }
    public static void ArrayOut(BinaryWriter w,Array a) {
        byte[] b=new byte[Buffer.ByteLength(a)]; Buffer.BlockCopy(a,0,b,0,b.Length); w.Write(b);
    }
    public static void ArrayIn(BinaryReader r,Array a) {
        int length=Buffer.ByteLength(a); byte[] b=new byte[Math.Min(length,1<<20)];
        for(int offset=0;offset<length;) {
            int n=r.Read(b,0,Math.Min(b.Length,length-offset));
            if(n==0) throw new EndOfStreamException();
            Buffer.BlockCopy(b,0,a,offset,n); offset+=n;
        }
    }
}
internal sealed class Graph {
    public int N,E; public long Anatomy; public ulong[] Id;
    public int[] Offset,Post,Count,Signed; public sbyte[] Sign;
    public int[][] Drive=new int[6][], Read=new int[6][];
    public string Hash;
    public Graph() {
        string path=Files.PathOf("data/graph.bin");
        var manifest=Files.Read<Dictionary<string,object>>(Files.PathOf("data/manifest.json"));
        Hash=Files.Hash(path);
        if(Hash!=(string)manifest["graph_sha256"]) throw new InvalidDataException("Graph hash mismatch. Run Prepare data.cmd.");
        using(var r=new BinaryReader(File.OpenRead(path))) {
            if(Encoding.ASCII.GetString(r.ReadBytes(8))!="FWA783A2") throw new InvalidDataException("Wrong graph format");
            N=r.ReadInt32(); E=r.ReadInt32(); Anatomy=r.ReadInt64();
            Id=new ulong[N]; Sign=new sbyte[N]; Offset=new int[N+1]; Post=new int[E]; Count=new int[E]; Signed=new int[E];
            foreach(Array a in new Array[]{Id,Sign,Offset,Post,Count,Signed}) Files.ArrayIn(r,a);
            foreach(var group in new[]{Drive,Read}) for(int k=0;k<6;k++) {
                group[k]=new int[group==Drive?64:16]; Files.ArrayIn(r,group[k]);
            }
            if(r.BaseStream.Position!=r.BaseStream.Length || Offset[N]!=E) throw new InvalidDataException("Invalid CSR");
        }
    }
}
internal sealed class Brain {
    public const float WeightMv=.10f; public readonly Graph Graph;
    struct Cell {
        public float V,G;
        public int Last; // A future timestamp means absolute refractory until that tick.
    }
    readonly Cell[] cells;
    readonly bool[] watching;
    internal readonly FlySim.Core Core; // set when FlySim steps this brain (src/FlySim.cs)
    readonly List<int> watch=new List<int>();
    readonly List<int>[] delay={new List<int>(),new List<int>()};
    internal static readonly double[] Ev=new double[4097], Eg=new double[4097];
    public int Tick, WindowSpikes; public long TotalSpikes;
    public uint Rng;
    public readonly double[] Signal=new double[6];
    public readonly double[] Gain=new double[6], Eligibility=new double[6];
    public bool Disconnect; // Validation intervention, default false.
    static Brain() {
        for(int n=0;n<Ev.Length;n++) { Ev[n]=Math.Exp(-n/20.0); Eg[n]=Math.Exp(-n/5.0); }
    }
    public Brain(Graph g,uint seed):this(g,seed,FlySim.For(g)){}
    internal Brain(Graph g,uint seed,FlySim.Layout native) {
        Graph=g; Rng=seed==0?1:seed;
        if(native!=null) Core=new FlySim.Core(native);
        else {cells=new Cell[g.N]; watching=new bool[g.N];}
    }
    public double Random01() { uint x=Rng; x^=x<<13; x^=x>>17; x^=x<<5; Rng=x; return x/4294967296.0; }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void Advance(ref Cell cell) {
        int n=Tick-cell.Last;
        if(n<=0) return;
        if(n>=Ev.Length) {cell.V=cell.G=0;}
        else {
            double vm=Ev[n], gs=Eg[n];
            cell.V=(float)(cell.V*vm+cell.G*(vm-gs)/3.0);
            cell.G=(float)(cell.G*gs);
        }
        cell.Last=Tick;
    }
    public void Current(int i,float value) {
        if(Core!=null){Core.Current(this,i,value);return;}
        AddCurrent(i,ref cells[i],value);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    void AddCurrent(int i,ref Cell cell,float value) {
        if(cell.Last>Tick) return;
        Advance(ref cell);
        float g=cell.G+value;
        if(g>20000f)g=20000f;
        else if(g< -20000f)g=-20000f;
        cell.G=g;
        if(g>7 && !watching[i]) { watching[i]=true; watch.Add(i); }
    }
    void Fire(int i) {
        cells[i].V=cells[i].G=0; cells[i].Last=Tick+2;
        delay[Tick%2].Add(i); WindowSpikes++; TotalSpikes++;
    }
    public void Pulse(int i) { if(Core!=null){Core.Pulse(this,i);return;} if(cells[i].Last<=Tick) Fire(i); }
    public void Steps(double[] cue,int count) { // count calls of Step(cue), in one native call under FlySim
        if(Core!=null){Core.Step(this,cue,count);return;}
        for(int t=0;t<count;t++) Step(cue);
    }
    public void Step(double[] cue) {
        if(Core!=null){Core.Step(this,cue,1);return;}
        Tick++;
        // Integrate to the boundary, detect spikes, deliver old arrivals, then encode sensory events.
        var ring=delay[Tick%2]; int arrivals=ring.Count;
        for(int j=watch.Count-1;j>=0;j--) {
            int i=watch[j]; Advance(ref cells[i]);
            if(cells[i].V>7) Fire(i);
            if(cells[i].G<=7 || cells[i].Last>Tick) { watching[i]=false; watch[j]=watch[watch.Count-1]; watch.RemoveAt(watch.Count-1); }
        }
        if(!Disconnect) for(int j=0;j<arrivals;j++) {
            int src=ring[j];
            int end=Graph.Offset[src+1];
            for(int e=Graph.Offset[src];e<end;e++){
                int target=Graph.Post[e];
                AddCurrent(target,ref cells[target],Graph.Signed[e]*WeightMv);
            }
        }
        ring.RemoveRange(0,arrivals);
        if(cue!=null) for(int k=0;k<6;k++) {
            double p=cue[k]*.14;
            foreach(int i in Graph.Drive[k]) if(Random01()<p && cells[i].Last<=Tick) Fire(i);
        }
        for(int k=0;k<6;k++) {
            double sum=0;
            foreach(int i in Graph.Read[k]) {
                Advance(ref cells[i]);
                sum+=cells[i].Last>Tick?1:Math.Max(0,Math.Min(1,cells[i].V/7.0));
            }
            Signal[k]+=(sum/Graph.Read[k].Length-Signal[k])*.0327838995; // 30 ms EMA
        }
    }
    public double Voltage(int i) { if(Core!=null)return Core.Voltage(this,i); Advance(ref cells[i]); return cells[i].V; }
    public void Learn(double positive,double negative,bool enabled,double eta) {
        if(!enabled)return;
        for(int k=0;k<6;k++) {
            Eligibility[k]=.975309912*Eligibility[k]+.024690088*Math.Min(1,Signal[k]*4);
            if(enabled) Gain[k]=Math.Max(-1,Math.Min(1,Gain[k]+eta*(positive-negative)*Eligibility[k]));
        }
    }
    public void ResetTransient(){
        if(Core!=null){Core.Reset();Array.Clear(Signal,0,6);Array.Clear(Eligibility,0,6);WindowSpikes=0;return;}
        foreach(Array a in new Array[]{cells,watching,Signal,Eligibility})Array.Clear(a,0,a.Length);
        watch.Clear();delay[0].Clear();delay[1].Clear();WindowSpikes=0;
    }
    public void ClearLearning() { Array.Clear(Gain,0,6); Array.Clear(Eligibility,0,6); }
    public void Save(BinaryWriter w) {
        w.Write(Tick); w.Write(TotalSpikes); w.Write(WindowSpikes); w.Write(Rng);
        if(Core!=null){Core.Save(w,this);return;}
        // Keep the original checkpoint's three contiguous columns.
        var column=new float[cells.Length];var ticks=new int[cells.Length];
        for(int i=0;i<cells.Length;i++)column[i]=cells[i].V;
        Files.ArrayOut(w,column);
        for(int i=0;i<cells.Length;i++){column[i]=cells[i].G;ticks[i]=cells[i].Last;}
        foreach(Array a in new Array[]{column,ticks,Signal,Gain,Eligibility})Files.ArrayOut(w,a);
        foreach(var q in new[]{watch,delay[0],delay[1]}) {w.Write(q.Count); foreach(int i in q) w.Write(i);}
    }
    public void Load(BinaryReader r) {
        Tick=r.ReadInt32(); TotalSpikes=r.ReadInt64(); WindowSpikes=r.ReadInt32(); Rng=r.ReadUInt32();
        if(Core!=null){Core.Load(r,this);return;}
        var column=new float[cells.Length];var ticks=new int[cells.Length];
        Files.ArrayIn(r,column);for(int i=0;i<cells.Length;i++)cells[i].V=column[i];
        Files.ArrayIn(r,column);Files.ArrayIn(r,ticks);
        for(int i=0;i<cells.Length;i++){cells[i].G=column[i];cells[i].Last=ticks[i];}
        foreach(Array a in new Array[]{Signal,Gain,Eligibility}) Files.ArrayIn(r,a);
        foreach(var q in new[]{watch,delay[0],delay[1]}) {
            q.Clear(); int n=r.ReadInt32(); if(n<0||n>Graph.N*2) throw new InvalidDataException();
            for(int j=0;j<n;j++) {int i=r.ReadInt32(); if(i<0||i>=Graph.N) throw new InvalidDataException(); q.Add(i);}
        }
        Array.Clear(watching,0,watching.Length); foreach(int i in watch) watching[i]=true;
    }
}
}
