using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace FlyWireArena {
public sealed class CurriculumState {
    public int Version=1, Next, Samples, Updates, MovementPasses, ShopPasses, PlantPasses, DefusePasses;
    public double Sim, WorkSeconds;
    public string Stage="Movement and shop", Policy="post-fix-baseline.fwpolicy";
    public bool Trained, Evaluated, ReadyForFull;
    public int RequiredMovement=2, RequiredShops=2, RequiredPlants=8, RequiredDefuses=8;
    public List<CurriculumEpisode> Episodes=new List<CurriculumEpisode>();
}
public sealed class CurriculumEpisode {
    public int Seed, Samples, Learned, Shop, Plants, Defuses, BlockedEvents, Rejected, Decisions, TeamPlants, TeamDefuses, AttackerWins, DefenderWins;
    public double Sim, Wall, BlockedFlySeconds, Score;
    public bool Movement, Teacher, Candidate, Swap;
    public string Group, Result;
}
public sealed class CurriculumComparison {
    public int Pairs, Better, Worse, Unchanged;
    public bool ReadyForFull;
}
internal sealed class CounterCurriculum {
    readonly TrainingRun job;
    /// <summary>Only show the flies how to play: run the 24 episodes and keep what they learned, without the
    /// movement/shop and objective gates or the frozen short-match comparison.</summary>
    readonly bool showOnly;
    public CounterCurriculum(TrainingRun job,bool showOnly=false){this.job=job;this.showOnly=showOnly;}
    public string StatePath{get{return job.FileAt("curriculum.json");}}
    internal bool Bootstrap(PolicyFile reference){
        var state=File.Exists(StatePath)?Files.Read<CurriculumState>(StatePath):new CurriculumState();
        if(state.Version!=1)throw new InvalidDataException("Unknown curriculum version.");
        if(state.Evaluated){job.Status=state.Stage;return state.ReadyForFull;}
        if(!showOnly&&state.Next>=4&&(state.MovementPasses<state.RequiredMovement||state.ShopPasses<state.RequiredShops)){
            job.Status="Movement or shop gate missed";return false;
        }
        if(!File.Exists(StatePath)){
            Files.JsonFile(job.FileAt(state.Policy),reference);
            Files.JsonFile(StatePath,state);
        }
        var candidate=Files.Read<PolicyFile>(job.FileAt(state.Policy));
        // Train on disjoint seeds. All worlds still integrate the full ten connectomes.
        while(state.Next<24&&!job.Stop){
            int index=state.Next,seed=3019+37*index;
            bool demonstration=index>=4,defusing=index>=14;
            state.Stage=demonstration?(defusing?"Defuse practice":"Plant practice"):"Movement and shop";
            job.Status=string.Format("{0} · {1}/24 episodes · {2} samples",state.Stage,index,state.Samples);
            var w=demonstration?ObjectiveEpisode(candidate,seed,index%10,defusing):ShortWorld(candidate,seed,index%2!=0,true);
            var samples=new List<Tuple<int,int,double[],bool>>();
            if(demonstration||index<2)w.AcceptedExample=(i,head,features,yes)=>samples.Add(Tuple.Create(i,head,features,yes));
            var clock=Stopwatch.StartNew();int start=w.Frame;
            while(!job.Stop&&!w.Ended&&w.Frame-start<1800){
                if(demonstration&&(w.Round.Phase==RoundPhase.Result||w.Round.Activations+w.Round.Defuses>0))break;
                w.Step();
            }
            if(job.Stop){job.Status="Stopped · resume at the last completed curriculum episode";return false;}
            candidate=PolicyFile.From(w);candidate.Config=reference.Config.Copy();
            job.Status=state.Stage+" · updating intent readouts";
            var update=Stopwatch.StartNew();int learned=0;
            foreach(var example in samples){
                int i=example.Item1,offset=example.Item2*7;var weights=candidate.RoundIntents[i];var features=example.Item3;
                double logit=example.Item2==0?.4:1.25;
                for(int k=0;k<7;k++)logit+=features[k]*weights[offset+k];
                double step=.36/(1+Math.Exp(logit));
                for(int k=0;k<7;k++)weights[offset+k]=World.Clamp(weights[offset+k]+step*features[k],-3,3);
                candidate.RoundIntentUpdates[i]++;learned++;
            }
            state.WorkSeconds+=update.Elapsed.TotalSeconds;
            // Store a policy and commit the curriculum pointer only after the episode is complete.
            var episode=Measure(w,seed,(w.Frame-start)*World.Dt,clock.Elapsed.TotalSeconds,state.Stage,false,0);
            episode.Teacher=w.AcceptedExample!=null;episode.Samples=samples.Count;episode.Learned=learned;
            state.Episodes.Add(episode);
            state.Next++;state.Samples+=samples.Count;state.Updates+=learned;state.Sim+=episode.Sim;
            if(!demonstration){if(episode.Movement)state.MovementPasses++;if(episode.Shop>=5&&episode.Rejected==0)state.ShopPasses++;}
            if(demonstration){if(defusing)state.DefusePasses+=episode.Defuses;else state.PlantPasses+=episode.Plants;}
            state.Policy="curriculum-"+state.Next+".fwpolicy";Files.JsonFile(job.FileAt(state.Policy),candidate);
            if(samples.Count>0)Files.JsonFile(job.FileAt("demonstrations-"+state.Next+".json"),new{
                seed,stage=state.Stage,assisted=true,samples=samples.Select(e=>new{
                    fly=w.Roster[e.Item1].Id,head=e.Item2,features=e.Item3,learnerAccepted=e.Item4,teacherAccepted=true
                }).ToArray()
            });
            Files.JsonFile(StatePath,state);
            if(!showOnly&&state.Next==4&&(state.MovementPasses<state.RequiredMovement||state.ShopPasses<state.RequiredShops)){
                state.Stage="Movement or shop gate missed";Files.JsonFile(StatePath,state);job.Status=state.Stage;return false;
            }
        }
        if(job.Stop)return false;
        state.Trained=state.Next==24&&state.MovementPasses>=state.RequiredMovement&&state.ShopPasses>=state.RequiredShops&&
            state.PlantPasses>=state.RequiredPlants&&state.DefusePasses>=state.RequiredDefuses;
        Files.JsonFile(job.FileAt("candidate.fwpolicy"),candidate);
        if(showOnly){
            state.Evaluated=state.ReadyForFull=true;state.Stage="Demonstrations done";
            Files.JsonFile(StatePath,state);job.Status=state.Stage;return true;
        }
        if(!state.Trained)job.Status="Objective gate missed · comparing provisional policy";
        if(!CompareShort(reference,candidate,state))return false;
        state.Evaluated=true;
        state.Stage=state.ReadyForFull?"Ready for full-match evaluation":state.Trained?"Provisional · short-match gate missed":"Provisional · objective gate missed";
        Files.JsonFile(StatePath,state);
        job.Status=state.Stage;return state.ReadyForFull;
    }
    World ShortWorld(PolicyFile policy,int seed,bool swap,bool learning){
        var config=ExerciseSettings(policy);
        config.Seed=seed;config.SwapBases=swap;config.Learning=learning;config.BuyTime=1.2;
        config.LiveTime=12;config.SignalTime=7;
        var w=new World(job.Graph,config);policy.Apply(w,true);return w;
    }
    static Settings ExerciseSettings(PolicyFile policy){
        var fixture=CounterChecks.Fixture();
        var config=policy.Config.Copy();
        config.Map=fixture.Map;config.RoundMap=fixture.RoundMap;
        config.Overtime=false;config.WinRounds=fixture.WinRounds;config.HalfRounds=fixture.HalfRounds;
        config.ResultTime=fixture.ResultTime;config.BuyTime=fixture.BuyTime;
        return config;
    }
    World ObjectiveEpisode(PolicyFile policy,int seed,int fly,bool defuse){
        var config=ExerciseSettings(policy);
        config.Seed=seed;config.SwapBases=defuse?fly<5:fly>=5;config.Learning=true;
        config.LiveTime=20;config.SignalTime=18;
        var w=new World(job.Graph,config);policy.Apply(w,true);w.Step();
        if(defuse&&seed%3==0&&!w.Buy(fly,ShopItem.Boost))throw new InvalidOperationException("Controlled kit purchase failed.");
        w.Frame=w.Round.Deadline;w.ResolveRound();
        int site=seed%2;var goal=config.RoundMap.ObjectiveRegions[site];var b=w.Bodies[fly];
        b.X=goal.X+(seed%3-1)*.24;b.Y=goal.Y;b.Z=0;b.NextFlight=w.Frame+750;
        if(defuse){
            w.Round.Carrier=-1;w.Round.Phase=RoundPhase.Planted;w.Round.Token=BombState.Planted;
            w.Round.Activated=true;w.Round.Site=site;w.Round.X=goal.X;w.Round.Y=goal.Y;w.Round.Z=0;
            w.Round.Deadline=w.Frame+(int)(config.SignalTime/World.Dt);
        }else w.Round.Carrier=fly;
        return w;
    }
    internal void ReplayDefuse(int index){
        var policy=Files.Read<PolicyFile>(job.FileAt("curriculum-"+index+".fwpolicy"));
        int seed=3019+37*index,fly=index%10;
        var world=ObjectiveEpisode(policy,seed,fly,true);
        world.AcceptedExample=(i,head,features,accepted)=>{};
        var events=new List<object>();string previous="";
        while(world.Round.Phase==RoundPhase.Planted){
            world.Step();
            var body=world.Bodies[fly];var learner=world.Round.Flies[fly];
            string state=learner.Working?"Defusing":body.Out?"Spectating":body.Action;
            if(state!=previous||world.Frame%25==0){
                events.Add(new{world.Sim,state,body.Damage,learner.Armor,learner.Steps,body.Out,
                    body.Target,flight=body.Flight.ToString(),world.Round.Reason,world.Round.Defuses});
                previous=state;
            }
        }
        Files.JsonFile(job.FileAt("defuse-replay-"+seed+".json"),new{seed,fly=fly+1,assisted=true,events});
    }
    bool CompareShort(PolicyFile reference,PolicyFile candidate,CurriculumState state){
        string path=job.FileAt("paired-evaluation.json");
        var paired=File.Exists(path)?Files.Read<List<CurriculumEpisode>>(path):new List<CurriculumEpisode>();
        for(int pair=0;pair<4;pair++)for(int revision=0;revision<2;revision++){
            if(pair*2+revision<paired.Count)continue;
            if(job.Stop)return false;
            int seed=8101+pair/2*17,team=pair/2;bool swap=pair%2!=0;
            var w=ShortWorld(reference,seed,swap,false);
            if(revision==1)for(int i=team*5;i<team*5+5;i++)candidate.Install(w,i,i,false);
            job.Status=string.Format("Frozen reference · trial {0}/8",pair*2+revision+1);
            var timer=Stopwatch.StartNew();while(!w.Ended&&!job.Stop)w.Step();
            if(job.Stop)return false;
            var item=Measure(w,seed,w.Sim,timer.Elapsed.TotalSeconds,"Held-out Chamber",revision==1,team);
            item.Swap=swap;paired.Add(item);
            Files.JsonFile(path,paired);
        }
        double[] changes=Enumerable.Range(0,4).Select(i=>paired[2*i+1].Score-paired[2*i].Score).ToArray();
        int better=changes.Count(v=>v>0),worse=changes.Count(v=>v<0);
        state.ReadyForFull=state.Trained&&better>=3&&worse==0&&paired.Where(x=>x.Candidate).All(x=>x.Movement&&x.BlockedEvents==0);
        double firstCluster=(changes[0]+changes[1])/2,secondCluster=(changes[2]+changes[3])/2;
        Files.JsonFile(job.FileAt("comparison-summary.json"),new{Pairs=4,seedClusters=2,Better=better,Worse=worse,Unchanged=4-better-worse,
            scoreChanges=changes,meanPairedScoreChange=changes.Average(),clusterMeans=new[]{firstCluster,secondCluster},
            ReadyForFull=state.ReadyForFull,promoted=false,requiredBetter=3,maximumWorse=0});
        return true;
    }
    static CurriculumEpisode Measure(World w,int seed,double sim,double wall,string group,bool trained,int team){
        var events=w.Round.Events;
        var wins=events.Where(e=>e.Kind=="round"&&e.Team==team&&e.Reward==w.Config.RoundWinReward).ToArray();
        int attacks=w.Config.SwapBases?1:0;
        int attackerWins=wins.Count(e=>(e.Round<=w.Config.HalfRounds?attacks:1-attacks)==team);
        return new CurriculumEpisode{Seed=seed,Sim=sim,Wall=wall,Group=group,Candidate=trained,Result=w.Result,
            AttackerWins=attackerWins/5,DefenderWins=(wins.Length-attackerWins)/5,
            TeamPlants=events.Count(e=>e.Kind=="activate"&&e.Team==team),TeamDefuses=events.Count(e=>e.Kind=="defuse"&&e.Team==team),
            Score=w.Round.Score[team]-w.Round.Score[1-team],Shop=w.Round.Purchases,Plants=w.Round.Activations,Defuses=w.Round.Defuses,
            Movement=w.Bodies.Count(b=>b.Distance>1.5)>=7,BlockedEvents=w.Round.Flies.Sum(f=>f.Route.Unresolved),
            BlockedFlySeconds=w.Round.Flies.Sum(f=>f.Route.BlockedTicks)*World.Dt,Rejected=w.Round.Flies.Sum(f=>f.Rejected),
            Decisions=w.Round.Flies.Sum(f=>f.Decisions)};
    }
}
}
