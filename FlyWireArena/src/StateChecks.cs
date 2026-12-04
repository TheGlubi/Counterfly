using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace FlyWireArena {
internal static class StateChecks {
    static void Check(bool ok,string what){if(!ok)throw new Exception("Internal-state check failed: "+what);}
    static bool Near(double a,double b){return Math.Abs(a-b)<1e-8;}
    static void Change(World w,int i,SignalTarget target,InterventionMode mode,double value,double duration){
        w.QueueControl(w.Roster[i].Id,target,Adjustment.Make(mode,value,duration));
    }
    public static void Run(Graph g){
        var report=new Dictionary<string,object>();var settings=CityChecks.Defaults();
        var w=new World(g,settings);var f=w.Roster[0];
        // Isolate a sensory pathway and the learning rule with the original network intact.
        var natural=new World(g,settings);
        Change(w,0,SignalTarget.Arousal,InterventionMode.Persistent,1,0);
        Change(w,0,SignalTarget.Appetitive,InterventionMode.Persistent,.075,0);
        for(int i=0;i<30;i++){w.Step();natural.Step();}
        Check(f.Appetitive.Effective==.075&&Near(f.Appetitive.Natural,0)&&f.Arousal.Effective==1,"effective input");
        Check(w.Bodies[0].Cue[2]>natural.Bodies[0].Cue[2]&&w.Brains[0].TotalSpikes!=natural.Brains[0].TotalSpikes,"arousal enters neural sensory drive");
        Check(w.Brains[0].Gain.Sum()>natural.Brains[0].Gain.Sum(),"appetitive teaching signal changes learned decoder");
        Check(w.Brains[1].TotalSpikes==natural.Brains[1].TotalSpikes&&w.Brains[1].Signal.SequenceEqual(natural.Brains[1].Signal)&&w.Brains[1].Gain.SequenceEqual(natural.Brains[1].Gain)&&w.Roster.Skip(1).All(x=>x.Arousal.Active.Mode==InterventionMode.Natural),"isolated by individual");
        report["downstream"]=new{steps=30,selected_input=f.Appetitive.Effective,generated_input=f.Appetitive.Natural,
            selected_visual=w.Bodies[0].Cue[2],control_visual=natural.Bodies[0].Cue[2],
            selected_spikes=w.Brains[0].TotalSpikes,control_spikes=natural.Brains[0].TotalSpikes,selected_weights=w.Brains[0].Gain.ToArray(),
            control_weights=natural.Brains[0].Gain.ToArray(),other_fly_unmodified=true};
        double memory=w.Brains[0].Gain.Sum();Change(w,0,SignalTarget.Appetitive,InterventionMode.Natural,0,0);
        Change(w,0,SignalTarget.Arousal,InterventionMode.Temporary,.6,.12);
        Change(w,0,SignalTarget.Arousal,InterventionMode.Temporary,.9,.06); // replace pending pulse
        for(int k=0;k<3;k++){w.Step();Check(Near(f.Arousal.Effective,World.Clamp(f.Arousal.Natural+.9*(3-k)/3)),"linear decay");}
        w.Step();Check(f.Arousal.Active.Mode==InterventionMode.Natural&&Near(f.Arousal.Effective,f.Arousal.Natural)&&Near(memory,w.Brains[0].Gain.Sum()),"removal retains experience");
        Change(w,0,SignalTarget.Appetitive,InterventionMode.Temporary,-1,.3);w.Step();
        Check(f.Appetitive.Clamped&&f.Appetitive.Effective==0,"negative offset lower bound");
        bool rejected=false;try{Adjustment.Make(InterventionMode.Persistent,double.NaN,.5);}catch(ArgumentException){rejected=true;}
        Check(rejected,"nonfinite command rejected");
        var invalid=Adjustment.Make(InterventionMode.Temporary,1,.2);Check(invalid.Raw(.8)>1&&World.Clamp(invalid.Raw(.8))==1,"upper bound");
        report["modes"]="natural baseline, replace pulse, 3-step linear decay, lower and upper clamps, finite range, learned state survives removal";
        w.Config.RespawnSeconds=.08;Change(w,0,SignalTarget.Arousal,InterventionMode.Persistent,.8,0);
        w.KnockOut(0);int left=f.Appetitive.Active.Remaining;
        w.Step();w.Step();Check(w.Bodies[0].Out&&f.Appetitive.Active.Remaining==left-2,"countdown while out");
        Change(w,0,SignalTarget.Appetitive,InterventionMode.Temporary,.25,1.0);
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".fwa");
        try{
            w.Save(file);var other=World.Load(g,file);
            Check(other.MatchResetPolicy==w.MatchResetPolicy&&other.Changes.Count==w.Changes.Count,"restore audit and reset policy");
            for(int k=0;k<6;k++){w.Step();other.Step();}
            Check(Files.Json().Serialize(w.Roster)==Files.Json().Serialize(other.Roster)&&!w.Bodies[0].Out&&
                Near(f.Arousal.Effective,.8)&&f.Appetitive.Active.Remaining==44,"checkpoint/pending/respawn");
        }finally{if(File.Exists(file))File.Delete(file);}
        using(var session=new Session(g,settings)){
            session.PauseAtBoundary();session.Reset(settings,false,true,true);
            var x=session.World.Roster[0];session.Intervene(x.Id,SignalTarget.Arousal,Adjustment.Make(InterventionMode.Temporary,.3,.4));
            Thread.Sleep(80);Check(session.Latest.Frame==0&&x.Arousal.Pending!=null&&x.Arousal.Active.Mode==InterventionMode.Natural&&session.SpeedPercent==100,"pending while paused at 1x");
            session.StepOnce();string id=x.Id;int remaining=x.Arousal.Active.Remaining;session.Reset(settings,false);
            Check(session.World.Frame==0&&session.World.Roster[0].Id==id&&session.World.Roster[0].Arousal.Active.Remaining==remaining,"rebase on retained identity");
            session.Reset(settings,true,true);Check(session.World.Roster[0].Id==id&&session.World.Roster[0].Arousal.Active.Mode==InterventionMode.Natural,"separate reset");
            session.Intervene(id,SignalTarget.Arousal,Adjustment.Make(InterventionMode.Persistent,.85,0));session.StepOnce();
            session.Reset(settings,true,false,true);Check(session.World.Roster[0].Id!=id&&session.World.Roster[0].Arousal.Active.Mode==InterventionMode.Natural,"same numbered slot, new individual");
        }
        report["lifecycle"]="pause/step, pending checkpoint, knockout, respawn, rebased new match, explicit intervention reset, fresh identity";
        var a=new Body{NextDecision=100,Action="Approach"};var b=new Body{NextDecision=100,Action="Approach"};var brain=new Brain(g,111);brain.Signal[0]=.8;
        var old=settings.Copy();old.PriorPace();World.Decode(a,brain,old,0);World.Decode(b,brain,settings,0);
        Check(Near(b.Speed/a.Speed,.65),"physical speed ratio");
        report["speed"]=new{prior_mm_s=a.Speed,new_mm_s=b.Speed,ratio=b.Speed/a.Speed,neural_ms=1,body_ms=20};
        double fast=ContactSpan(g,old),slow=ContactSpan(g,settings);
        Check(slow/fast>=1.5&&slow/fast<=2,"comparable sustained contact duration");
        report["sustained_contact"]=new{prior_seconds=fast,new_seconds=slow,ratio=slow/fast};
        report["navigation"]=Walkable();
        Files.JsonFile(Files.PathOf("validation/state-checks.json"),report);
    }
    // Hold the same attack intent and spacing on both builds' pace settings. The
    // actual contact, energy, fatigue, cooldown, damage and knockout rules run.
    static double ContactSpan(Graph g,Settings c){
        var duel=c.Copy();duel.Mode=ArenaMode.Combat;duel.Map=ArenaMap.Chamber;duel.Flies=2;
        var w=new World(g,duel);foreach(var body in w.Bodies){body.RifleLoaded=body.RifleStock=body.RpgLoaded=body.RpgStock=0;body.NextFlight=int.MaxValue;}double onset=-1;
        for(int k=0;k<1000;k++){
            for(int i=0;i<2;i++){var b=w.Bodies[i];b.X=1.9*i;b.Y=0;b.Action=i==0?"Engage":"Rest";
                b.Angle=Math.PI*i;b.NextDecision=int.MaxValue;w.Brains[i].Signal[0]=.8;}
            w.Step();if(w.Bodies[1].Received>0&&onset<0)onset=w.Sim;
            if(w.Bodies[1].Out)return w.Sim-onset;
        }
        throw new Exception("Controlled contact failed to resolve");
    }
    static object Walkable(){
        const double cell=.5;int nx=(int)(City.HalfX*4),ny=(int)(City.HalfY*4);var open=new bool[nx*ny];int count=0;
        for(int y=0;y<ny;y++)for(int x=0;x<nx;x++){int n=y*nx+x;open[n]=City.Valid((x+.5)*cell-City.HalfX,(y+.5)*cell-City.HalfY);if(open[n])count++;}
        var q=new Queue<int>();int start=ny/2*nx+nx/2;q.Enqueue(start);open[start]=false;int seen=0;
        while(q.Count>0){int n=q.Dequeue();seen++;foreach(int k in new[]{n-1,n+1,n-nx,n+nx}){
            if(k<0||k>=open.Length||!open[k])continue;open[k]=false;q.Enqueue(k);}}
        Check(count==seen,"all legal body centers in the 0.5 mm raster connect to the point");
        int paths=0;foreach(double x in new[]{-39.0,-25,0,25,39})foreach(double y in new[]{-25.0,-16,16,25}){
            if(!City.Valid(x,y))continue;var b=new Body{X=x,Y=y};int i=paths%12;
            for(int j=0;j<1650&&!City.InPoint(b);j++){var next=City.Waypoint(b,i);double angle=Math.Atan2(next.Y-b.Y,next.X-b.X);
                City.Move(b,.07*Math.Cos(angle),.07*Math.Sin(angle));Check(City.Valid(b.X,b.Y),"district path crosses solid");}
            Check(City.InPoint(b),"outer district route stalled");paths++;
        }
        // A legal shoulder position lies between the collision pad and normal route pad.
        foreach(var lot in City.Lots){
            var body=new Body{X=lot.Left-City.BodyRadius-.01,Y=(lot.Bottom+lot.Top)/2};
            if(!City.Valid(body.X,body.Y))continue;
            var next=City.Waypoint(body,0);Check(City.Distance(next,new V3(body.X,body.Y,0))>.05,"escape from a wall shoulder");
        }
        return new{width_mm=2*City.HalfX,depth_mm=2*City.HalfY,blocks=City.Lots.Length,raster_mm=cell,reachable_legal_centers=seen,legal_centers=count,outer_paths=paths};
    }
}
}
