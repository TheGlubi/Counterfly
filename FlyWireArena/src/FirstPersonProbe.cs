using System;
using System.Drawing;
using System.IO;
using System.Linq;
namespace FlyWireArena {
// --first-person-render: plays the shortened Dust II match in first person and saves screenshots of the spawn view,
// a fly aiming at an opponent, and the damage report after a round, to validation/first-person-*.png.
internal sealed class FirstPersonProbe {
    readonly Session session;int phase,sweeps;double nextSweep;bool aim,report,menus;int reportFly=-1;readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
    public FirstPersonProbe(Session s){session=s;}
    static void Shot(Desk d,string name){d.RefreshChrome();d.Refresh();using(var b=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){d.Controls[0].DrawToBitmap(b,new Rectangle(Point.Empty,d.ClientSize));b.Save(Files.PathOf("validation/first-person-"+name+".png"));}}
    public void Cycle(Desk d){
        try{
            if(phase==0){phase++;session.PauseAtBoundary();d.ClientSize=new Size(1320,790);session.Reset(DustCheck.Match(),false,true,true);session.PauseAtBoundary();session.StepOnce();
                d.SelectFly(0);d.Arena.Recenter();if(!d.Arena.FirstPerson)d.Arena.ToggleFirstPerson();d.Refresh();d.Refresh();Shot(d,"spawn");
                clock.Start();session.Paused=false;return;}
            var s=session.Latest;if(s.Round==null)return;
            if(!menus&&s.Round.Phase==RoundPhase.Buy){menus=true;session.PauseAtBoundary();d.Arena.ToggleBuy();Shot(d,"buy-menu");d.Arena.ToggleBuy();
                d.Arena.ShowScores(true);Shot(d,"scoreboard");d.Arena.ShowScores(false);session.Paused=false;}
            // Sweep: every 5 simulated seconds of play, one fly in first person and in the chase view, airborne flies first.
            if(sweeps<12&&(s.Round.Phase==RoundPhase.Live||s.Round.Phase==RoundPhase.Planted)&&s.Time>=nextSweep){
                nextSweep=s.Time+5;
                var alive=Enumerable.Range(0,s.Bodies.Length).Where(k=>!s.Bodies[k].Out).ToList();
                if(alive.Count>0){
                    var flying=alive.Where(k=>s.Bodies[k].Flight!=FlightState.Grounded).ToList();
                    int i=sweeps%2==0&&flying.Count>0?flying[sweeps/2%flying.Count]:alive[sweeps%alive.Count];
                    session.PauseAtBoundary();d.SelectFly(i);string name="sweep-"+sweeps.ToString("00")+"-fly"+(i+1)+(s.Bodies[i].Flight!=FlightState.Grounded?"-air":"");
                    d.Refresh();d.Refresh();Shot(d,name+"-fp");
                    d.Arena.ToggleFirstPerson();d.Arena.Recenter();d.Refresh();d.Refresh();Shot(d,name+"-chase");d.Arena.ToggleFirstPerson();
                    sweeps++;session.Paused=false;
                }
            }
            if(!aim&&(s.Round.Phase==RoundPhase.Live||s.Round.Phase==RoundPhase.Planted)){
                int i=Array.FindIndex(s.Bodies,b=>!b.Out&&b.Target>=0&&b.Handling==ToolState.Firing);
                if(i>=0){session.PauseAtBoundary();d.SelectFly(i);d.Refresh();d.Refresh();Shot(d,"aim");aim=true;session.Paused=false;}
            }
            if(!report&&s.Round.Phase==RoundPhase.Result){
                int best=Enumerable.Range(0,10).OrderByDescending(i=>s.Round.Flies[i].HitsTo.Sum()+s.Round.Flies.Sum(o=>o.HitsTo[i])).First();
                session.PauseAtBoundary();d.SelectFly(best);d.Refresh();Shot(d,"report");report=true;reportFly=best;session.Paused=false;
            }
            if(report&&aim&&sweeps>=12||s.Result!=""||clock.Elapsed.TotalSeconds>420){
                session.PauseAtBoundary();var r=session.Latest.Round;
                Files.JsonFile(Files.PathOf("validation/first-person-render.json"),new{sim=s.Time,wall=clock.Elapsed.TotalSeconds,aim,report,reportFly,
                    given=reportFly<0?null:r.Flies[reportFly].DamageTo.Select(v=>Math.Round(v,1)).ToArray(),
                    hits=reportFly<0?null:r.Flies[reportFly].HitsTo,render=d.Arena.Timing.Report()});
                d.Close();
            }
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/first-person-error.txt"),e.ToString());Environment.ExitCode=1;d.Close();}
    }
}
}
