using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace FlyWireArena {
internal sealed class Sample {
    public readonly double NeuralMilliseconds,PhysicsMilliseconds;
    public readonly int NeuralJobsQueued,NeuralJobsCompleted;
    public readonly long Published=Stopwatch.GetTimestamp();public readonly Body[] Previous;public readonly long PreviousTick;
    public readonly CounterRound Round;
    public readonly Pickup[] Sites;
    public double[] TaskTotal,TaskCombat,TaskPenalty,TaskPoint,TaskTerminal,TaskDelta;public int[] TaskAdvance,TaskWait,TaskDescend,TaskContinue;public long[] TaskUpdates;
    public ArenaShot[] Shots; public Individual[] Roster;public ControlState Control; public int Frame; public double Time; public Body[] Bodies; public double[][] Readout,Weights;
    public int[] Spikes; public Entry[] Events; public string Result; public Settings Config;
    /// <summary>Copies of the phones while they are in play (Bomb Defusal with doomscrolling, Scroll Lab), else null.</summary>
    public Scroller[] Phones;
    public Sample(World w,Sample prior=null) {
        NeuralMilliseconds=w.NeuralMilliseconds;PhysicsMilliseconds=w.PhysicsMilliseconds;
        NeuralJobsQueued=w.NeuralJobsQueued;NeuralJobsCompleted=w.NeuralJobsCompleted;
        Round=w.IsCounter?w.Round.Snapshot():null;Sites=w.Sites.Select(p=>p.Copy()).ToArray();
        if(prior!=null&&prior.Frame+1==w.Frame){Previous=prior.Bodies;PreviousTick=prior.Published;}
        var task=w.Book.Flies;TaskTotal=task.Select(f=>f.Combat+f.Penalty+f.Objective+f.Terminal).ToArray();
        TaskCombat=task.Select(f=>f.Combat).ToArray();TaskPenalty=task.Select(f=>f.Penalty).ToArray();TaskPoint=task.Select(f=>f.Objective).ToArray();
        TaskTerminal=task.Select(f=>f.Terminal).ToArray();TaskUpdates=task.Select(f=>f.Policy.Updates).ToArray();TaskDelta=task.Select(f=>f.Policy.LastChange).ToArray();
        TaskAdvance=task.Select(f=>f.Advance).ToArray();TaskWait=task.Select(f=>f.Wait).ToArray();TaskDescend=task.Select(f=>f.Descend).ToArray();TaskContinue=task.Select(f=>f.Continue).ToArray();
        Shots=w.Shots.Select(p=>p.Copy()).ToArray();Roster=w.Roster.Select(f=>f.Copy()).ToArray();Control=w.Control.Copy();Frame=w.Frame;Time=w.Sim;Result=w.Result;Config=w.Config.Copy();
        Bodies=w.Bodies.Select(b=>b.Copy()).ToArray();
        Phones=w.Scrolls?w.Phones.Select(p=>p.Copy()).ToArray():null;
        Readout=w.Brains.Select(b=>(double[])b.Signal.Clone()).ToArray();
        Weights=w.Brains.Select(b=>(double[])b.Gain.Clone()).ToArray();
        Spikes=w.Brains.Select(b=>b.WindowSpikes).ToArray();Events=w.Events.Skip(Math.Max(0,w.Events.Count-28)).ToArray();
    }
}
public sealed class MemoryFile { public string Graph,Model,PolicyVersion; public double[] Gain,RoundWeights,RoundIntent;public long RoundIntentUpdates;public ObjectivePolicy Objective; }
internal sealed class Session : IDisposable {
    public readonly VideoMemory Video=new VideoMemory();
    public const string Model="Arena LIF 1.0";
    public Graph Graph; public World World; public volatile Sample Latest;
    readonly object gate=new object(); readonly Thread worker;
    volatile bool closed; public volatile bool Paused; public volatile int SpeedPercent=100;
    public volatile string Error;
    long jobStarted;public volatile int WorkerStarted,WorkerFinished;
    public double PendingSeconds{get{long started=Interlocked.Read(ref jobStarted);return started==0?0:(Stopwatch.GetTimestamp()-started)/(double)Stopwatch.Frequency;}}
    public string Watchdog{
        get{
            if(Error!=null)return "Simulation step failed";
            if(!Paused&&Latest.Result==""&&PendingSeconds>5)return "Simulation step overdue";
            if(!Paused&&Latest.Result==""&&(Stopwatch.GetTimestamp()-Latest.Published)/(double)Stopwatch.Frequency>8)return "No simulation ticks published";
            return "";
        }
    } public double Achieved,Fps;
    public bool Persist;bool savedOnClose;
    readonly System.Collections.Generic.Dictionary<string,PolicyFile> previousModes=new System.Collections.Generic.Dictionary<string,PolicyFile>();
    string ActiveFile{get{return Files.PathOf("experiments/active-"+(World.IsCounter?"defusal-v2-":World.IsLab?"lab-":"")+World.Bodies.Length+".fwpolicy");}}
    public void SaveActive(){if(Persist)lock(gate){Files.JsonFile(ActiveFile,PolicyFile.From(World));Doomscroll.Store(World);}}
    internal void PolicyFileIO(string path,bool load){lock(gate){
        if(load){Files.Read<PolicyFile>(path).Apply(World,false);Latest=new Sample(World);}
        else Files.JsonFile(path,PolicyFile.From(World));
    }}
    internal bool SamePolicyRoster(string path){var policy=Files.Read<PolicyFile>(path);lock(gate){policy.Check(World);return policy.Roster.Select(f=>f.Id).SequenceEqual(World.Roster.Select(f=>f.Id));}}
    internal void PrepareBatch(TrainingRun run,int count,int seconds,bool fast,int selected,bool follow){lock(gate){World.Watched=selected;World.Chase=follow;run.Prepare(World,count,seconds,fast);}}
    public Session(Graph g,Settings c,bool persist=false,PolicyFile startup=null) {
        Graph=g;World=new World(g,c);Persist=persist;
        if(persist){
            Directory.CreateDirectory(Files.PathOf("experiments"));
            if(World.IsCounter&&!File.Exists(ActiveFile)){
                string original=Files.PathOf("experiments/active-12.fwpolicy");
                if(File.Exists(original)){var roster=Files.Read<PolicyFile>(original);var previous=new World(g,roster.Config);
                    roster.Apply(previous,true);World.Inherit(previous,false,false,false);}
            }
            if(File.Exists(ActiveFile)){var saved=Files.Read<PolicyFile>(ActiveFile);saved.Apply(World,true);World.Config.Learning=saved.Config.Learning;}
            Doomscroll.Restore(World);
            string baseline=Files.PathOf("experiments/watched-baseline-"+(World.IsCounter?"defusal-v2-":World.IsLab?"lab-":"")+World.Bodies.Length+".fwpolicy");
            if(!File.Exists(baseline))Files.JsonFile(baseline,PolicyFile.From(World));
        }
        if(startup!=null)startup.Apply(World,true);
        Latest=new Sample(World);
        worker=new Thread(Loop){IsBackground=true,Name="Connectome integration"};worker.Start();
    }
    void Loop() {
        var sw=Stopwatch.StartNew();double next=0,interval=0;int ticks=0;
        try {
            while(!closed) {
                double now=sw.Elapsed.TotalSeconds;
                if(now-interval>=.75) {Achieved=ticks*World.Dt/(now-interval);interval=now;ticks=0;}
                if(Paused || Latest.Result!="" || Error!=null) {next=now;Thread.Sleep(5);continue;}
                if(now<next) {Thread.Sleep(1);continue;}
                lock(gate) {
                    if(Paused||World.Ended||Error!=null) continue;
                    long begin=Stopwatch.GetTimestamp();Interlocked.Exchange(ref jobStarted,begin);WorkerStarted++;
                    try{World.Step();Latest=new Sample(World,Latest);WorkerFinished++;if(World.Ended)SaveActive();}
                    catch(Exception e){Error=e.ToString();Paused=true;}
                    finally{Interlocked.Exchange(ref jobStarted,0);}
                    NeuralWorkerMs.Add((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);
                }
                ticks++;next=Math.Max(next+World.Dt*100/SpeedPercent,sw.Elapsed.TotalSeconds-.035);
            }
        } catch(Exception e) {Error=e.ToString();Paused=true;}
    }
    internal readonly StepTimes NeuralWorkerMs=new StepTimes();
    internal sealed class StepTimes{
        readonly double[] samples=new double[256];int index,count;
        public void Add(double ms){lock(samples){samples[index++%samples.Length]=ms;count=Math.Min(samples.Length,count+1);}}
        public double Median(){lock(samples){return count==0?0:samples.Take(count).OrderBy(v=>v).ElementAt(count/2);}}
    }
    public void PauseAtBoundary(){
        Paused=true;if(!Monitor.TryEnter(gate,1000))throw new InvalidOperationException("A simulation step is still pending. The last published frame is available in Advanced.");
        try{if(Error==null)Latest=new Sample(World);}finally{Monitor.Exit(gate);}
    }
    /// <summary>Buy for one fly from the HUD buy menu. Returns false when the shop rules refuse it.</summary>
    internal bool Buy(int fly,ShopItem item){lock(gate){
        if(!World.IsCounter||World.Ended||Error!=null)return false;
        bool ok=World.SpectatorBuy(fly,item);if(ok&&Paused)Latest=new Sample(World);return ok;
    }}
    /// <summary>Trains one fly's feed (Scroll Lab buttons). Returns what happened, for the HUD.</summary>
    internal string Feed(int fly,string command,int category=-1){lock(gate){
        if(World.Phones==null||Error!=null)return "No phones here";
        string note=World.FeedCommand(fly,command,category);Latest=new Sample(World);return note;
    }}
    public void StepOnce() {Paused=true;lock(gate){World.Step();Latest=new Sample(World);}}
    public void Reset(Settings c,bool keep,bool resetInterventions=false,bool newRoster=false) {
        c.Check();lock(gate) {
            var fresh=new World(Graph,c);
            if(World.IsCounter!=fresh.IsCounter){
                string leaving=ActiveFile;previousModes[leaving]=PolicyFile.From(World);if(Persist)SaveActive();
                var old=World;World=fresh;string target=ActiveFile;World=old;
                PolicyFile prior;if(!newRoster&&keep&&(previousModes.TryGetValue(target,out prior)||(Persist&&File.Exists(target)&&(prior=Files.Read<PolicyFile>(target))!=null))){
                    prior.Apply(fresh,true);if(resetInterventions)foreach(var individual in fresh.Roster){individual.Appetitive=new SignalControl();individual.Arousal=new SignalControl();}
                }else{
                    fresh.Inherit(old,false,resetInterventions,newRoster);
                    if(!newRoster&&fresh.Bodies.Length>old.Bodies.Length&&previousModes.TryGetValue(target,out prior)){
                        prior.Check(fresh);for(int i=old.Bodies.Length;i<fresh.Bodies.Length;i++)prior.Install(fresh,i,i,true);
                    }
                }
            }else fresh.Inherit(World,keep,resetInterventions,newRoster);
            if(!newRoster)Doomscroll.Carry(World,fresh);
            World=fresh;Error=null;Latest=new Sample(World);
        }
    }
    public void ChangeMap(ArenaMap map){
        lock(gate){
            if(!World.IsControl||map==ArenaMap.Chamber)throw new InvalidOperationException("A live transfer needs two control-point maps.");
            if(World.Config.Map==map)return;
            World.Shots.Clear();World.Config.Map=map;foreach(var f in World.Book.Flies)f.Discard();
            for(int i=0;i<World.Bodies.Length;i++){
                var body=World.Bodies[i];int side=World.Config.SwapBases?1-body.Team:body.Team;var p=map==ArenaMap.Trenches?Trench.Slot(side,i%6):City.SpawnSlot(side,i%6);
                body.X=p.X;body.Y=p.Y;body.Z=p.Z;body.Target=-1;World.CancelActions(body);body.Angle=side==0?0:Math.PI;
                body.ResetEngagement();body.BurstAt=-10000;
                body.SeenPickup=-1;body.SeenInstance=body.ClaimIntent=0;
            }
            World.PlaceSites(false);World.ValidateEquipment();World.Control.InsideA=World.Control.InsideB=0;Latest=new Sample(World);
        }
    }
    public void Intervene(string id,SignalTarget target,Adjustment setting,bool both=false){
        lock(gate){
            if(World.Ended)throw new InvalidOperationException("Start a new match to edit interventions.");
            World.QueueControl(id,target,setting);
            if(both)World.QueueControl(id,target==SignalTarget.Appetitive?SignalTarget.Arousal:SignalTarget.Appetitive,setting);
            Latest=new Sample(World);
        }
    }
    public void SetLearning(bool enabled) {lock(gate){World.LearningEnabled(enabled);Latest=new Sample(World);}}
    public void Forget(int i) {lock(gate){World.Brains[i].ClearLearning();if(World.IsCounter){Array.Clear(World.Round.Flies[i].Weights,0,6);Array.Clear(World.Round.Flies[i].Trace,0,6);Array.Clear(World.Round.Flies[i].Intent,0,14);Array.Clear(World.Round.Flies[i].IntentTrace,0,14);World.Round.Flies[i].IntentUpdates=0;}World.Book.Flies[i].Policy=new ObjectivePolicy{RandomState=World.Book.Flies[i].Policy.RandomState};World.Book.Flies[i].Discard();Latest=new Sample(World);}}
    public void Memory(int i,string path,bool load) {
        lock(gate) {
            var b=World.Brains[i];
            if(load) {
                var d=Files.Read<MemoryFile>(path);
                if(d.Model!=Model || d.Graph!=Graph.Hash || d.Gain==null || d.Gain.Length!=6 || d.Gain.Any(v=>!(v>=-1&&v<=1)))throw new InvalidDataException("Incompatible learned state");
                if(World.IsCounter!=(d.PolicyVersion==PolicyFile.CounterVersion))throw new InvalidDataException("Policy belongs to another mode.");
                if(World.IsCounter){if(!PolicyFile.ValidRound(d.RoundWeights)||d.RoundIntent!=null&&!PolicyFile.ValidIntent(d.RoundIntent))throw new InvalidDataException("Invalid Counterfly weights.");World.Round.Flies[i].Weights=(double[])d.RoundWeights.Clone();World.Round.Flies[i].Intent=d.RoundIntent==null?new double[14]:(double[])d.RoundIntent.Clone();World.Round.Flies[i].IntentUpdates=d.RoundIntentUpdates;Array.Clear(World.Round.Flies[i].IntentTrace,0,14);Array.Clear(World.Round.Flies[i].Trace,0,6);}
                if(d.Objective!=null&&!World.IsCounter){if(!World.CompatiblePolicy(d.PolicyVersion))throw new InvalidDataException("Incompatible objective readout");d.Objective.Check();}
                b.ClearLearning();d.Gain.CopyTo(b.Gain,0);var fly=World.Book.Flies[i];fly.Discard();
                if(d.Objective!=null)fly.Policy=d.Objective.Copy();Latest=new Sample(World);
            } else Files.JsonFile(path,new MemoryFile{Model=Model,Graph=Graph.Hash,Gain=b.Gain,RoundWeights=World.IsCounter?World.Round.Flies[i].Weights:null,RoundIntent=World.IsCounter?World.Round.Flies[i].Intent:null,RoundIntentUpdates=World.IsCounter?World.Round.Flies[i].IntentUpdates:0,PolicyVersion=World.IsCounter?PolicyFile.CounterVersion:World.PolicyVersion,Objective=World.Book.Flies[i].Policy});
        }
    }
    public void Checkpoint(string path,bool load,int watched=0,bool chase=false) {lock(gate){if(load){World=World.Load(Graph,path);Error=null;Latest=new Sample(World);Paused=true;}else {World.Watched=watched;World.Chase=chase;World.Save(path);}}}
    public void Export(string folder) {
        lock(gate) {
            Directory.CreateDirectory(folder);
            Files.JsonFile(Path.Combine(folder,"run.json"),new {model=Model,dataset="FlyWire FAFB v783",graph_sha256=Graph.Hash,
                neurons_per_fly=Graph.N,directed_pairs=Graph.E,anatomical_synapses=Graph.Anatomy,
                settings=World.Config,map_name=MapCard.Name(World.Config.Map),trench_layout=World.IsTrench?new{width_mm=2*Trench.HalfX,depth_mm=2*Trench.HalfY,ground_at_point=Trench.Height(0),spawns=Enumerable.Range(0,12).Select(i=>Trench.Slot(i/6,i%6)).ToArray()}:null,city_layout=World.IsCity?new{width_mm=City.HalfX*2,depth_mm=City.HalfY*2,buildings=City.Lots.Length,spawn_a=Enumerable.Range(0,18).Select(slot=>City.SpawnSlot(0,slot)).ToArray(),spawn_b=Enumerable.Range(0,18).Select(slot=>City.SpawnSlot(1,slot)).ToArray()}:null,
                individual_controls=World.Roster,match_initialization=World.MatchResetPolicy,intervention_modes=new[]{"Natural","Temporary","Persistent"},intervention_reset_policy="Retain for continuing individuals unless explicitly cleared",simulated_seconds=World.Sim,neural_step_ms=1,physics_step_ms=20,
                achieved_speed=Achieved,fps=Fps,requested_speed=SpeedPercent/100.0,
                hardware=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER")),logical_processors=Environment.ProcessorCount,
                os=Environment.OSVersion.ToString(),cpu_backend="x64 .NET / sparse events",peak_working_set_bytes=Process.GetCurrentProcess().PeakWorkingSet64,
                gpu_local_peak_bytes=Video.LocalPeak,gpu_nonlocal_peak_bytes=Video.NonLocalPeak,gpu_samples=Video.Samples,
                control_point=World.Control,score_a=World.Control.Score(0,World.Config),score_b=World.Control.Score(1,World.Config),result=World.Result,retained_events=World.Events.Count});
            Files.JsonFile(Path.Combine(folder,"interventions.json"),World.Changes);
            using(var s=new StreamWriter(Path.Combine(folder,"events.csv"))) {
                s.WriteLine("world_step,fly,other,observation");
                foreach(var e in World.Events)s.WriteLine("{0},{1},{2},\"{3}\"",e.Step,e.Fly+1,e.Other+1,e.Text.Replace("\"","\"\""));
            }
            using(var s=new StreamWriter(Path.Combine(folder,"flies.csv"))) {
                s.WriteLine("id,action,damage,energy,fatigue,nociceptive,appetitive,aversive,hits,received,food,distance_mm,spikes,team,respawns,knockouts");
                for(int i=0;i<World.Bodies.Length;i++) {
                    var b=World.Bodies[i];s.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8},{9},{10:R},{11:R},{12},{13},{14},{15}",
                        i+1,b.Action,b.Damage,b.Energy,b.Fatigue,b.Noci,b.Positive,b.Negative,b.Hits,b.Received,b.Food,b.Distance,World.Brains[i].TotalSpikes,b.Team,b.Respawns,b.Knockouts));
                }
            }
        }
    }
    public void Dispose() {closed=true;bool stopped=worker.Join(1500);if(!savedOnClose){if(stopped&&Error==null)SaveActive();savedOnClose=true;Video.Dispose();}}
}
}
