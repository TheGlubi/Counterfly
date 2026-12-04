using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
namespace FlyWireArena {
internal static class CounterChecks {
    static void Need(bool ok,string reason){if(!ok)throw new Exception("Counterfly check: "+reason);}
    static RoundRegion Area(double x,double y,double radius){return new RoundRegion{X=x,Y=y,Radius=radius};}
    internal static Settings Fixture(){
        var m=new CounterMap{Schema="counterfly-map-1",Name="Rules fixture — Chamber",Geometry="Chamber",FlightCeiling=8,
            AttackerSpawns=Enumerable.Range(0,5).Select(i=>Area(-7,(i-2)*1.85,0)).ToArray(),
            DefenderSpawns=Enumerable.Range(0,5).Select(i=>Area(7,(i-2)*1.85,0)).ToArray(),
            BuyRegions=new[]{Area(-7,0,4.9),Area(7,0,4.9)},ObjectiveRegions=new[]{Area(-1,-3,2.3),Area(1,3,2.3)}};
        return new Settings{Doomscrolling=false,Flies=10,Mode=ArenaMode.Counterfly,Map=ArenaMap.Chamber,RoundMap=m,Overtime=false,HalfRounds=1,WinRounds=2,BuyTime=.8,LiveTime=6,SignalTime=2.6,ResultTime=.12,PlantTime=.42,DefuseTime=.6};
    }
    static void TickRules(World w){w.Frame++;w.ResolveRound();}
    static void Live(World w){w.Frame=w.Round.Deadline;w.ResolveRound();Need(w.Round.Phase==RoundPhase.Live,"live phase");}
    static World RoundWorld(Graph g){var w=new World(g,Fixture());TickRules(w);return w;}
    static void At(World w,int i,int site){
        var b=w.Bodies[i];var p=w.Config.RoundMap.ObjectiveRegions[site];b.X=p.X;b.Y=p.Y;b.Z=0;b.Flight=FlightState.Grounded;
    }
    static void Work(World w,int i,int site){var f=w.Round.Flies[i];f.Site=site;f.Working=true;TickRules(w);}
    static void Plant(World w,int site){
        int i=w.Round.Carrier;At(w,i,site);int n=w.WorkTicks(i);for(int k=0;k<n;k++)Work(w,i,site);
        Need(w.Round.Activations==1&&w.Round.Phase==RoundPhase.Planted&&w.Round.Site==site,"completed activation");
    }
    static void KOs(World w,int team){for(int i=team*5;i<team*5+5;i++)w.RoundKO(i);}
    static void Next(World w){w.Frame=w.Round.Deadline;w.ResolveRound();if(!w.Ended)TickRules(w);}
    public static void Run(Graph graph){
        var w=RoundWorld(graph);var r=w.Round;var f=r.Flies[0];
        Need(w.Bodies.All(b=>!b.Out&&b.RpgId==0)&&r.Flies.All(x=>x.Credits==800&&x.Gear==0)&&w.Sites.Length==0,"ten starters and isolated inventory");
        Need(!w.Buy(0,ShopItem.Pulse)&&!w.Buy(0,ShopItem.Boost)&&f.Credits==800,"unaffordable and role mask");
        w.Bodies[0].X=0;Need(!w.Buy(0,ShopItem.Upgrade),"outside shop");w.Bodies[0].X=-7;
        Need(w.Buy(0,ShopItem.Upgrade)&&!w.Buy(0,ShopItem.Upgrade)&&f.Credits==300&&f.Reward==0,"shop once and independent rewards");
        int deadline=r.Deadline;var pos=w.Bodies[1].X;w.Step();Need(w.Bodies[1].X==pos&&w.Bodies[1].Flight==FlightState.Grounded,"buy freeze");Live(w);
        Need(!w.Buy(1,ShopItem.Upgrade),"out of phase");int carrier=r.Carrier;w.RoundKO(carrier);int drops=r.Drops.Count;w.RoundKO(carrier);
        Need(r.Token==BombState.Dropped&&r.Carrier==-1&&drops==r.Drops.Count&&r.Flies[carrier].Gear==-1,"drop once");
        foreach(int i in new[]{1,2,5}){w.Bodies[i].X=r.X;w.Bodies[i].Y=r.Y;w.Bodies[i].Z=r.Z;}
        Need(!w.CollectBomb(5)&&w.CollectBomb(1)&&!w.CollectBomb(2),"single eligible claim");
        At(w,1,0);Work(w,1,0);Need(r.Flies[1].Steps==1,"progress");w.Bodies[1].Flight=FlightState.Airborne;Work(w,1,0);
        Need(r.Flies[1].Steps==0,"airborne interruption");At(w,1,0);Work(w,1,0);w.Bodies[1].X=9;Work(w,1,0);Need(r.Flies[1].Steps==0,"leaving cancels");
        At(w,1,0);Work(w,1,0);w.CancelWork(1);Need(r.Flies[1].Steps==0,"voluntary cancellation");Plant(w,0);
        KOs(w,0);TickRules(w);Need(r.Phase==RoundPhase.Planted&&w.Bodies.Count(x=>x.Out)==5,"eliminated attackers stay out after plant");
        At(w,5,0);int ticks=w.WorkTicks(5);for(int k=0;k<ticks;k++)Work(w,5,0);
        Need(r.Winner==1&&r.Defuses==1&&r.Flies[1].Credits>=w.Config.LossCredits+w.Config.ActivationCredits,"defuse and individual plant award");int cash=r.Flies[5].Credits,events=r.Events.Count;
        w.ResolveRound();Need(r.Score[1]==1&&r.Flies[5].Credits==cash&&r.Events.Count==events,"single payout");
        var ids=w.Roster.Select(x=>x.Id).ToArray();r.Flies[0].Weights[1]=.37;Next(w);
        Need(r.Number==2&&r.Attack==1&&w.Bodies.All(b=>!b.Out)&&r.Drops.Count==0&&r.Flies.All(x=>x.Gear==0&&x.Credits==800)&&r.Flies[0].Weights[1]==.37&&ids.SequenceEqual(w.Roster.Select(x=>x.Id)),"halftime reset and identity");
        Live(w);KOs(w,1);TickRules(w);Next(w);Need(w.Ended&&r.Score.SequenceEqual(new[]{1,1})&&r.Events.Count(e=>e.Kind=="match")==10,"draw");
        var xw=RoundWorld(graph);Live(xw);Plant(xw,1);At(xw,5,1);xw.Round.Flies[5].Steps=xw.WorkTicks(5)-1;xw.Frame=xw.Round.Deadline-1;Work(xw,5,1);
        Need(xw.Round.Winner==0&&xw.Round.Defuses==0,"expiry before same-tick defuse");
        xw=RoundWorld(graph);Live(xw);Plant(xw,1);KOs(xw,1);TickRules(xw);Need(xw.Round.Winner==0,"no defenders after plant");
        xw=RoundWorld(graph);xw.Config.HalfRounds=2;xw.Config.WinRounds=2;Live(xw);xw.Round.Flies[1].Credits=15999;xw.Round.Flies[1].HasRifle=true;xw.Round.Flies[1].Gear=2;
        KOs(xw,1);TickRules(xw);Need(xw.Round.Winner==0&&xw.Round.Flies[1].Credits==16000,"defender elimination and cap");Next(xw);
        Need(xw.Round.Flies[1].Gear==2&&xw.Bodies[1].Loaded==xw.Config.RifleMagazine,"survivor carryover");Live(xw);KOs(xw,1);TickRules(xw);Next(xw);
        Need(xw.Ended&&xw.Round.Score[0]==2,"early match win");
        var save=RoundWorld(graph);Live(save);int id=save.Round.Carrier;At(save,id,1);
        save.Frame=save.Round.Deadline-1;save.Round.Flies[id].Working=true;save.Round.Flies[id].Site=1;save.Round.Flies[id].Steps=save.WorkTicks(id)-1;
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".fwa");
        try{save.Save(file);var loaded=World.Load(graph,file);TickRules(loaded);TickRules(save);
            Need(loaded.Round.Winner==1&&Files.Json().Serialize(loaded.Round)==Files.Json().Serialize(save.Round),"checkpoint at timeout");}finally{if(File.Exists(file))File.Delete(file);}
        foreach(var flight in new[]{FlightState.TakingOff,FlightState.Airborne,FlightState.Landing}){
            save.Bodies[0].Flight=flight;save.Round.Flies[0].Moving=false;Need(save.Accuracy(0)==save.Config.MovingAccuracy,"air including hover");
        }
        save.Bodies[0].Flight=FlightState.Grounded;save.Round.Flies[0].Moving=true;Need(save.Accuracy(0)==save.Config.MovingAccuracy,"ground motion");
        save.Round.Flies[0].Moving=false;Need(save.Accuracy(0)==save.Config.StillAccuracy,"landed");
        using(var session=new Session(graph,Fixture())){session.PauseAtBoundary();int before=session.World.Frame;System.Threading.Thread.Sleep(60);Need(session.World.Frame==before,"pause");
            session.World.Round.Flies[0].Weights[0]=.41;session.Reset(CityChecks.Defaults(),true);Need(session.World.IsControl&&session.World.Bodies.Length==12&&session.World.Sites.Length==5,"control mode switching");
            session.Reset(Fixture(),true);Need(session.World.Round.Flies[0].Weights[0]==.41,"separate round policy restored");}
        Files.JsonFile(Files.PathOf("validation/counter-rules.json"),new{fixture="existing Chamber geometry; test regions only",passed=true});
    }
    public static void Compare(Graph graph){
        var c=Fixture();var train=new World(graph,c);var baseline=PolicyFile.From(train);var clock=Stopwatch.StartNew();
        while(!train.Ended)train.Step();var candidate=PolicyFile.From(train);
        var results=new List<object>();double seconds=train.Sim;
        foreach(int seed in new[]{461,916})foreach(bool swap in new[]{false,true})foreach(bool trained in new[]{false,true}){
            var e=Fixture();e.Seed=seed;e.SwapBases=swap;e.Learning=false;var w=new World(graph,e);baseline.Apply(w,true);
            if(trained)for(int i=0;i<5;i++)candidate.Install(w,i,i,false);
            while(!w.Ended)w.Step();seconds+=w.Sim;
            results.Add(new{seed,swap,trained,score=w.Round.Score,buys=w.Round.Purchases,plants=w.Round.Activations,defuses=w.Round.Defuses,result=w.Result});
        }
        Files.JsonFile(Files.PathOf("validation/counter-evaluation.json"),new{fixture=true,training_seed=c.Seed,training_rounds=train.Round.Number,
            changed=train.Round.Flies.Count(f=>f.Weights.Any(v=>Math.Abs(v)>1e-9)),simulated_seconds=seconds,wall_seconds=clock.Elapsed.TotalSeconds,runs=results});
    }
}
}
