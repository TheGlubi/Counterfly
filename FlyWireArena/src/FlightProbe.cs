using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace FlyWireArena {
internal sealed class FlightProbe {
    readonly Session session;readonly ArenaMap map;readonly string suffix;
    readonly Stopwatch clock=new Stopwatch();bool started,closeShot,airShot,small,extraShot;
    double maxAltitude;int maxOnPoint;readonly System.Collections.Generic.List<string> motion=new System.Collections.Generic.List<string>();
    public FlightProbe(Session session,ArenaMap map){this.session=session;this.map=map;suffix=map==ArenaMap.Trenches?"trench":"city";}
    void Shot(Desk d,string name){
        if(d.WindowState==FormWindowState.Minimized)d.WindowState=FormWindowState.Normal;
        d.PerformLayout();d.RefreshChrome();
        using(var img=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){
            d.Controls[0].DrawToBitmap(img,new Rectangle(Point.Empty,d.ClientSize));img.Save(Files.PathOf("validation/flight-"+suffix+"-"+name+".png"));
        }
    }
    public void Cycle(Desk d){
        try{
            if(!started){
                started=true;session.PauseAtBoundary();var config=CityChecks.Defaults();config.Map=map;config.CitySeconds=55;config.Seed=784;
                session.Reset(config,false,true,true);d.Text="FlyWire Arena · Flight observation";d.ClientSize=new Size(1324,750);d.PerformLayout();
                d.Arena.Home();d.Arena.Orbit(.22,-.18);Shot(d,"terrain");d.Arena.Timing.Start();clock.Start();session.Paused=false;return;
            }
            var s=session.Latest;maxOnPoint=Math.Max(maxOnPoint,s.Control.InsideA+s.Control.InsideB);
            maxAltitude=Math.Max(maxAltitude,s.Bodies.Max(b=>b.Z-b.LocalGround));
            if(s.Time>11&&!closeShot){
                int held=Array.FindIndex(s.Bodies,b=>!b.Out&&b.Weapon==ToolKind.RPG&&b.Z-b.LocalGround>1.5);
                if(held>=0){closeShot=true;d.SelectFly(held);d.Arena.Recenter();d.Arena.Orbit(-1.65,-.14);d.Arena.ZoomView(1.38);Shot(d,"equipment");d.Arena.Recenter();}
            }
            int airborne=Array.FindIndex(s.Bodies,b=>b.Flight==FlightState.Airborne&&b.Z-b.LocalGround>2.2);
            if(!airShot&&airborne>=0){airShot=true;d.SelectFly(airborne);d.Arena.Recenter();d.Arena.Orbit(.65,.08);Shot(d,"airborne");}
            if(!extraShot&&s.Time>24){
                int flying=Array.FindIndex(s.Bodies,b=>!b.Out&&b.Flight==FlightState.Airborne&&b.Z-b.LocalGround>3.2);
                if(flying>=0){extraShot=true;d.SelectFly(flying);d.Arena.Recenter();d.Arena.Orbit(.42,.12);Shot(d,"airborne");}
            }
            if(airShot&&motion.Count<6&&s.Time>2+motion.Count*.35){
                var b=s.Bodies[d.Arena.Selected];motion.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0:F2},{1:F2},{2:F2},{3:F2},{4},{5}",s.Time,b.X,b.Y,b.Z,b.Flight,b.Handling));
            }
            if(!small&&s.Time>10){small=true;d.Size=new Size(920,620);d.ShowFlyControls();Shot(d,"small");d.SetDrawer(0);d.ClientSize=new Size(1324,750);d.PerformLayout();d.Arena.Home();Shot(d,"hud");d.Arena.Recenter();}
            if(s.Result=="")return;clock.Stop();session.PauseAtBoundary();
            var stats=new{map=map.ToString(),seed=s.Config.Seed,seconds=s.Time,wall_seconds=clock.Elapsed.TotalSeconds,achieved=s.Time/clock.Elapsed.TotalSeconds,
                graphics=d.Arena.RenderQuality,frames=d.Arena.Timing.Report(),max_altitude=maxAltitude,max_point_occupants=maxOnPoint,
                trace=motion,autonomous=true,participants=s.Bodies.Length,counters=s.Bodies.Select((b,i)=>new{fly=i+1,b.Takeoffs,b.Landings,b.RifleShots,b.RpgShots,b.Reloads,b.Switches,b.GroundShots,b.AirShots,b.AirRifleShots,b.AirRpgShots,b.EmptyContacts,b.Knockouts,b.Respawns}),s.Result};
            Files.JsonFile(Files.PathOf("validation/flight-"+suffix+"-match.json"),stats);
            if(!closeShot||!airShot||s.Bodies.Sum(b=>b.RpgShots)==0||s.Bodies.Sum(b=>b.RifleShots)==0||s.Bodies.Sum(b=>b.Landings)==0||s.Bodies.Sum(b=>b.GroundShots)==0||s.Bodies.Sum(b=>b.AirShots)==0)throw new Exception("Autonomous flight or equipment coverage incomplete");
            d.Close();
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/flight-"+suffix+"-error.txt"),e.ToString());Environment.ExitCode=1;d.Close();}
    }
}
}
