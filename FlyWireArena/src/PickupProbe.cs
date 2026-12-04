using System;
using System.Drawing;
using System.IO;
using System.Linq;
namespace FlyWireArena {
internal sealed class PickupProbe {
    readonly Session session;readonly ArenaMap map;bool started,bite,carrier;
    public PickupProbe(Session s,ArenaMap m){session=s;map=m;}
    void Capture(Desk d,string name){
        d.RefreshChrome();d.Refresh();
        using(var bmp=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){
            d.Controls[0].DrawToBitmap(bmp,new Rectangle(Point.Empty,d.ClientSize));bmp.Save(Files.PathOf("validation/pickup-"+map+"-"+name+".png"));
        }
    }
    public void Cycle(Desk d){
        try{
            if(!started){
                started=true;session.PauseAtBoundary();var c=CityChecks.Defaults();c.Map=map;c.Seed=784;c.CitySeconds=50;
                session.Reset(c,false,true,true);session.PauseAtBoundary();d.ClientSize=new Size(1320,790);d.Arena.Home();
                d.Arena.Orbit(.24,.36);d.Arena.ZoomView(1.22);Capture(d,"opening");return;
            }
            for(int tick=0;tick<20&&!session.World.Ended;tick++){
                session.StepOnce();var w=session.World;w.ValidateEquipment();
                int biting=Array.FindIndex(w.Bodies,b=>b.BiteAt==w.Frame-1);
                if(!bite&&biting>=0){bite=true;d.SelectFly(biting);d.Arena.Recenter();Capture(d,"bite");}
                if(!carrier&&w.Central.State==PickupState.Carried){carrier=true;d.SelectFly(w.Central.Owner);d.Arena.Recenter();Capture(d,"carrier");}
            }
            if(!session.World.Ended)return;
            var world=session.World;
            Files.JsonFile(Files.PathOf("validation/pickup-"+map+".json"),new{map=map.ToString(),seed=world.Config.Seed,seconds=world.Sim,
                flies=world.Bodies.Length,collections=world.Bodies.Sum(b=>b.Collections),bites=world.Bodies.Sum(b=>b.EmptyContacts),
                rifleShots=world.Bodies.Sum(b=>b.RifleShots),rpgShots=world.Bodies.Sum(b=>b.RpgShots),carrier,bite,world.Result,
                scoreA=world.Control.Score(0,world.Config),scoreB=world.Control.Score(1,world.Config),updates=world.Book.Flies.Sum(f=>f.Policy.Updates)});
            d.Close();
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/pickup-"+map+"-error.txt"),e.ToString());Environment.ExitCode=1;d.Close();}
    }
}
}
