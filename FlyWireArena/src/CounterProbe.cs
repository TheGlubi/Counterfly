using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace FlyWireArena {
internal sealed partial class Desk {
    public bool PreferCounter;
    internal void PreviewCounterMenu(){Setup();}
}
internal sealed class CounterProbe {
    readonly Session session;int stage;bool air,land,ground,shop,objective;Bitmap target;readonly Stopwatch wall=new Stopwatch();
    public CounterProbe(Session s){session=s;}
    void Capture(Desk d,string name){d.PerformLayout();d.RefreshChrome();d.Refresh();using(var b=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){d.Controls[0].DrawToBitmap(b,new Rectangle(Point.Empty,d.ClientSize));b.Save(Files.PathOf("validation/counter-"+name+".png"));}}
    public void Cycle(Desk d){
        try{
            if(stage==0){
                stage++;session.PauseAtBoundary();d.ClientSize=new Size(1320,790);d.PreferCounter=true;d.PreviewCounterMenu();Capture(d,"map-menu");
                var back=Find(d).OfType<Button>().First(b=>b.Text=="Back to match");back.PerformClick();
                session.Reset(CityChecks.Defaults(),false,true,true);session.PauseAtBoundary();d.SelectFly(3);d.Arena.Recenter();d.Arena.Orbit(-1.55,-.22);Capture(d,"biped-control");
                d.Arena.Timing.Start();session.SpeedPercent=100;session.Paused=false;wall.Start();return;
            }
            if(target==null)target=new Bitmap(d.Arena.Width,d.Arena.Height);
            d.Arena.DrawToBitmap(target,new Rectangle(Point.Empty,d.Arena.Size));
            var s=session.Latest;
            if(stage==1){
                int flight=Array.FindIndex(s.Bodies,b=>b.Flight==FlightState.Airborne&&b.Z-b.LocalGround>.8);
                if(!air&&flight>=0){d.SelectFly(flight);d.Arena.Recenter();d.Arena.Orbit(2.5,-.22);Capture(d,"flight-control");air=true;}
                if(s.Time<7)return;
                bool landed=s.Bodies.Any(b=>b.Landings>0);
                if(!landed&&s.Time<14)return;
                session.PauseAtBoundary();Files.JsonFile(Files.PathOf("validation/counter-control-render.json"),new{sim=s.Time,wall=wall.Elapsed.TotalSeconds,air,landed,render=d.Arena.Timing.Report()});
                var cfg=CounterChecks.Fixture();cfg.BuyTime=2.2;cfg.LiveTime=10;cfg.SignalTime=4;cfg.ResultTime=1;
                session.Reset(cfg,false,true,true);session.PauseAtBoundary();session.StepOnce();session.StepOnce();d.SelectFly(1);d.Arena.Recenter();d.Arena.Orbit(2.7,-.14);
                Capture(d,"shop-fixture");shop=true;stage=2;wall.Restart();d.Arena.Timing.Start();session.Paused=false;return;
            }
            if(s.Round==null)return;
            if(!ground&&s.Round.Phase==RoundPhase.Live){d.SelectFly(s.Round.Carrier<0?0:s.Round.Carrier);d.Arena.Recenter();d.Arena.Orbit(2.5,-.16);Capture(d,"live-fixture");ground=true;}
            int airborne=Array.FindIndex(s.Bodies,b=>b.Flight==FlightState.Airborne&&b.Z-b.LocalGround>.7);
            if(!land&&airborne>=0){d.SelectFly(airborne);d.Arena.Recenter();d.Arena.Orbit(2.5,-.14);Capture(d,"flight-fixture");land=true;}
            if(!objective&&s.Round.Flies.Any(f=>f.Working)){int i=Array.FindIndex(s.Round.Flies,f=>f.Working);d.SelectFly(i);d.Arena.Recenter();d.Arena.Orbit(2.55,-.15);Capture(d,"interaction-fixture");objective=true;}
            if(s.Result=="")return;
            Files.JsonFile(Files.PathOf("validation/counter-fixture-render.json"),new{fixture=true,sim=s.Time,wall=wall.Elapsed.TotalSeconds,shop,airborne=land,landed=s.Bodies.Sum(b=>b.Landings),objective,s.Result,buys=s.Round.Purchases,plants=s.Round.Activations,defuses=s.Round.Defuses,render=d.Arena.Timing.Report()});d.Close();
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/counter-render-error.txt"),e.ToString());Environment.ExitCode=1;d.Close();}
    }
    static IEnumerable<Control> Find(Control c){foreach(Control child in c.Controls){yield return child;foreach(var nested in Find(child))yield return nested;}}
}
}
