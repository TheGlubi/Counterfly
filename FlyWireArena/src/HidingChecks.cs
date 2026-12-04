using System;
using System.IO;
using System.Linq;

namespace FlyWireArena {
internal static class HidingChecks {
    static void Require(bool ok,string reason){if(!ok)throw new Exception("Hiding rule: "+reason);}
    internal static void Run(Graph graph){
        var w=new World(graph,CityChecks.Defaults());var fly=w.Bodies[0];
        for(int tick=0;tick<World.HideLimit-1;tick++){
            for(int j=1;j<w.Bodies.Length;j++)w.Bodies[j].TaggedAt=w.Frame;
            w.SensoryArousal(0,0);w.CheckEngagement();w.Frame++;
        }
        double stress=w.Roster[0].Stress;
        Require(!fly.Out&&fly.IdleTicks==499&&stress>.95&&fly.HidingWarning.Contains("0.1"),"warning before ten seconds");
        w.Brains[0].Signal[0]=.1;fly.Action="Rest";fly.Speed=0;w.RespondToAlarm(0);
        Require(fly.Action=="Take point"&&fly.Speed>0,"stress prompts leaving shelter");
        w.CreditDamage(0,w.Origin(6,1),1);
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".fwa");
        try{
            w.Save(path);var resumed=World.Load(graph,path);
            resumed.Step();Require(resumed.Bodies[0].BurstAt==500,"checkpoint keeps the clock");
        }finally{if(File.Exists(path))File.Delete(path);}
        w.Step();
        Require(w.Frame==500&&fly.Out&&fly.BurstAt==500&&fly.Knockouts==1,"burst at ten simulated seconds");
        Require(w.Bodies.Skip(1).All(b=>!b.Out&&b.Damage==0)&&w.Book.Flies[6].Combat==0&&w.Book.Flies[0].Penalty<0,"individual knockout and learning consequence");
        w.CheckEngagement();Require(fly.Knockouts==1,"single knockout");
        w.Frame=fly.ReturnFrame;w.AdvanceRespawns();
        Require(!fly.Out&&fly.IdleTicks==0&&w.Roster[0].Stress==0,"fresh life");
        fly.X=0;fly.Y=0;fly.Z=0;fly.IdleTicks=499;w.CheckEngagement();
        Require(!fly.Out&&fly.IdleTicks==0,"holding the point");
        fly.X=-2;fly.Y=0;var other=w.Bodies[6];other.X=2;other.Y=0;other.Z=0;
        EquipmentChecks.Take(w,0,0);
        Require(w.FireTool(0,6,new double[12],new int[12],new double[12]),"accepted shot");
        fly.X=-20;fly.IdleTicks=499;w.CheckEngagement();Require(fly.IdleTicks==0,"firing on the last tick");
        w.Frame++;fly.IdleTicks=400;fly.Target=6;fly.X=-7;fly.Y=5;other.X=-10;other.Y=5;
        w.Sense(0);
        Require(fly.Target==6,"local rival visible from the test position");
        fly.OwnTravelX=-1;w.CheckEngagement();Require(fly.IdleTicks==0,"advancing toward a visible rival away from the point");
        fly.Target=-1;fly.IdleTicks=400;
        var waypoint=City.Waypoint(fly,0);double angle=Math.Atan2(waypoint.Y-fly.Y,waypoint.X-fly.X);
        double dx=Math.Cos(angle),dy=Math.Sin(angle);
        fly.OwnTravelX=-5*dx;fly.OwnTravelY=-5*dy;w.TrackOwnMovement(fly,1.25*dx,1.25*dy,0);w.CheckEngagement();
        Require(fly.IdleTicks==0,"returning to the objective after a retreat");
        fly.Target=6;
        fly.StruckAt=w.Frame;fly.IdleTicks=400;w.CheckEngagement();Require(fly.IdleTicks==401,"incoming contact and stationary sighting do not reset the clock");
        fly.TaggedAt=-10000;fly.IdleTicks=499;w.Config.Mode=ArenaMode.Competition;
        w.CheckEngagement();Require(!fly.Out&&fly.IdleTicks==499,"food competition");
        Files.JsonFile(Files.PathOf("validation/hiding-checks.json"),new{burst_seconds=World.HideLimit*World.Dt,stress_before_burst=stress,verified=true});
    }
}
}
