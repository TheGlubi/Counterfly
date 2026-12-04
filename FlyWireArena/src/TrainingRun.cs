using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
namespace FlyWireArena {
public sealed partial class Settings {
    [System.ComponentModel.Category("Match")] public bool SwapBases {get;set;}
}
public sealed class PolicyFile {
    public const string CounterVersion="counterfly-defusal-policy-2";
    public double[][] RoundWeights,RoundIntents;
    public long[] RoundIntentUpdates;
    public int IntentSchema;
    internal static bool ValidIntent(double[] values){return values!=null&&values.Length==14&&values.All(v=>v>=-3&&v<=3);}

    internal static bool ValidRound(double[] w){return w!=null&&w.Length==6&&w.All(v=>v>=-2&&v<=2);}
    public string Version,Graph,Model;
    public Settings Config;
    public Individual[] Roster;
    public ObjectivePolicy[] Policies;
    public double[][] Gains;
    internal static PolicyFile From(World w){
        return new PolicyFile{Version=w.IsCounter?CounterVersion:World.PolicyVersion,IntentSchema=w.IsCounter?1:0,RoundIntents=w.IsCounter?w.Round.Flies.Select(f=>(double[])f.Intent.Clone()).ToArray():null,
            RoundIntentUpdates=w.IsCounter?w.Round.Flies.Select(f=>f.IntentUpdates).ToArray():null,RoundWeights=w.IsCounter?w.Round.Flies.Select(f=>(double[])f.Weights.Clone()).ToArray():null,Model=Session.Model,Graph=w.Graph.Hash,Config=w.Config.Copy(),
            Roster=w.Roster.Select(f=>f.Copy()).ToArray(),Policies=w.Book.Flies.Select(f=>f.Policy.Copy()).ToArray(),Gains=w.Brains.Select(b=>(double[])b.Gain.Clone()).ToArray()};
    }
    internal void Check(World w){
        int n=w.Bodies.Length;
        if((w.IsCounter?(Version!=CounterVersion||RoundWeights==null||RoundWeights.Length!=n||RoundWeights.Any(v=>!ValidRound(v))):!World.CompatiblePolicy(Version))||Model!=Session.Model||Graph!=w.Graph.Hash||Policies==null||Gains==null||Roster==null||
           Policies.Length!=n||Gains.Length!=n||Roster.Length!=n||Roster.Select(f=>f.Id).Distinct().Count()!=n)throw new InvalidDataException("Policy, graph or roster is incompatible");
        if(w.IsCounter&&IntentSchema!=0&&(IntentSchema!=1||RoundIntents==null||RoundIntents.Length!=n||RoundIntents.Any(v=>!ValidIntent(v))||
            RoundIntentUpdates==null||RoundIntentUpdates.Length!=n||RoundIntentUpdates.Any(v=>v<0)))throw new InvalidDataException("Invalid intent policy.");
        Config.Check();
        for(int i=0;i<n;i++){
            Guid id;if(Roster[i].Name!=w.Roster[i].Name||!Guid.TryParse(Roster[i].Id,out id))throw new InvalidDataException("Incompatible fly identity");
            Policies[i].Check();if(Gains[i]==null||Gains[i].Length!=6||Gains[i].Any(v=>!(v>=-1&&v<=1)))throw new InvalidDataException("Invalid saved learning");
            foreach(var c in new[]{Roster[i].Appetitive,Roster[i].Arousal}){c.Active.Check();if(c.Pending!=null)c.Pending.Check();}
        }
    }
    internal void Install(World w,int dest,int source,bool birth){
        if(w.IsCounter){w.Round.Flies[dest].Weights=(double[])RoundWeights[source].Clone();Array.Clear(w.Round.Flies[dest].Trace,0,6);
            var current=w.Round.Flies[dest];current.Intent=IntentSchema==1?(double[])RoundIntents[source].Clone():new double[14];
            current.IntentUpdates=IntentSchema==1?RoundIntentUpdates[source]:0;Array.Clear(current.IntentTrace,0,14);}
        var f=w.Book.Flies[dest];f.Policy=Policies[source].Copy();f.Discard();
        Gains[source].CopyTo(w.Brains[dest].Gain,0);Array.Clear(w.Brains[dest].Eligibility,0,6);
        if(birth){w.Roster[dest]=Roster[source].Copy();w.Roster[dest].Name="F"+(dest+1).ToString("00");w.Roster[dest].ClearReadings();}
    }
    internal void Apply(World w,bool birth){Check(w);for(int i=0;i<Policies.Length;i++)Install(w,i,i,birth);}
}
public sealed class MatchMeasure {
    public string Match,Map,Result;public int Seed,Team,Outcome,Knockouts,Waits,Advances;
    public bool Swap,Manual;
    public double Sim,Wall,Difference,Participation,Combat,Penalty,Objective,Terminal;
    internal static MatchMeasure Read(World w,int team,double wall){
        var m=new MatchMeasure{Match=w.MatchId,Map=w.Config.Map.ToString(),Seed=w.Config.Seed,Swap=w.Config.SwapBases,Team=team,
            Result=w.Result,Manual=w.Book.Manual,Sim=w.Sim,Wall=wall,Difference=w.Control.Score(team,w.Config)-w.Control.Score(1-team,w.Config)};
        if(w.IsCounter){m.Difference=w.Round.Score[team]-w.Round.Score[1-team];m.Objective=w.Round.Activations+w.Round.Defuses;}
        m.Outcome=Math.Sign(m.Difference);
        for(int i=0;i<w.Bodies.Length;i++)if(w.Bodies[i].Team==team){
            var f=w.Book.Flies[i];m.Knockouts+=w.Bodies[i].Knockouts;m.Participation+=f.Occupied*World.Dt;
            m.Combat+=f.Combat;m.Penalty+=f.Penalty;m.Objective+=f.Objective;m.Terminal+=f.Terminal;
            m.Waits+=f.Wait;m.Advances+=f.Advance;
        }
        return m;
    }
}
public sealed class Evaluation {
    public List<MatchMeasure> Before=new List<MatchMeasure>(),After=new List<MatchMeasure>();
    public string PolicyHash,BaselineHash;
    internal static string Summary(List<MatchMeasure> m){
        int wins=m.Count(x=>x.Outcome>0),losses=m.Count(x=>x.Outcome<0),draws=m.Count(x=>x.Outcome==0);
        return string.Format("{0} {1} · {2} {3} · {4} {5}\nMean score difference {6:+0.00;-0.00;0}",wins,wins==1?"win":"wins",losses,losses==1?"loss":"losses",draws,draws==1?"draw":"draws",m.Average(x=>x.Difference));
    }
}
public sealed class BatchState {
    public int Requested,Completed,Seed,Seconds;
    public bool Fast,Partial;public string ResumeFile,PolicyFile;
    /// <summary>Full matches straight away, from the batch's starting flies, without the curriculum and its gate.</summary>
    public bool SkipCurriculum;public double CurrentEpisodeWall;
    /// <summary>Quick lesson: demonstrations without gates, then practice matches of ShortRounds rounds to win
    /// (no overtime), started only while the batch is within WallBudget wall seconds.</summary>
    public bool Teach;public int ShortRounds;public double WallBudget;
    public double Sim,Wall;
    public List<MatchMeasure> Matches=new List<MatchMeasure>();
}
internal sealed class TrainingRun {
    public readonly string Folder;public readonly Graph Graph;
    public volatile bool Stop,Busy;public volatile string Status="Ready",Failure;
    public volatile int Completed;
    public Evaluation Result;
    Thread thread;
    public TrainingRun(Graph graph,string folder){Graph=graph;Folder=folder;}
    public string FileAt(string name){return Path.Combine(Folder,name);}
    public static string NewFolder(){return Files.PathOf("experiments/training-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));}
    public void Prepare(World watched,int count,int seconds,bool fast){
        if(!watched.IsControl&&!watched.IsCounter)throw new InvalidOperationException("Start a control-point match first.");
        Directory.CreateDirectory(Folder);
        watched.Save(FileAt("watched-before.fwa"));var reference=PolicyFile.From(watched);
        Files.JsonFile(FileAt("pre-training.json"),reference);
        Files.JsonFile(FileAt("policy.json"),reference);
        Files.JsonFile(FileAt("batch.json"),new BatchState{Requested=count,Seed=watched.Config.Seed,Seconds=seconds,Fast=fast});
    }
    void Launch(Action action){
        if(Busy)throw new InvalidOperationException("A training job is running.");
        Stop=false;Failure=null;Busy=true;
        thread=new Thread(()=>{try{action();}catch(Exception e){Failure=e.Message;Status="Stopped · "+e.Message;}finally{Busy=false;}}){IsBackground=true,Name="Fly training"};
        thread.Start();
    }
    public string CommittedPolicy(){
        var state=Files.Read<BatchState>(FileAt("batch.json"));return FileAt(state.PolicyFile??"policy.json");
    }
    public void Start(){Result=null;Launch(Run);}
    public void Evaluate(){Launch(Compare);}
    public void Close(){Stop=true;if(thread!=null)thread.Join();}
    internal World NewEpisode(PolicyFile p,int seed,bool swap,int seconds,bool learn,int shortRounds=0){
        var c=p.Config.Copy();c.CitySeconds=seconds;c.Seed=seed;c.SwapBases=swap;c.Learning=learn;
        if(shortRounds>0&&c.Mode==ArenaMode.Counterfly){c.WinRounds=shortRounds;c.HalfRounds=shortRounds-1;c.Overtime=false;}
        var w=new World(Graph,c);p.Apply(w,true);return w;
    }
    public void Run(){
        var state=Files.Read<BatchState>(FileAt("batch.json"));Completed=state.Completed;
        var p=Files.Read<PolicyFile>(CommittedPolicy());
        var batchClock=Stopwatch.StartNew();
        if(p.Config.Mode==ArenaMode.Counterfly&&state.Completed==0&&!state.Partial&&!state.SkipCurriculum){
            var course=new CounterCurriculum(this,state.Teach);
            if(!course.Bootstrap(p))return;
            p=Files.Read<PolicyFile>(FileAt("candidate.fwpolicy"));
        }
        while(state.Completed<state.Requested){
            if(!state.Partial&&state.Completed>0&&state.WallBudget>0&&batchClock.Elapsed.TotalSeconds>=state.WallBudget){
                state.Requested=state.Completed;Files.JsonFile(FileAt("batch.json"),state);break; // Time is up: keep what is trained.
            }
            World w=state.Partial?World.Load(Graph,FileAt(state.ResumeFile??"resume.fwa")):NewEpisode(p,state.Seed+state.Completed,state.Completed%2==1,state.Seconds,true,state.ShortRounds);
            int start=w.Frame, checkpointFrame=start;
            double checkpointWall=0;
            var clock=Stopwatch.StartNew();
            while(!w.Ended&&!Stop){
                w.Step();
                if(w.Frame%25==0)Status=w.IsCounter?
                    string.Format("Full match {0}/{1} · round {2} · {3} · {4:0.0}s",state.Completed+1,state.Requested,w.Round.Number,w.Round.Phase,w.Sim):
                    string.Format("Match {0} of {1} · {2:0.0} / {3} s",state.Completed+1,state.Requested,w.Sim,state.Seconds);
                if(!state.Fast){int wait=(int)((w.Frame-start)*20-clock.Elapsed.TotalMilliseconds);if(wait>0)Thread.Sleep(Math.Min(20,wait));}
                if(w.IsCounter&&w.Round.Phase==RoundPhase.Result&&w.Frame-checkpointFrame>=5000&&!Stop){
                    double elapsed=clock.Elapsed.TotalSeconds;
                    state.Sim+=(w.Frame-checkpointFrame)*World.Dt;
                    state.Wall+=elapsed-checkpointWall;
                    state.CurrentEpisodeWall+=elapsed-checkpointWall;
                    state.Partial=true;
                    CommitEpisode(state,w);
                    checkpointFrame=w.Frame;checkpointWall=elapsed;
                }
            }
            double remainingWall=clock.Elapsed.TotalSeconds-checkpointWall;
            state.Sim+=(w.Frame-checkpointFrame)*World.Dt;state.Wall+=remainingWall;
            state.CurrentEpisodeWall+=remainingWall;state.Partial=!w.Ended;
            if(w.Ended){
                state.Completed++;state.Matches.Add(MatchMeasure.Read(w,0,state.CurrentEpisodeWall));state.CurrentEpisodeWall=0;
                Files.JsonFile(FileAt("episode-"+state.Completed+".json"),new{w.MatchId,w.Config,w.Roster,w.Changes,w.Book,w.Result});
            }
            p=CommitEpisode(state,w);
            Files.JsonFile(FileAt("policy.json"),p);
            Completed=state.Completed;
            if(Stop)break;
        }
        Status=state.Completed==state.Requested?"Training complete":"Stopped · ready to resume";
    }
    PolicyFile CommitEpisode(BatchState state,World world){
        string revision="save-"+Guid.NewGuid().ToString("N");
        state.ResumeFile=revision+".fwa";state.PolicyFile=revision+".fwpolicy";
        world.Save(FileAt(state.ResumeFile));var policy=PolicyFile.From(world);
        Files.JsonFile(FileAt(state.PolicyFile),policy);
        Files.JsonFile(FileAt("batch.json"),state);
        return policy;
    }
    public void Compare(){
        var baseline=Files.Read<PolicyFile>(FileAt("pre-training.json"));var policy=Files.Read<PolicyFile>(CommittedPolicy());
        var state=Files.Read<BatchState>(FileAt("batch.json"));
        var result=new Evaluation{BaselineHash=Files.Hash(FileAt("pre-training.json")),PolicyHash=Files.Hash(CommittedPolicy())};
        // Two held-out seeds. Each cohort plays on both physical sides against the same opposite six.
        for(int trial=0;trial<4;trial++){
            int team=trial/2;bool swap=(trial%2)==1;
            for(int version=0;version<2;version++){
                var w=NewEpisode(baseline,9107+team,swap,state.Seconds,false);
                var candidate=version==0?baseline:policy;candidate.Check(w);
                for(int i=0;i<w.Bodies.Length;i++)if(w.Bodies[i].Team==team){
                    candidate.Install(w,i,i,false);
                    // Equal evaluation random streams and reference interventions for both conditions.
                    w.Book.Flies[i].Policy.RandomState=baseline.Policies[i].RandomState;
                }
                Status=string.Format("Evaluating {0} of 8",trial*2+version+1);
                var clock=Stopwatch.StartNew();while(!w.Ended&&!Stop)w.Step();
                if(Stop){Status="Evaluation stopped";return;}
                (version==0?result.Before:result.After).Add(MatchMeasure.Read(w,team,clock.Elapsed.TotalSeconds));
            }
        }
        Files.JsonFile(FileAt("evaluation.json"),result);Result=result;Status="Evaluation complete";
    }
}
}
