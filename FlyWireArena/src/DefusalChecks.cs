using System;
using System.IO;
using System.Linq;
namespace FlyWireArena {
internal static class DefusalChecks {
    static void Check(bool value,string label){if(!value)throw new InvalidOperationException("Bomb Defusal check failed: "+label);}
    static void Tick(World w){w.Frame++;w.ResolveRound();}
    static void Deadline(World w){w.Frame=w.Round.Deadline;w.ResolveRound();}
    static void StartNext(World w){Deadline(w);if(!w.Ended)Tick(w);}
    static void TeamWins(World w,int team){Deadline(w);for(int i=(1-team)*5;i<(1-team)*5+5;i++)w.RoundKO(i);Tick(w);StartNext(w);}
    static void Replay(Graph g,World w){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".fwa");
        try{
            w.Save(path);var other=World.Load(g,path);w.Step();other.Step();
            Check(Files.Json().Serialize(w.Round)==Files.Json().Serialize(other.Round)&&Files.Json().Serialize(w.Bodies)==Files.Json().Serialize(other.Bodies),"full phase replay "+w.Round.Phase);
            string state=Files.Json().Serialize(w.Round.Drops)+w.Round.Carrier+w.Round.Deadline+w.Round.Flies[0].Credits;
            PolicyFile.From(other).Apply(w,false);
            Check(state==Files.Json().Serialize(w.Round.Drops)+w.Round.Carrier+w.Round.Deadline+w.Round.Flies[0].Credits,"policy load preserves world");
        }finally{if(File.Exists(path))File.Delete(path);}
    }
    internal static World Opportunity(Graph g,bool defuse, int seed){
        var config=CounterChecks.Fixture();config.Seed=seed;config.LiveTime=18;config.SignalTime=12;
        var w=new World(g,config);Tick(w);Deadline(w);
        int i=defuse?5:w.Round.Carrier;var b=w.Bodies[i];var site=config.RoundMap.ObjectiveRegions[0];
        b.X=site.X;b.Y=site.Y;b.Z=0;b.NextFlight=w.Frame+200;
        if(defuse){w.Round.Carrier=-1;w.Round.Phase=RoundPhase.Planted;w.Round.Activated=true;w.Round.Token=BombState.Planted;w.Round.Site=0;
            w.Round.X=site.X;w.Round.Y=site.Y;w.Round.Z=0;w.Round.Deadline=w.Frame+(int)(config.SignalTime/World.Dt);}
        return w;
    }
    public static void Coverage(Graph graph){
        var runs=new System.Collections.Generic.List<object>();int defuses=0;
        foreach(int seed in new[]{916,461,920,784,1721,4501}){
            var config=CounterChecks.Fixture();config.Seed=seed;config.LiveTime=18;config.SignalTime=16;
            config.PlantTime=.8;config.DefuseTime=1.2;
            var watch=System.Diagnostics.Stopwatch.StartNew();var w=new World(graph,config);
            while(!w.Ended)w.Step();
            runs.Add(new{seed,w.Round.Purchases,w.Round.Activations,w.Round.Defuses,w.Round.Score,w.Result,sim=w.Sim,wall=watch.Elapsed.TotalSeconds});
            defuses+=w.Round.Defuses;
            Files.JsonFile(Files.PathOf("validation/counter-autonomous-coverage.json"),new{scene="Chamber",fixtureRegions=true,
                ordinarySpawns=true,directedActions=false,live=18,countdown=16,plant=.8,defuse=1.2,overtime=false,roundLimit=2,runs});
            if(defuses>0)break;
        }
    }
    public static void Run(Graph graph){
        var c=CounterChecks.Fixture();c.Overtime=true;var w=new World(graph,c);Tick(w);
        TeamWins(w,0);TeamWins(w,1);
        Check(!w.Ended&&w.Round.OvertimeBlock==1&&w.Round.Number==3&&w.Round.Flies.All(fly=>fly.Credits==10000),"overtime start");
        int side=w.Round.Attack;
        TeamWins(w,0);TeamWins(w,0);TeamWins(w,0);
        Check(w.Round.Attack!=side&&w.Round.Flies.All(fly=>fly.Credits==10000),"overtime half");
        TeamWins(w,1);TeamWins(w,1);TeamWins(w,1);
        Check(!w.Ended&&w.Round.OvertimeBlock==2,"repeated overtime block");
        for(int i=0;i<4;i++)TeamWins(w,1);
        Check(w.Ended&&w.Round.Score[1]-w.Round.Score[0]==4,"overtime win");
        c=CounterChecks.Fixture();c.HalfRounds=5;c.WinRounds=6;w=new World(graph,c);Tick(w);
        var f=w.Round.Flies[0];f.Credits=10000;
        Check(w.Buy(0,ShopItem.Pulse)&&w.Buy(0,ShopItem.Upgrade)&&w.Buy(0,ShopItem.Shield)&&!w.Buy(0,ShopItem.Shield),"independent equipment slots");
        f.Armor=36;Check(w.Buy(0,ShopItem.Shield)&&f.Armor==100,"armor restoration");
        Check(f.HasRifle&&f.Sidearm==1&&f.Credits==5500,"prices and upgrade replacement");
        w.Bodies[0].RifleLoaded=2;w.Bodies[0].RifleStock=3;f.LastEnemy=5;int credit=w.Round.Flies[5].Credits;
        w.RoundKO(0);w.RoundKO(0);
        Check(w.Round.Drops.Count(d=>d.Item==ShopItem.Pulse)==1&&w.Round.Drops.Any(d=>d.Item==ShopItem.Upgrade&&d.Loaded==2&&d.Reserve==3)&&!w.Round.Drops.Any(d=>d.Item==ShopItem.Shield),"death inventory");
        Check(w.Round.Flies[5].Credits==credit+w.Config.KnockoutCredits,"one knockout payout");
        TeamWins(w,1);Check(w.Round.LossLevel[0]==1,"loss ladder");
        int lost=w.Round.Flies[0].Credits;TeamWins(w,1);Check(w.Round.Flies[0].Credits==lost+c.LossCredits+c.LossStep,"second loss payment");
        TeamWins(w,0);Check(w.Round.LossLevel[0]==1,"win reduces loss level");
        w=new World(graph,CounterChecks.Fixture());Tick(w);Replay(graph,w);Deadline(w);Replay(graph,w);
        w=Opportunity(graph,true,924);Replay(graph,w);
        foreach(bool defuse in new[]{false,true}){
            w=Opportunity(graph,defuse,920);int limit=w.Frame+250;
            while(w.Frame<limit&&(defuse?w.Round.Defuses:w.Round.Activations)==0)w.Step();
            Check((defuse?w.Round.Defuses:w.Round.Activations)>0,"neural choice in controlled "+(defuse?"defuse":"plant")+" opportunity");
        }
        Files.JsonFile(Files.PathOf("validation/defusal-rules.json"),new{passed=true,overtimeBlocks=2,savePhases=new[]{"buy","live","planted"},
            controlledPositions=true,neuralPlant=true,neuralDefuse=true,seed=920});
    }
}
}
