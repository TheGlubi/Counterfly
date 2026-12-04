using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;

namespace FlyWireArena {
internal static class CityChecks {
    static void Assert(bool test,string why){if(!test)throw new Exception("City check: "+why);}
    public static Settings Defaults(){return new Settings{Mode=ArenaMode.CityControlPoint,Map=ArenaMap.SmallCity};}
    static void Park(World w){for(int i=0;i<12;i++){var p=City.SpawnSlot(i/6,i%6);w.Bodies[i].X=p.X;w.Bodies[i].Y=p.Y;}}
    static void TickRules(World w){if(w.Ended)return;w.Frame++;w.ResolveControl(new double[12]);if(!w.Ended)w.AdvanceRespawns();}
    static void Occupy(World w,int i){w.Bodies[i].X=0;w.Bodies[i].Y=0;}
    public static void Run(Graph g){
        var w=new World(g,Defaults());var report=new Dictionary<string,object>();
        Assert(w.Bodies.Count(b=>b.Team==0)==6&&w.Bodies.Count(b=>b.Team==1)==6&&w.Brains.Distinct().Count()==12,"two independent six-fly teams");
        Park(w);TickRules(w);Assert(w.Control.Status=="Neutral","empty point");Occupy(w,0);
        for(int j=0;j<50;j++)TickRules(w);Assert(w.Control.Score(0,w.Config)==1&&w.Control.Score(1,w.Config)==0,"one second sole presence");
        Occupy(w,1);Occupy(w,6);TickRules(w);Assert(w.Control.Status=="Contested"&&w.Control.TicksA==50,"two versus one is contested");
        Park(w);Occupy(w,6);TickRules(w);Assert(w.Control.TicksB==1,"team B scores immediately after A leaves");
        var boundary=new Body{X=City.PointRadius,Z=City.PointTop};
        Assert(City.InPoint(boundary),"inclusive cylinder boundary");boundary.X+=.0001;Assert(!City.InPoint(boundary),"outside radius");
        boundary.X=0;boundary.Z+=.0001;Assert(!City.InPoint(boundary),"above cylinder");boundary.Z=-.001;Assert(!City.InPoint(boundary),"below floor");
        boundary.Z=0;boundary.Out=true;Assert(!City.InPoint(boundary),"out excluded");
        report["occupancy"]="empty, A-only, B-only, out, 2v1 contested, radial and both vertical limits passed";
        var who=w.Brains[3];who.Gain[1]=.73;who.Eligibility[2]=.3;uint rng=who.Rng;
        for(int repeat=0;repeat<3;repeat++){w.KnockOut(3);int due=w.Bodies[3].ReturnFrame;w.Frame=due-1;w.AdvanceRespawns();Assert(w.Bodies[3].Out,"no early respawn");
            w.Frame=due;w.AdvanceRespawns();Assert(!w.Bodies[3].Out&&w.Bodies[3].Respawns==repeat+1&&w.Bodies[3].Energy==w.Config.StartEnergy&&w.Bodies[3].Damage==0,"body restored");
            Assert(w.Brains[3]==who&&who.Rng==rng&&who.Gain[1]==.73&&who.Eligibility[2]==0&&w.Bodies.Length==12,"identity preserved");}
        var blocked=new Body[19];for(int i=0;i<18;i++){var p=City.SpawnSlot(0,i);blocked[i+1]=new Body{X=p.X,Y=p.Y};}
        V3 open;Assert(!City.Spawn(blocked,0,0,out open),"all spawn slots unavailable");blocked[2].Out=true;
        Assert(City.Spawn(blocked,0,0,out open)&&City.Valid(open.X,open.Y),"fallback spawn slot");
        report["respawn"]="three repeat cycles, retained RNG/weights/brain identity, eligibility reset, blocked/fallback slots";
        Assert(!w.Opponent(0,1)&&w.Opponent(0,6),"friendly-fire off");w.Config.FriendlyFire=true;Assert(w.Opponent(0,1),"friendly-fire on");
        foreach(bool friendly in new[]{false,true}){
            var arena=new World(g,Defaults());arena.Config.FriendlyFire=friendly;arena.Bodies[0].X=0;arena.Bodies[0].Y=0;arena.Bodies[1].X=1.8;arena.Bodies[1].Y=0;
            var empty=arena.Bodies[0];empty.RifleLoaded=empty.RifleStock=empty.RpgLoaded=empty.RpgStock=0;
            arena.Bodies[0].NextDecision=100;arena.Bodies[0].Action="Engage";arena.Brains[0].Signal[4]=.5;arena.Step();
            Assert((arena.Bodies[1].Damage>0)==friendly,"actual friendly contact resolution");
        }
        report["friendly_fire"]="same-team contact through full world step tested both ways";
        var vision=new World(g,Defaults());vision.Bodies[0].X=vision.Bodies[6].X=-10.5;
        vision.Bodies[0].Y=-3.4;vision.Bodies[6].Y=3.4;vision.Step();Assert(vision.Bodies[0].Target<0,"occluded nearby enemy");
        var unplug=new World(g,Defaults());var wired=new World(g,Defaults());
        foreach(var brain in unplug.Brains)brain.Disconnect=true;
        for(int t=0;t<12;t++){unplug.Step();wired.Step();}
        Assert(unplug.Bodies.All(b=>b.Distance==0)&&wired.Bodies.All(b=>b.Distance>0),"objective requires wiring");
        var rewards=new World(g,Defaults());Occupy(rewards,0);var impulse=new double[12];rewards.ResolveControl(impulse);
        Assert(impulse[0]==rewards.Config.HoldReward*World.Dt&&impulse.Skip(1).All(x=>x==0),"reward only active local holder");
        Occupy(rewards,1);rewards.Book.Flies[0].Trace[0]=1;
        double initial=rewards.Book.Flies[0].Objective;
        for(int k=0;k<50;k++){rewards.Frame++;rewards.ResolveControl(impulse);}
        double teamSecond=rewards.Config.ScoreRewardScale*rewards.Config.PointsPerSecond/rewards.Config.TargetScore;
        double holderSecond=rewards.Book.Flies[0].Objective-initial;
        Assert(Math.Abs(holderSecond-teamSecond-1)<1e-9&&Math.Abs(rewards.Book.Flies[0].Gradient[0]-holderSecond)<1e-9,"one second of holding reaches the objective learner");
        var scoreEvent=rewards.Book.Events.Last();
        Assert(scoreEvent.Holders==3&&Math.Abs(scoreEvent.RewardPerHolder-1)<1e-9&&Math.Abs(rewards.Book.Flies[1].Objective-rewards.Book.Flies[2].Objective-1)<1e-9,"two holders each receive full personal credit");
        double beforeContest=rewards.Book.Flies[0].Objective;
        Occupy(rewards,6);Array.Clear(impulse,0,12);rewards.Frame++;rewards.ResolveControl(impulse);Assert(impulse.All(x=>x==0)&&rewards.Book.Flies[0].Objective==beforeContest,"no contested reward");
        report["city_neural_loop"]=new{occluded_enemy_filtered=true,intact_distance_mm=wired.Bodies.Sum(b=>b.Distance),disconnected_distance_mm=unplug.Bodies.Sum(b=>b.Distance),localized_hold_reward=true};
        Park(w);Occupy(w,0);w.Config.TargetScore=1;w.Control=new ControlState{TicksA=49};w.KnockOut(4);TickRules(w);
        Assert(w.Result.Contains("target reached")&&w.Result.Contains("Team A"),"target finish");int frame=w.Frame;w.Step();Assert(w.Frame==frame&&w.Bodies[4].Out,"end freeze");
        foreach(bool draw in new[]{false,true}){
            var end=new World(g,Defaults());end.Config.CitySeconds=1;end.Frame=49;end.Control.TicksB=draw?0:3;TickRules(end);
            Assert(end.Ended&&end.Result.Contains(draw?"Draw":"Team B")&&end.Result.Contains("time limit"),"timeout");
        }
        report["endings"]="target, higher-score timeout, equal-score draw, frozen final state";
        var persist=new World(g,Defaults());persist.Watched=7;persist.Chase=true;persist.Control.TicksB=8;persist.KnockOut(7);persist.Step();
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".fwa");
        try{persist.Save(file);var copy=World.Load(g,file);copy.Step();persist.Step();
            Assert(copy.Watched==7&&copy.Chase&&copy.Bodies[7].Out&&copy.Bodies[7].ReturnFrame==persist.Bodies[7].ReturnFrame&&
                Files.Json().Serialize(copy.Bodies)==Files.Json().Serialize(persist.Bodies)&&Files.Json().Serialize(copy.Control)==Files.Json().Serialize(persist.Control),"checkpoint continuation");}
        finally{if(File.Exists(file))File.Delete(file);}
        report["checkpoint"]="spectator, score, respawn deadline and full body continuation";
        // Reproduce the previous binary layout with a pre-city settings payload.
        string legacy=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".fwa");
        try{
            var oldConfig=new Settings{Flies=2,MovementScale=1};var old=new World(g,oldConfig);old.Step();
            using(var f=File.Create(legacy))using(var zip=new System.IO.Compression.GZipStream(f,System.IO.Compression.CompressionMode.Compress))using(var wr=new BinaryWriter(zip)){
                wr.Write("FWA-CHECKPOINT-1");wr.Write(g.Hash);wr.Write("{\"Flies\":2,\"Mode\":0}");wr.Write(old.Frame);wr.Write(false);wr.Write("");
                wr.Write(Files.Json().Serialize(old.Bodies));wr.Write(Files.Json().Serialize(old.Events));foreach(var brain in old.Brains)brain.Save(wr);
            }
            var oldLoaded=World.Load(g,legacy);foreach(var body in old.Bodies)old.Refill(body);oldLoaded.Step();old.Step();
            Assert(oldLoaded.Config.Map==ArenaMap.Chamber&&oldLoaded.Watched==0&&!oldLoaded.Chase&&Files.Json().Serialize(old.Bodies)==Files.Json().Serialize(oldLoaded.Bodies),"legacy checkpoint");
        }finally{if(File.Exists(legacy))File.Delete(legacy);}
        report["legacy_checkpoint"]="v1 layout and settings without city fields resumed in the chamber";
        // Replay the same neural and physics steps with extra camera updates and different request speeds.
        var schedule=Defaults();schedule.Seed=41;
        using(var live=new Session(g,schedule)){
            live.PauseAtBoundary();live.Reset(schedule,false);var control=new World(g,schedule);var viewer=new ChaseRig();
            for(int k=0;k<18;k++){
                live.SpeedPercent=k%2==0?25:400;
                for(int j=0;j<k%5+1;j++)viewer.Update(live.Latest.Bodies[k%12],k%12,true,.016);
                live.StepOnce();control.Step();
            }
            Assert(Files.Json().Serialize(live.World.Bodies)==Files.Json().Serialize(control.Bodies)&&
                Files.Json().Serialize(live.World.Control)==Files.Json().Serialize(control.Control)&&
                live.World.Brains.Select(b=>b.TotalSpikes).SequenceEqual(control.Brains.Select(b=>b.TotalSpikes)),"camera/speed invariance");
            Occupy(live.World,0);live.World.KnockOut(1);int due=live.World.Bodies[1].ReturnFrame;
            int frozenFrame=live.World.Frame;int ticks=live.World.Control.TicksA;
            System.Threading.Thread.Sleep(90);Assert(live.World.Frame==frozenFrame&&live.World.Control.TicksA==ticks&&live.World.Bodies[1].ReturnFrame==due,"paused clocks");
        }
        report["clock_and_camera"]="18 matched full-model world steps with varying requested speed and camera sampling; identical body, score and spike totals; pause froze pending timers";
        var cam=new ChaseRig();var target=new Body{X=-6.95,Y=0,Angle=0};
        cam.Update(target,0,true,.05);
        Assert(City.Clear(cam.Focus,cam.Eye,.15)&&cam.Eye.Z>.1,"wall-safe camera");
        double shortArm=cam.Arm;target.Y=5.9;cam.Update(target,0,true,.03);for(int i=0;i<80;i++)cam.Update(target,0,true,.03);
        cam.Orbit(.7,.2);cam.Zoom(.65);cam.Update(target,0,true,.03);Assert(cam.Distance<9&&cam.Offset>.65&&City.Clear(cam.Focus,cam.Eye,.15),"orbit and zoom");
        cam.Recenter();cam.Update(target,1,true,.03);Assert(cam.Offset==0&&cam.Distance==9,"recenter and switch");
        report["camera"]=new{obstructed_arm_mm=shortArm,recentered_arm_mm=cam.Arm,no_solid_intersection=true};
        // Route-following subtest uses the same body radius, waypoint selector and solver as the live controller.
        var routes=new List<object>();for(int team=0;team<2;team++)foreach(int slot in new[]{0,5}){
            var p=City.SpawnSlot(team,slot);var b=new Body{X=p.X,Y=p.Y};int i=6*team+slot;double length=0;int lane=0;
            for(int j=0;j<900&&!City.InPoint(b);j++){var wp=City.Waypoint(b,i);double a=Math.Atan2(wp.Y-b.Y,wp.X-b.X);
                City.Move(b,.08*Math.Cos(a),.08*Math.Sin(a));length+=.08;if(Math.Abs(Math.Abs(b.X)-10.5)<.12)lane=Math.Sign(b.Y);
                Assert(City.Valid(b.X,b.Y),"route clip");}
            Assert(City.InPoint(b)&&lane==(slot==0?-1:1),"two approaches per side");
            routes.Add(new{team,slot,lane,distance_mm=length});}report["routes"]=routes;
        Files.JsonFile(Files.PathOf("validation/city-rules.json"),report);
    }
}
internal sealed class CityProbe {
    readonly Session session;readonly Stopwatch clock=Stopwatch.StartNew();long paints;double start;
    int stage,maxCrowd,maxA,maxB;bool contested,seenKO,waitingFollow,checkedRespawnCamera;int watchedKO=-1;bool returned;
    readonly ArenaMap map;readonly string prefix;
    public CityProbe(Session s){session=s;map=s.Latest.Config.Map;prefix=map==ArenaMap.Trenches?"quality-after":"quality-city";}
    static void Shot(Desk d,string name){
        if(d.WindowState==System.Windows.Forms.FormWindowState.Minimized)d.WindowState=System.Windows.Forms.FormWindowState.Normal;
        d.PerformLayout();d.RefreshChrome();
        using(var b=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){
        d.Controls[0].DrawToBitmap(b,new Rectangle(Point.Empty,d.ClientSize));b.Save(Files.PathOf("validation/"+name+".png"));}}
    public void Cycle(Desk form){
        try{
            var s=session.Latest;
            if(stage==0){
                form.ClientSize=new Size(1324,821);form.PerformLayout();form.Text="FlyWire Arena · Visual check";session.PauseAtBoundary();var config=CityChecks.Defaults();config.Map=map;config.Seed=784;config.CitySeconds=36;session.Reset(config,false);session.SpeedPercent=100;
                form.Setup();
                System.Func<System.Windows.Forms.Control,System.Collections.Generic.IEnumerable<System.Windows.Forms.Control>> walk=null;
                walk=c=>c.Controls.Cast<System.Windows.Forms.Control>().SelectMany(v=>new[]{v}.Concat(walk(v)));
                var choices=walk(form).OfType<System.Windows.Forms.Button>().Where(v=>v.Visible).ToArray();
                choices.Single(v=>v.Text.StartsWith(MapCard.Name(map))).PerformClick();
                Shot(form,prefix+"-menu");
                choices.Single(v=>v.Text=="Settings").PerformClick();choices.Single(v=>v.Text=="Back to maps").PerformClick();
                choices.Single(v=>v.Text=="Start match").PerformClick();
                form.RefreshChrome();walk(form).OfType<System.Windows.Forms.Button>().Single(v=>v.Visible&&v.Text=="Pause").PerformClick();
                if(!session.Paused||session.Latest.Config.Map!=map)throw new Exception("Map selection or pause failed");
                form.RefreshChrome();walk(form).OfType<System.Windows.Forms.Button>().Single(v=>v.Visible&&v.Text=="Resume").PerformClick();
                session.PauseAtBoundary();session.Reset(config,false,true,true);
                form.Arena.Home();form.SelectFly(0);Shot(form,prefix+"-overview");
                int frame=session.Latest.Frame;form.ToggleChase();form.SwitchFly(1);if(map==ArenaMap.Trenches)form.SelectFly(2);form.Arena.Orbit(map==ArenaMap.Trenches?3.0:.3,map==ArenaMap.Trenches?-.22:.01);form.Arena.ZoomView(map==ArenaMap.Trenches?1.28:1.1);
                Shot(form,prefix+"-chase");
                var hitBox=form.Arena.BodyTargets[form.Arena.Selected];
                if(hitBox.IsEmpty||form.Arena.PickAt(Point.Round(new PointF(hitBox.Left+hitBox.Width/2,hitBox.Top+hitBox.Height/2)))!=form.Arena.Selected)throw new Exception("Spectator could not select the visible fly body");
                form.Arena.Recenter();form.SelectFly(0);
                if(session.Latest.Frame!=frame||form.Arena.Selected!=0)throw new Exception("Paused camera changed world or roster selection");
                var panel=form.ShowFlyControls();
                panel.Temporary.Checked=true;panel.Amount.Value=.3m;panel.Duration.Value=.5m;panel.Apply.PerformClick();
                session.StepOnce();panel.RefreshState();
                if(session.Latest.Roster[0].Appetitive.Active.Mode!=InterventionMode.Temporary)throw new Exception("Temporary change failed");
                panel.Remove.PerformClick();session.StepOnce();panel.RefreshState();
                if(session.Latest.Roster[0].Appetitive.Active.Mode!=InterventionMode.Natural)throw new Exception("Removal failed");
                panel.UntilReset.Checked=true;panel.Amount.Value=.12m;panel.Apply.PerformClick();
                form.SelectFly(1);panel.RefreshState();
                if(session.Latest.Roster[1].Appetitive.Pending!=null||Ink.Manual(session.Latest.Roster[1]))throw new Exception("Selection leaked command");
                form.SelectFly(0);session.StepOnce();panel.RefreshState();
                if(session.Latest.Roster[0].Appetitive.Effective!=.12||!panel.Controls.OfType<System.Windows.Forms.Label>().Any(l=>l.Text.Contains("0.120")||l.Text.Contains("0,120")))throw new Exception("Wrong visible learning input");
                panel.Amount.Focus();
                bool followBefore=form.Arena.Follow;int frameBefore=session.Latest.Frame;
                form.SpectatorKey(new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.F));
                form.SpectatorKey(new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.Space));
                form.SpectatorKey(new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.OemCloseBrackets));
                if(!session.Paused||form.Arena.Selected!=0||form.Arena.Follow!=followBefore||session.Latest.Frame!=frameBefore)throw new Exception("Drawer shortcut leak");
                var original=form.ClientSize;form.Size=new Size(1920,1080);form.PerformLayout();
                if(form.Arena.Width<900||!panel.Visible)throw new Exception("Wide layout failed");Shot(form,prefix+"-wide");form.Size=new Size(920,620);form.PerformLayout();
                if(form.Arena.Width<380||!panel.Visible)throw new Exception("Narrow drawer layout");
                Shot(form,prefix+"-small");form.ClientSize=original;form.PerformLayout();
                form.Arena.Orbit(-2.75,-.21);form.Arena.ZoomView(1.07);
                Shot(form,prefix+"-controls");
                panel.Clear.PerformClick();session.StepOnce();form.SetDrawer(0);
                if(Ink.Manual(session.Latest.Roster[0]))throw new Exception("Persistent clear failed");
                int frozen=session.Latest.Frame;form.SetDrawer(2);form.SetDrawer(0);
                if(session.Latest.Frame!=frozen)throw new Exception("Advanced changed paused state");
                // Exercise the actual spectator through a deterministic knockout and a short fixture respawn.
                session.World.Config.RespawnSeconds=.06;session.World.KnockOut(0);session.StepOnce();
                form.Arena.Recenter();string watched=session.Latest.Roster[0].Id;
                if(!session.Latest.Bodies[0].Out||form.Arena.Selected!=0)throw new Exception("Camera lost waiting fly");
                Shot(form,prefix+"-waiting");
                for(int n=0;n<4;n++)session.StepOnce();
                checkedRespawnCamera=!session.Latest.Bodies[0].Out&&session.Latest.Bodies[0].Respawns==1&&session.Latest.Roster[0].Id==watched&&form.Arena.Selected==0&&form.Arena.Follow;
                if(!checkedRespawnCamera)throw new Exception("Camera lost returning fly");
                session.Reset(config,false,true,true);form.SelectFly(0);form.Arena.Recenter();
                form.ClientSize=new Size(1324,750);form.PerformLayout();form.Arena.Timing.Start();session.Paused=false;start=clock.Elapsed.TotalSeconds;paints=form.Arena.Paints;stage=1;return;
            }
            maxA=Math.Max(maxA,s.Control.InsideA);maxB=Math.Max(maxB,s.Control.InsideB);int crowd=s.Control.InsideA+s.Control.InsideB;
            if(crowd>maxCrowd){maxCrowd=crowd;if(crowd>=5){bool follow=form.Arena.Follow;form.Arena.Home();Shot(form,prefix+"-square");if(follow)form.Arena.Recenter();}}
            contested|=s.Control.InsideA>0&&s.Control.InsideB>0;
            if(!seenKO){int ko=Array.FindIndex(s.Bodies,b=>b.Out);if(ko>=0){watchedKO=ko;seenKO=true;form.SelectFly(ko);form.Arena.Recenter();waitingFollow=form.Arena.Selected==ko;Shot(form,prefix+"-waiting");}}
            if(watchedKO>=0&&!s.Bodies[watchedKO].Out&&s.Bodies[watchedKO].Respawns>0)returned=true;
            if(s.Result=="")return;
            session.PauseAtBoundary();double wall=clock.Elapsed.TotalSeconds-start;
            session.Export(Files.PathOf("validation/"+prefix+"-run"));
            var report=new{requested_rate=session.SpeedPercent/100.0,neural_step_ms=1,physics_step_ms=20,sim_seconds=s.Time,wall_seconds=wall,achieved=s.Time/wall,mean_fps=(form.Arena.Paints-paints)/wall,
                peak_ram_bytes=Process.GetCurrentProcess().PeakWorkingSet64,neurons=session.Graph.N,pairs=session.Graph.E,
                last_256_world_steps_median_ms=session.NeuralWorkerMs.Median(),quality=form.Arena.RenderQuality,frame_times=form.Arena.Timing.Report(),viewport_width=form.Arena.Width,viewport_height=form.Arena.Height,client_width=form.ClientSize.Width,client_height=form.ClientSize.Height,map=map.ToString(),seed=s.Config.Seed,checkedRespawnCamera,participants=s.Bodies.Length,peak_point_occupancy=maxCrowd,maxA,maxB,contested,waitingFollow,returned,
                knockouts=s.Bodies.Sum(b=>b.Knockouts),respawns=s.Bodies.Sum(b=>b.Respawns),hits=s.Bodies.Sum(b=>b.Hits),
                scoreA=s.Control.Score(0,s.Config),scoreB=s.Control.Score(1,s.Config),result=s.Result};
            Files.JsonFile(Files.PathOf("validation/"+prefix+"-performance.json"),report);
            if(!contested||maxCrowd<4||s.Bodies.Any(b=>!session.World.InBounds(b.X,b.Y)||b.Z+1e-7<session.World.Support(b.X,b.Y,City.BodyRadius)||b.Z>session.World.Ceiling+.001))throw new Exception("Crowded match or map containment check failed");
            form.Close();
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/"+prefix+"-gui-error.txt"),e.ToString());Environment.ExitCode=1;form.Close();}
    }
}
}
