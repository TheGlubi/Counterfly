using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace FlyWireArena {
internal static class EquipmentChecks {
    static void Check(bool ok,string msg){if(!ok)throw new Exception("Flight and equipment: "+msg);}
    internal static void Take(World w,int fly,int site){
        var b=w.Bodies[fly];var p=w.Sites[site];double x=b.X,y=b.Y,z=b.Z;
        b.X=p.X;b.Y=p.Y;b.Z=p.Z;
        Check(w.Claim(fly,site,p.Instance),"fixture collected "+p.Kind+" at site "+site);
        b.X=x;b.Y=y;b.Z=z;
    }
    static void CheckBalance(Graph graph){
        var w=new World(graph,new Settings{Mode=ArenaMode.Combat,Flies=2});
        var a=w.Bodies[0];var b=w.Bodies[1];a.X=-3;b.X=3;a.Y=b.Y=a.Z=b.Z=0;
        foreach(var fly in w.Bodies){fly.NextDecision=fly.NextFlight=int.MaxValue;fly.Action="Rest";}
        Take(w,0,0);b.NextIntent=int.MaxValue;
        for(int shot=1;shot<=3;shot++){
            w.Frame=a.RifleReady;a.NextIntent=w.Frame;w.Brains[0].Signal[2]=.5;
            w.Step();
            Check(a.RifleShots==shot&&b.Received==shot&&b.Out==(shot==3),"full-condition fly takes three rifle tags");
        }
        var arena=new World(graph,new Settings{Mode=ArenaMode.Combat,Flies=2});
        a=arena.Bodies[0];b=arena.Bodies[1];a.X=-3;b.X=3;a.Y=b.Y=0;a.Z=b.Z=3;
        Take(arena,0,arena.Sites.Length-1);
        var damage=new double[2];var hits=new int[2];var gain=new double[2];
        Check(arena.FireTool(0,1,damage,hits,gain),"bubble launched");
        b.Y=2;arena.RememberCenters();
        for(int k=0;k<85;k++){arena.Frame++;arena.AdvanceShots(damage,hits,gain);}
        Check(a.RpgScoringShots==1&&hits[1]==1&&damage[1]>0&&arena.Shots.Count==0,"moving aside can still receive a single bubble tag");
    }
    public static void Run(Graph graph){
        CheckBalance(graph);
        var c=CityChecks.Defaults();c.Map=ArenaMap.Trenches;c.Seed=784;
        var w=new World(graph,c);var shooter=w.Bodies[0];var victim=w.Bodies[6];
        double[] damage=new double[12],gain=new double[12];int[] hits=new int[12];
        double floor=Landscape.Height(0,0);
        shooter.X=-2;shooter.Y=0;victim.X=2;victim.Y=0;shooter.Z=victim.Z=floor;
        Check(w.Bodies.All(b=>b.Spent)&&w.Sites.All(p=>p.State==PickupState.Available),"empty roster and full initial map");
        Take(w,0,0);Take(w,0,4);
        Check(!w.RequestReload(shooter),"full reload rejected");
        Check(w.FireTool(0,6,damage,hits,gain)&&!w.FireTool(0,6,damage,hits,gain)&&hits[6]==1&&damage[6]==c.RifleDamage&&shooter.RifleLoaded==7,"one accepted direct tag");
        int ready=shooter.RifleReady;w.Frame=7;w.FinishAction(shooter);Check(w.RequestReload(shooter),"partial reload");
        Check(w.RequestSwitch(shooter,ToolKind.RPG),"cancel by switching");w.Frame=shooter.FinishAt;w.FinishAction(shooter);
        Check(shooter.RifleStock==24&&shooter.RifleLoaded==7&&shooter.RifleReady==ready,"cancel preserves magazine and cooldown");
        shooter.Z=victim.Z=4;shooter.Flight=victim.Flight=FlightState.Airborne;
        Check(w.FireTool(0,6,damage,hits,gain)&&shooter.RpgLoaded==0&&shooter.AirShots==1,"airborne projectile");
        string save=Path.Combine(Path.GetTempPath(),"fly-"+Guid.NewGuid().ToString("N")+".fwa");
        try{
            w.Save(save);var copy=World.Load(graph,save);
            Check(Files.Json().Serialize(copy.Bodies)==Files.Json().Serialize(w.Bodies)&&Files.Json().Serialize(copy.Shots)==Files.Json().Serialize(w.Shots)&&w.MatchId==copy.MatchId,"airborne shot and timers persisted");
            for(int k=0;k<6;k++){copy.Step();w.Step();}
            Check(Files.Json().Serialize(copy.Bodies)==Files.Json().Serialize(w.Bodies)&&Files.Json().Serialize(copy.Shots)==Files.Json().Serialize(w.Shots),"resume reproduces flight and shots");
        }finally{if(File.Exists(save))File.Delete(save);}
        // Hold bodies still around a previously emitted bubble. The owner can be out when it arrives.
        w.Shots.Clear();w.Frame=shooter.RpgReady;w.FinishAction(shooter);Check(w.RequestReload(shooter),"reload owned launcher");w.Frame=shooter.FinishAt;w.FinishAction(shooter);
        shooter.X=-2;shooter.Y=victim.Y=0;victim.X=2;shooter.Z=victim.Z=4;
        w.RememberCenters();
        Array.Clear(hits,0,12);Array.Clear(damage,0,12);Array.Clear(gain,0,12);
        Check(w.FireTool(0,6,damage,hits,gain),"second bubble");w.KnockOut(0);
        for(int j=0;j<70;j++){w.Frame++;w.AdvanceShots(damage,hits,gain);}
        Check(hits[6]==1&&damage[6]>0&&damage[6]<100&&gain[0]==0&&w.Shots.Count==0,"one effect after owner knockout");
        var identity=w.Roster[0].Id;w.Brains[0].Gain[0]=.24;w.Frame=shooter.ReturnFrame;w.AdvanceRespawns();
        Check(!shooter.Out&&shooter.Spent&&shooter.RifleId==0&&shooter.RpgId==0&&w.Roster[0].Id==identity&&w.Brains[0].Gain[0]==.24,"empty new life with retained identity and learning");Take(w,0,1);
        shooter.Weapon=ToolKind.Rifle;shooter.RifleLoaded=5;shooter.RifleStock=1;Check(w.RequestReload(shooter),"one reserve round");
        int boundary=shooter.FinishAt;w.Frame=boundary-1;w.FinishAction(shooter);Check(shooter.RifleLoaded==5,"no transfer before boundary");
        w.Frame++;w.FinishAction(shooter);w.FinishAction(shooter);Check(shooter.RifleLoaded==6&&shooter.RifleStock==0&&!w.RequestReload(shooter),"atomic limited reload and no reserve");
        w.RemoveTool(0,ToolKind.Rifle);w.FinishAction(shooter);
        Check(shooter.Spent&&!shooter.Out&&!w.FireTool(0,6,damage,hits,gain)&&shooter.Handling==ToolState.Empty,"empty remains active");
        Take(w,0,2);shooter.X=-18;victim.X=-18;shooter.Y=4.3;victim.Y=8;shooter.Z=victim.Z=-1;
        Check(!w.FireTool(0,6,damage,hits,gain)&&shooter.RifleLoaded==8,"wall rejects blocked direct shot");
        var exhausted=new World(graph,c);var e=exhausted.Bodies[0];var target=exhausted.Bodies[6];
        Take(exhausted,0,0);Take(exhausted,0,4);e.X=-1;target.X=1;e.Y=target.Y=0;e.Z=target.Z=floor;e.RifleLoaded=e.RpgLoaded=1;e.RifleStock=e.RpgStock=0;
        Check(exhausted.FireTool(0,6,damage,hits,gain),"last rifle round");
        exhausted.Frame=7;exhausted.FinishAction(e);Check(exhausted.RequestSwitch(e,ToolKind.RPG),"switch after empty magazine");
        exhausted.Frame=e.FinishAt;exhausted.FinishAction(e);Check(exhausted.FireTool(0,6,damage,hits,gain)&&e.Spent,"last RPG round");
        exhausted.Frame+=8;exhausted.FinishAction(e);e.Action="Engage";e.NextDecision=e.NextFlight=int.MaxValue;
        exhausted.Brains[0].Signal[4]=.5;exhausted.Step();
        Check(e.EmptyContacts==1&&e.Handling==ToolState.Empty&&!e.Out,"exhaustion gives functional contact fallback");
        var point=new Body{X=0,Y=0,Z=floor};Check(w.InCapture(point),"floor counts");point.Z+=City.PointTop+.01;
        Check(!w.InCapture(point),"above region excluded");point.Z=floor;point.Out=true;Check(!w.InCapture(point),"out excluded");
        double ridge=Landscape.Height(16,8),cut=Landscape.Height(16,0);Check(ridge>cut+1,"cut below local earth");
        Check(Landscape.Ray(new V3(16,0,cut+.4),new V3(16,8,cut+.4),0)<1,"height mesh obstructs paths");
        w.Refill(shooter);shooter.X=16;shooter.Y=12;shooter.Z=w.Support(16,12,City.BodyRadius)+2;
        shooter.Flight=FlightState.Landing;shooter.NextFlight=int.MaxValue;
        for(int k=0;k<180&&shooter.Flight!=FlightState.Grounded;k++)w.FlyStep(0);
        Check(shooter.Flight==FlightState.Grounded&&Math.Abs(shooter.Z-w.Support(16,12,City.BodyRadius))<1e-8,"terrain landing");
        // Cross an entire shot segment sideways during one interval.
        var cross=new V3(0,-2,1);Check(World.SweptTouch(new V3(-2,0,1),new V3(2,0,1),cross,new V3(0,2,1))<1,"moving body swept contact");
        var city=new World(graph,CityChecks.Defaults());var lot=City.Lots[0];var blocked=city.Bodies[6];var exposed=city.Bodies[7];
        blocked.X=lot.Right-.9;blocked.Y=lot.Top+.9;blocked.Z=0;
        exposed.X=lot.Right+1.4;exposed.Y=lot.Top-.9;exposed.Z=0;city.RememberCenters();
        city.Shots.Add(new ArenaShot{Kind=ToolKind.RPG,Owner=0,Match=city.MatchId,Number=1,Born=0,Expires=10,
            X=lot.Right+.2,Y=lot.Top-.9,Z=.72,DX=-20});
        Array.Clear(hits,0,12);city.Frame=1;city.AdvanceShots(damage,hits,gain);city.Frame++;city.AdvanceShots(damage,hits,gain);
        Check(hits[6]==0&&hits[7]==1,"solid blocks area tags and exposed fly receives one");
        using(var session=new Session(graph,c)){
            session.PauseAtBoundary();session.Reset(c,false,true,true);
            session.World.Shots.Add(new ArenaShot{Match=session.World.MatchId,Number=1,Expires=90});
            Take(session.World,0,0);session.World.Bodies[0].RifleLoaded=2;session.ChangeMap(ArenaMap.SmallCity);
            Check(session.World.Shots.Count==0&&session.World.Bodies[0].RifleLoaded==2&&session.Paused,"map transfer clears effects, retains rounds");
            int f=session.Latest.Frame;session.StepOnce();Check(session.Latest.Frame==f+1&&session.Paused,"one paused step");
            session.Reset(c,true);Check(session.World.Bodies.All(b=>b.Spent),"new match starts empty");
        }
        Files.JsonFile(Files.PathOf("validation/flight-rules.json"),new{scripted=true,seed=c.Seed,roster=12,magazines=true,cancelled_reload=true,life_boundary=true,one_impact=true,obstruction=true,terrain_landing=true,capture_height=true,checkpoint=true,paused_map_transfer=true,swept_contact=true});
    }
}
}
