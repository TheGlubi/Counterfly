using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace FlyWireArena {
// Counterfly Sim (CounterflySim.exe): trains the Bomb Defusal flies without the game window, like
// RocketSim does for Rocket League bots. It runs the Training panel's batch unchanged (curriculum,
// frozen short-match gate, full matches) on FlySim brains, as fast as the machine allows, and prints
// progress. Like the panel, it never replaces the game's active flies on its own: "install" does.
internal static class SimTrainer {
    const string Usage=@"Counterfly Sim: train the Bomb Defusal flies without the game window.

  CounterflySim                  train: curriculum, short-match gate, then 3 full matches
  CounterflySim train N          the same with N full matches (1-50)
  CounterflySim resume           continue the last batch (Ctrl+C stops cleanly at any time)
  CounterflySim status           show the last batch
  CounterflySim evaluate         last batch against its starting flies, 8 frozen matches
  CounterflySim install          put the last batch's flies into the game (keeps a backup)
  CounterflySim bench [seconds]  speed of FlySim and of the managed step on the same match

  --cores N   use at most N logical processors (default: all of them)

Batches are saved under experiments/ and open in the game's Training panel too.";
    static readonly string Active=Files.PathOf("experiments/active-defusal-v2-10.fwpolicy");
    static readonly string LastBatch=Files.PathOf("experiments/last-training.txt");
    static volatile TrainingRun running;

    static int Main(string[] args){
        try{Console.OutputEncoding=new UTF8Encoding(false);}catch{}
        var rest=new List<string>(args);
        int at=rest.IndexOf("--cores");
        if(at>=0){
            int cores;if(at+1>=rest.Count||!int.TryParse(rest[at+1],out cores)||cores<1)return Fail("--cores needs a number");
            rest.RemoveRange(at,2);LimitCores(cores);
        }
        string command=rest.Count>0?rest[0].ToLowerInvariant():"train";
        if(command=="help"||command=="-h"||command=="--help"||command=="/?"){Console.WriteLine(Usage);return 0;}
        try{
            switch(command){
                case "train":{int n=3;if(rest.Count>1&&(!int.TryParse(rest[1],out n)||n<1||n>50))return Fail("train takes a match count from 1 to 50");return Train(n);}
                case "resume":return Resume();
                case "status":return Status();
                case "evaluate":return Evaluate();
                case "install":return Install();
                case "bench":{double s=20;if(rest.Count>1&&!double.TryParse(rest[1],NumberStyles.Float,CultureInfo.InvariantCulture,out s))return Fail("bench takes simulated seconds");return Bench(Math.Max(1,Math.Min(600,s)));}
                default:Console.WriteLine(Usage);return 2;
            }
        }catch(Exception e){return Fail(e.Message);}
    }
    static int Fail(string why){Console.Error.WriteLine("counterfly sim: "+Plain(why));return 1;}
    // Logical processors 0..N-1, which are separate physical cores first on most CPUs.
    static void LimitCores(int cores){
        cores=Math.Min(cores,Math.Min(Environment.ProcessorCount,63));
        try{Process.GetCurrentProcess().ProcessorAffinity=(IntPtr)((1L<<cores)-1);}catch{}
        int allowed=Allowed();
        if(allowed>cores)Console.WriteLine("Could not limit this process to {0} processors here; on Linux start it with: taskset -c 0-{1} (counterfly.sh does).",cores,cores-1);
        else Console.WriteLine("Using {0} of {1} logical processors.",allowed,Environment.ProcessorCount);
    }
    // Processors the OS lets this process use. Mono on Linux ignores ProcessorAffinity, so ask the kernel.
    static int Allowed(){
        try{
            if(File.Exists("/proc/self/status"))foreach(var line in File.ReadAllLines("/proc/self/status"))if(line.StartsWith("Cpus_allowed_list:")){
                int n=0;foreach(var part in line.Substring(18).Trim().Split(',')){var r=part.Split('-');n+=r.Length==2?int.Parse(r[1])-int.Parse(r[0])+1:1;}return n;}
            long mask=(long)Process.GetCurrentProcess().ProcessorAffinity;int c=0;while(mask!=0){c+=(int)(mask&1);mask>>=1;}return c;
        }catch{return Environment.ProcessorCount;}
    }
    // Console text without typographic characters that some terminals (Wine's included) cannot show.
    static string Plain(string s){
        return (s??"").Replace("·","-").Replace("–","-").Replace("—","-").Replace("×","x").Replace("−","-").Replace("…","...").Replace("\n"," ");
    }

    static Settings CounterSettings(){
        var settings=Files.Read<Settings>(Files.PathOf("settings.json"));
        string why;settings.RoundMap=CounterMap.Inspect(out why);if(settings.RoundMap==null)throw new InvalidDataException(why);
        settings.Mode=ArenaMode.Counterfly;settings.Flies=10;settings.Map=settings.RoundMap.Arena;settings.Check();
        return settings;
    }
    static Graph Load(){
        Console.WriteLine("Loading the FlyWire connectome...");
        var g=new Graph();FlySim.For(g);
        Console.WriteLine("Brains: {0} ({1:N0} neurons, {2:N0} connections each).",Plain(FlySim.Status),g.N,g.E);
        return g;
    }
    // The flies the game would show: Session's startup without the window and its worker thread.
    static World Watched(Graph g){
        var w=new World(g,CounterSettings());
        Directory.CreateDirectory(Files.PathOf("experiments"));
        if(!File.Exists(Active)){
            string original=Files.PathOf("experiments/active-12.fwpolicy");
            if(File.Exists(original)){var roster=Files.Read<PolicyFile>(original);var previous=new World(g,roster.Config);
                roster.Apply(previous,true);w.Inherit(previous,false,false,false);}
        }
        if(File.Exists(Active)){var saved=Files.Read<PolicyFile>(Active);saved.Apply(w,true);w.Config.Learning=saved.Config.Learning;}
        return w;
    }
    static string Folder(){
        if(!File.Exists(LastBatch))throw new InvalidOperationException("No saved batch yet. Start one with: CounterflySim train");
        string folder=File.ReadAllText(LastBatch).Trim();
        // The game under Wine writes Z:\home\..., under Mono /home/...: accept either.
        if(Path.DirectorySeparatorChar=='/'&&folder.Length>2&&folder.StartsWith("Z:",StringComparison.OrdinalIgnoreCase))folder=folder.Substring(2).Replace('\\','/');
        else if(Path.DirectorySeparatorChar=='\\'&&folder.StartsWith("/"))folder="Z:"+folder.Replace('/','\\');
        if(!File.Exists(Path.Combine(folder,"batch.json")))throw new InvalidOperationException("The last batch is missing: "+folder);
        return folder;
    }

    static int Train(int matches){
        var g=Load();var w=Watched(g);w.Config.Learning=true;
        var job=new TrainingRun(g,TrainingRun.NewFolder());
        job.Prepare(w,matches,600,true);
        Files.Atomic(LastBatch,f=>{var b=Encoding.UTF8.GetBytes(job.Folder);f.Write(b,0,b.Length);});
        Console.WriteLine("New batch: {0}",job.Folder);
        Console.WriteLine("Curriculum of 24 short episodes, the frozen short-match gate, then {0} full {1} if the gate passes.",matches,matches==1?"match":"matches");
        return Watch(job,true);
    }
    static int Resume(){
        var g=Load();string folder=Folder();
        var state=Files.Read<BatchState>(Path.Combine(folder,"batch.json"));
        var job=new TrainingRun(g,folder){Completed=state.Completed};
        Console.WriteLine("Resuming {0} ({1} of {2} full matches done).",folder,state.Completed,state.Requested);
        return Watch(job,true);
    }
    static int Evaluate(){
        var g=Load();string folder=Folder();
        var state=Files.Read<BatchState>(Path.Combine(folder,"batch.json"));
        if(state.Completed==0)Console.WriteLine("No full match finished in this batch yet: this compares its starting flies with themselves.");
        var job=new TrainingRun(g,folder){Completed=state.Completed};
        return Watch(job,false);
    }

    // Runs the job on its own thread and reports until it finishes or Ctrl+C stops it.
    static int Watch(TrainingRun job,bool train){
        running=job;
        ConsoleCancelEventHandler stop=(o,e)=>{e.Cancel=true;var r=running;if(r!=null&&!r.Stop){r.Stop=true;Console.WriteLine();Console.WriteLine("Stopping after the current world step and saving...");}};
        Console.CancelKeyPress+=stop;
        var clock=Stopwatch.StartNew();long firstStep=Interlocked.Read(ref World.Stepped);
        if(train)job.Start();else job.Evaluate();
        var seen=new Seen(job.Folder);
        long lastSteps=firstStep;double lastWall=0,rate=0,lastPrint=0;string lastStatus=null;
        int every=Console.IsOutputRedirected?60:10; // seconds between status lines while nothing else is printed
        while(job.Busy){
            Thread.Sleep(500);
            double wall=clock.Elapsed.TotalSeconds;long steps=Interlocked.Read(ref World.Stepped);
            if(wall-lastWall>=2){double now=(steps-lastSteps)*World.Dt/(wall-lastWall);rate=rate==0?now:rate*.6+now*.4;lastSteps=steps;lastWall=wall;}
            foreach(var line in seen.News()){Console.WriteLine(line);lastPrint=wall;}
            string status=Plain(job.Status);
            if(wall-lastPrint>=every||status!=lastStatus&&wall-lastPrint>=3){
                Console.WriteLine("[{0}] {1} - {2:0.0}x real time",Clock(wall),status,rate);lastPrint=wall;lastStatus=status;}
        }
        foreach(var line in seen.News())Console.WriteLine(line);
        Console.CancelKeyPress-=stop;running=null;
        double total=clock.Elapsed.TotalSeconds,sim=(Interlocked.Read(ref World.Stepped)-firstStep)*World.Dt;
        Console.WriteLine("{0}. {1:0} simulated seconds in {2} ({3:0.0}x real time).",Plain(job.Failure!=null?"Stopped: "+job.Failure:job.Status),sim,Clock(total),total>0?sim/total:0);
        if(job.Stop)Console.WriteLine("Continue later with: CounterflySim resume");
        else if(train)Summary(job.Folder);
        else if(job.Result!=null){
            Console.WriteLine("Starting flies: "+Plain(Evaluation.Summary(job.Result.Before)));
            Console.WriteLine("Trained flies:  "+Plain(Evaluation.Summary(job.Result.After)));
        }
        return job.Failure!=null?1:0;
    }
    static string Clock(double seconds){var t=TimeSpan.FromSeconds(seconds);return string.Format("{0:00}:{1:00}:{2:00}",(int)t.TotalHours,t.Minutes,t.Seconds);}

    // New curriculum episodes, gate trials and full matches, read from the batch's own files.
    sealed class Seen {
        readonly string folder;int episodes=-1,trials=-1,matches=-1;
        public Seen(string folder){this.folder=folder;News();}
        T Read<T>(string name) where T:class{string p=Path.Combine(folder,name);try{return File.Exists(p)?Files.Read<T>(p):null;}catch(Exception){return null;}}
        public List<string> News(){
            var lines=new List<string>();bool first=episodes<0;
            var course=Read<CurriculumState>("curriculum.json");
            int count=course==null?0:course.Episodes.Count;
            if(!first)for(int i=Math.Max(0,episodes);i<count;i++){var e=course.Episodes[i];
                lines.Add(string.Format("  episode {0,2}/24  {1,-17} {2,2} bought  {3} planted  {4} defused  {5,5:0.0} sim s in {6,4:0.0} s",
                    i+1,Plain(e.Group),e.Shop,e.Plants,e.Defuses,e.Sim,e.Wall));}
            episodes=count;
            var paired=Read<List<CurriculumEpisode>>("paired-evaluation.json");
            count=paired==null?0:paired.Count;
            if(!first)for(int i=Math.Max(0,trials);i<count;i++){var e=paired[i];
                lines.Add(string.Format("  gate trial {0}/8  {1,-9} score {2:+0;-0;0}  {3}",i+1,e.Candidate?"trained":"reference",e.Score,Plain(e.Result)));}
            trials=count;
            var batch=Read<BatchState>("batch.json");
            count=batch==null?0:batch.Matches.Count;
            if(!first)for(int i=Math.Max(0,matches);i<count;i++){var m=batch.Matches[i];
                lines.Add(string.Format("  full match {0}  {1}  {2:0} sim s in {3:0} s",i+1,Plain(m.Result),m.Sim,m.Wall));}
            matches=count;
            return lines;
        }
    }

    static void Summary(string folder){
        var course=Path.Combine(folder,"curriculum.json");var gate=Path.Combine(folder,"comparison-summary.json");
        if(File.Exists(course)){var c=Files.Read<CurriculumState>(course);
            Console.WriteLine("Curriculum: {0}/24 episodes, movement {1}/{2}, shop {3}/{4}, plants {5}/{6}, defuses {7}/{8} - {9}.",c.Next,c.MovementPasses,c.RequiredMovement,
                c.ShopPasses,c.RequiredShops,c.PlantPasses,c.RequiredPlants,c.DefusePasses,c.RequiredDefuses,Plain(c.Stage));}
        if(File.Exists(gate)){var s=Files.Read<CurriculumComparison>(gate);
            Console.WriteLine("Short-match gate: {0} improved, {1} tied, {2} worse - {3}.",s.Better,s.Unchanged,s.Worse,s.ReadyForFull?"passed":"not passed");}
        var state=Files.Read<BatchState>(Path.Combine(folder,"batch.json"));
        if(state.Completed>0)Console.WriteLine("{0} full {1} trained. Compare with: CounterflySim evaluate   Use in the game: CounterflySim install",state.Completed,state.Completed==1?"match":"matches");
        else if(File.Exists(Path.Combine(folder,"candidate.fwpolicy")))Console.WriteLine("The curriculum's flies are saved as provisional: CounterflySim install puts them in the game anyway.");
        Console.WriteLine("Files: "+folder);
    }

    static int Status(){
        string folder=Folder();var state=Files.Read<BatchState>(Path.Combine(folder,"batch.json"));
        Console.WriteLine("Last batch: {0}",folder);
        Console.WriteLine("{0} of {1} full matches{2}.",state.Completed,state.Requested,state.Partial?", one stopped part-way (CounterflySim resume)":"");
        foreach(var m in state.Matches)Console.WriteLine("  {0}  {1:0} sim s in {2:0} s",Plain(m.Result),m.Sim,m.Wall);
        Summary(folder);return 0;
    }

    // The batch's newest flies into experiments/active-defusal-v2-10.fwpolicy, which the game loads.
    static int Install(){
        string folder=Folder();var state=Files.Read<BatchState>(Path.Combine(folder,"batch.json"));
        string path=state.Completed>0?Path.Combine(folder,state.PolicyFile??"policy.json"):Path.Combine(folder,"candidate.fwpolicy");
        if(!File.Exists(path))throw new InvalidOperationException("This batch has no trained flies yet.");
        var g=Load();var w=Watched(g);var policy=Files.Read<PolicyFile>(path);policy.Check(w);
        if(!policy.Roster.Select(f=>f.Id).SequenceEqual(w.Roster.Select(f=>f.Id)))
            throw new InvalidOperationException("The batch trained other individuals than the game's current flies. Load it in the game: Training > Load training > "+path);
        policy.Apply(w,false);
        if(File.Exists(Active)){string backup=Files.PathOf("experiments/active-defusal-v2-10.before-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".fwpolicy");File.Copy(Active,backup);Console.WriteLine("Previous flies kept in "+backup);}
        Files.JsonFile(Active,PolicyFile.From(w));
        Console.WriteLine("Installed {0}{1}. Close the game first if it is open, or it saves its own flies over these.",path,state.Completed>0?"":" (provisional: the gate did not pass)");
        return 0;
    }

    // The same seeded match twice: FlySim brains, then managed brains. Same state at the end, or it says so.
    static int Bench(double seconds){
        var g=Load();int frames=(int)Math.Round(seconds/World.Dt);
        Func<bool,Tuple<double,string>> run=native=>{
            FlySim.ForceManaged=!native;
            try{
                var w=Watched(g);w.Config.Learning=false;
                var clock=Stopwatch.StartNew();for(int f=0;f<frames&&!w.Ended;f++)w.Step();
                double wall=clock.Elapsed.TotalSeconds;
                using(var m=new MemoryStream()){
                    using(var bw=new BinaryWriter(m)){foreach(var b in w.Brains)b.Save(bw);foreach(var b in w.Bodies){bw.Write(b.X);bw.Write(b.Y);bw.Write(b.Z);bw.Write(b.Damage);}}
                    return Tuple.Create(w.Sim/wall,Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(m.ToArray())).Substring(0,12));
                }
            }finally{FlySim.ForceManaged=false;}
        };
        Console.WriteLine("Dust II, 10 flies, {0:0} simulated seconds each.",seconds);
        Tuple<double,string> fast=null;
        if(FlySim.Active){fast=run(true);Console.WriteLine("FlySim:  {0,5:0.00}x real time   state {1}",fast.Item1,fast.Item2);}
        var slow=run(false);Console.WriteLine("Managed: {0,5:0.00}x real time   state {1}",slow.Item1,slow.Item2);
        if(fast!=null)Console.WriteLine(fast.Item2==slow.Item2?"Same match to the last bit, {0:0.0} times faster.":"The two runs differ: please report this.",fast.Item1/slow.Item1);
        return fast==null||fast.Item2==slow.Item2?0:1;
    }
}
}
