using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
namespace FlyWireArena {
internal sealed class DustCheck {
    internal static Settings Match(){
        string why;var m=CounterMap.Inspect(out why);if(m==null)throw new InvalidDataException(why);
        return new Settings{Doomscrolling=false,Mode=ArenaMode.Counterfly,Flies=10,RoundMap=m,Map=m.Arena,Overtime=false,Seed=784,HalfRounds=1,WinRounds=2,BuyTime=2,LiveTime=80,SignalTime=40,ResultTime=1.5};
    }
    public static void Run(Graph graph){
        var w=new World(graph,Match());var clock=Stopwatch.StartNew();double near=1000;int takeoffs=0,landings=0,last=0,shots=0,previousShots=0,previousTakeoffs=0,previousLandings=0;
        while(!w.Ended){
            w.Step();var r=w.Round;if(r.Number!=last){last=r.Number;previousShots=previousTakeoffs=previousLandings=0;}
            int now=w.Bodies.Sum(b=>b.RifleShots);shots+=now-previousShots;previousShots=now;
            now=w.Bodies.Sum(b=>b.Takeoffs);takeoffs+=now-previousTakeoffs;previousTakeoffs=now;
            now=w.Bodies.Sum(b=>b.Landings);landings+=now-previousLandings;previousLandings=now;
            if(r.Carrier>=0){var b=w.Bodies[r.Carrier];var p=w.Config.RoundMap.ObjectiveRegions[r.Flies[r.Carrier].ChoiceSite];near=Math.Min(near,City.Distance(new V3(b.X,b.Y,b.Z),new V3(p.X,p.Y,p.Z)));}

        }
        Files.JsonFile(Files.PathOf("validation/counter-dust-match.json"),new{actual_repository_map=true,map=w.Config.RoundMap.Name,seed=784,rounds=w.Round.Number,sim=w.Sim,wall=clock.Elapsed.TotalSeconds,
            w.Round.Purchases,w.Round.Activations,w.Round.Defuses,takeoffs,landings,shots,nearest_site=near,score=w.Round.Score,w.Result,changed=w.Round.Flies.Count(f=>f.Weights.Any(v=>v!=0))});
    }
    readonly Session session;readonly Stopwatch clock=new Stopwatch();int phase;Bitmap target;bool air,walk,land,held;
    public DustCheck(Session s){session=s;}
    static void Shot(Desk d,string name){d.RefreshChrome();d.Refresh();using(var b=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){d.Controls[0].DrawToBitmap(b,new Rectangle(Point.Empty,d.ClientSize));b.Save(Files.PathOf("validation/counter-dust-"+name+".png"));}}
    void CaptureOpportunities(Desk d){
        foreach(bool defuse in new[]{false,true}){
            var w=DefusalChecks.Opportunity(session.Graph,defuse,920);int watched=defuse?5:w.Round.Carrier;
            for(int j=0;j<180&&!w.Round.Flies[watched].Working;j++)w.Step();
            if(!w.Round.Flies[watched].Working)throw new Exception("Expected a visible objective interaction.");
            LoadFrame(d,w,watched,defuse?"defusing-fixture":"planting-fixture");
        }
        var encounter=new World(session.Graph,CounterChecks.Fixture());encounter.Step();
        encounter.Frame=encounter.Round.Deadline;encounter.ResolveRound();
        encounter.Bodies[0].X=-2;encounter.Bodies[0].Y=0;encounter.Bodies[5].X=2;encounter.Bodies[5].Y=0;
        for(int j=0;j<150;j++){encounter.Step();int index=Array.FindIndex(encounter.Bodies,b=>b.Handling==ToolState.Firing);
            if(index>=0){LoadFrame(d,encounter,index,"weapon-fixture");return;}}
        throw new Exception("Expected a visible game shot in the controlled encounter.");
    }
    void LoadFrame(Desk d,World w,int i,string name){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".fwa");
        try{w.Save(path);session.Checkpoint(path,true);session.PauseAtBoundary();d.SelectFly(i);d.Arena.Recenter();d.Arena.Orbit(2.0,-.23);d.Arena.ZoomView(1.5);Shot(d,name);}
        finally{if(File.Exists(path))File.Delete(path);}
    }
    public void Render(Desk d){
        try{
            if(phase==0){phase++;session.PauseAtBoundary();d.ClientSize=new Size(1320,790);session.Reset(Match(),false,true,true);session.PauseAtBoundary();session.StepOnce();
                d.Arena.Home();d.Arena.ZoomView(1.2);Shot(d,"overview");d.SelectFly(0);d.Arena.Recenter();d.Arena.Orbit(2.5,-.14);Shot(d,"ground");
                target=new Bitmap(d.Arena.Width,d.Arena.Height);d.Arena.Timing.Start();clock.Start();session.Paused=false;return;}
            d.Arena.DrawToBitmap(target,new Rectangle(Point.Empty,d.Arena.Size));var s=session.Latest;
            int i=Array.FindIndex(s.Bodies,b=>b.Flight==FlightState.Airborne&&b.Z-b.LocalGround>.7);
            if(!air&&i>=0){air=true;d.SelectFly(i);d.Arena.Recenter();d.Arena.Orbit(1.8,-.15);Shot(d,"air");}
            int moving=Array.FindIndex(s.Bodies,b=>b.Flight==FlightState.Grounded&&b.Speed>.3&&b.Distance>.2);
            if(!walk&&moving>=0){walk=true;d.SelectFly(moving);d.Arena.Recenter();d.Arena.Orbit(1.6,-.25);d.Arena.ZoomView(1.3);Shot(d,"walk");}
            int landing=Array.FindIndex(s.Bodies,b=>b.Landings>0&&b.Flight==FlightState.Grounded);
            if(!land&&landing>=0){land=true;d.SelectFly(landing);d.Arena.Recenter();d.Arena.Orbit(1.8,-.23);d.Arena.ZoomView(1.3);Shot(d,"landing");}
            int firing=Array.FindIndex(s.Bodies,b=>b.Handling==ToolState.Firing);
            if(!held&&firing>=0){held=true;d.SelectFly(firing);d.Arena.Recenter();d.Arena.Orbit(1.6,-.18);Shot(d,"firing");}
            if(s.Time>=12){session.PauseAtBoundary();Files.JsonFile(Files.PathOf("validation/counter-dust-render.json"),new{sim=s.Time,wall=clock.Elapsed.TotalSeconds,air,walk,land,held,landings=s.Bodies.Sum(b=>b.Landings),render=d.Arena.Timing.Report()});target.Dispose();CaptureOpportunities(d);d.Close();}
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/counter-dust-error.txt"),e.ToString());Environment.ExitCode=1;d.Close();}
    }
}
}
