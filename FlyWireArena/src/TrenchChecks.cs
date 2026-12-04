using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace FlyWireArena {
internal static class TrenchChecks {
    static void Require(bool test,string name){if(!test)throw new Exception("Trench check failed: "+name);}
    public static void Run(Graph graph){
        var cfg=CityChecks.Defaults();cfg.Map=ArenaMap.Trenches;
        var w=new World(graph,cfg);int routes=0,returns=0;
        for(int i=0;i<12;i++){
            Body b=w.Bodies[i].Copy();
            Require(Trench.Valid(b.X,b.Y)&&b.Z==Landscape.Height(b.X,b.Y)&&b.Team==i/6,"grounded spawn");
            Require(w.Bodies.Where((v,j)=>j!=i).All(v=>Math.Sqrt(Math.Pow(v.X-b.X,2)+Math.Pow(v.Y-b.Y,2))>=1.65),"spawn spacing");
            var trail=new List<V3>();var rig=new ChaseRig();
            for(int j=0;j<1400&&!Trench.InPoint(b);j++){
                trail.Add(new V3(b.X,b.Y,b.Z));var p=Trench.Routes.Waypoint(b,i);
                b.Angle=Math.Atan2(p.Y-b.Y,p.X-b.X);w.Move3D(b,.08*Math.Cos(b.Angle),.08*Math.Sin(b.Angle));
                Require(Trench.Valid(b.X,b.Y)&&Math.Abs(b.Z-trail.Last().Z)<=.16 && Math.Abs(b.Z-w.Support(b.X,b.Y,City.BodyRadius))<1e-7,"traversal and slope continuity");
                rig.Update(b,i,false,.035,true);
                Require(Trench.Ray(new V3(b.X,b.Y,b.Z+.85),rig.Eye,.10)>=1&&rig.Eye.Z>Landscape.Height(rig.Eye.X,rig.Eye.Y),"chase clearance");
            }
            Require(Trench.InPoint(b),"objective reached");routes++;
            trail.Reverse();foreach(var p in trail)w.Move3D(b,p.X-b.X,p.Y-b.Y);
            Require(Math.Abs(b.X-w.Bodies[i].X)<1e-6&&Math.Abs(b.Y-w.Bodies[i].Y)<1e-6,"return route");returns++;
        }
        var test=new Body{Z=Trench.Height(0)};Require(Trench.InPoint(test),"floor in zone");test.Z-=.001;Require(!Trench.InPoint(test),"below floor");
        test.Z=Trench.Height(0)+City.PointTop+.001;Require(!Trench.InPoint(test),"above zone");
        Require(Trench.Ray(new V3(-18,3,-2.4),new V3(-18,12,-2.4),0)<1,"bank blocks sense");
        Require(Trench.Ray(new V3(-18,0,-2.7),new V3(18,0,-2.7),0)<1,"ramp blocks sense");
        int legal=0;var todo=new Queue<Tuple<int,int>>();var free=new HashSet<Tuple<int,int>>();
        for(int x=-35;x<=35;x++)for(int y=-22;y<=22;y++)if(Trench.Valid(x,y)){legal++;free.Add(Tuple.Create(x,y));}
        todo.Enqueue(Tuple.Create(0,0));free.Remove(Tuple.Create(0,0));while(todo.Count>0){var pos=todo.Dequeue();
            for(int k=0;k<4;k++){var v=Tuple.Create(pos.Item1+(k==0?1:k==1?-1:0),pos.Item2+(k==2?1:k==3?-1:0));if(free.Remove(v))todo.Enqueue(v);}}
        Require(free.Count==0,"all sampled lanes connect");
        using(var session=new Session(graph,cfg)){
            session.PauseAtBoundary();session.Reset(cfg,false,true,true);var f=session.World.Roster[0];var brain=session.World.Brains[0];
            session.Intervene(f.Id,SignalTarget.Arousal,Adjustment.Make(InterventionMode.Persistent,.73,0));session.StepOnce();
            double held=session.World.Roster[0].Arousal.Effective;int frame=session.World.Frame;
            session.ChangeMap(ArenaMap.SmallCity);session.ChangeMap(ArenaMap.Trenches);
            Require(ReferenceEquals(brain,session.World.Brains[0])&&ReferenceEquals(f,session.World.Roster[0])&&session.World.Frame==frame&&f.Arousal.Effective==held,"map transfer retains neural and intervention state");
            var match=session.World;match.Config.RespawnSeconds=.08;match.KnockOut(0);for(int k=0;k<6;k++)session.StepOnce();
            Require(!match.Bodies[0].Out&&match.Bodies[0].Respawns==1&&match.Bodies[0].Z==Landscape.Height(match.Bodies[0].X,match.Bodies[0].Y)&&f.Id==match.Roster[0].Id&&f.Arousal.Effective==.73,"grounded identity on return");
            string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".fwa");
            try{match.Save(tmp);var copy=World.Load(graph,tmp);match.Step();copy.Step();
                Require(copy.IsTrench&&Files.Json().Serialize(match.Bodies)==Files.Json().Serialize(copy.Bodies)&&Files.Json().Serialize(match.Roster)==Files.Json().Serialize(copy.Roster),"trench checkpoint continuation");}
            finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        Files.JsonFile(Files.PathOf("validation/trench-rules.json"),new{spawn_routes=routes,return_routes=returns,reachable_one_mm_centers=legal,grounded_ramps=true,low_sightline_blocked=true,vertical_capture_limits=true,camera_on_ramps=true,live_map_transfer=true,checkpoint=true,respawn=true});
    }
}
}
