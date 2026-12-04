using System;
using System.IO;
using System.Linq;
namespace FlyWireArena {
internal static class PickupChecks {
    static void Check(bool ok,string why){if(!ok)throw new Exception("Pickup check: "+why);}
    static void Stand(Body b,Pickup p){b.X=p.X;b.Y=p.Y;b.Z=p.Z;}
    static string Pack(object o){return Files.Json().Serialize(o);}
    internal static void Run(Graph g){
        foreach(var map in new[]{ArenaMap.Trenches,ArenaMap.SmallCity,ArenaMap.Chamber}){
            var cfg=map==ArenaMap.Chamber?new Settings{Mode=ArenaMode.Combat}:CityChecks.Defaults();cfg.Map=map;
            var start=new World(g,cfg);
            Check(start.Bodies.All(f=>f.Spent)&&start.Sites.Length==5&&start.Sites.All(p=>p.State==PickupState.Available&&start.Bodies.All(f=>!start.CanReachPickup(f,p,World.GrabRange))),"initial items on "+map);
            Check(start.Sites.All(p=>Math.Abs(start.Support(p.X,p.Y)-p.Z)<.001),"terrain alignment");
        }
        var c=CityChecks.Defaults();c.Map=ArenaMap.Trenches;var w=new World(g,c);var one=w.Bodies[0];var two=w.Bodies[6];
        var r=w.Central;int site=w.Sites.Length-1;Stand(one,r);Stand(two,r);
        one.Z+=5;Check(!w.Claim(0,site,r.Instance),"overhead claim rejected");
        one.Z=r.Z-.5;Check(!w.Claim(0,site,r.Instance),"through-floor claim rejected");
        one.Z=r.Z+.45;one.Flight=FlightState.Airborne;
        one.ClaimIntent=two.ClaimIntent=r.Instance;one.SeenPickup=two.SeenPickup=site;
        string ledger=Pack(w.Book);w.ResolveClaims();w.ValidateEquipment();
        Check(r.Owner==0&&!two.Has(ToolKind.RPG)&&one.RpgLoaded==1&&Pack(w.Book)==ledger,"race transfers once without reward");
        EquipmentChecks.Take(w,0,0);var first=w.Sites[0];int due=first.Due;
        Check(w.RequestSwitch(one,ToolKind.Rifle),"holster");w.Frame=one.FinishAt;w.FinishAction(one);
        w.Frame=due-1;w.AdvanceSites();Check(first.State==PickupState.Cooldown,"rifle timer");
        Stand(two,first);w.Frame++;w.AdvanceSites();w.AdvanceSites();Check(first.State==PickupState.Waiting&&first.Instance==0,"blocked rifle one pending");
        two.X=0;two.Y=0;two.Z=r.Z;w.AdvanceSites();int replacement=first.Instance;w.AdvanceSites();
        Stand(one,first);Check(replacement>0&&replacement==first.Instance&&!w.Claim(0,0,replacement)&&one.RifleLoaded==c.RifleMagazine,"no duplicate refill");
        w.Frame+=3000;w.AdvanceSites();w.ValidateEquipment();Check(r.Owner==0&&r.Due==0,"holstered launcher retains slot");
        var policy=PolicyFile.From(w);policy.Version=World.PriorPolicy;string inventory=Pack(w.Sites)+Pack(one),events=Pack(w.Book.Events);
        policy.Apply(w,false);Check(inventory==Pack(w.Sites)+Pack(one)&&events==Pack(w.Book.Events),"legacy policy import preserves map");
        Check(w.RequestSwitch(one,ToolKind.RPG),"draw launcher");w.Frame=one.FinishAt;w.FinishAction(one);
        one.RpgLoaded=0;Check(w.RequestReload(one),"empty magazine keeps weapon");w.AdvanceSites();Check(r.Owner==0,"reload retains owner");
        w.Frame=one.FinishAt;w.FinishAction(one);one.RpgStock=0;one.X=-2;one.Y=0;one.Z=two.Z=r.Z+3;two.X=2;two.Y=0;
        var hits=new int[12];var damage=new double[12];var gain=new double[12];
        Check(w.FireTool(0,6,damage,hits,gain),"final shot");int deadline=r.Due;int shotLife=w.Shots.Last().Life;
        Check(deadline==w.Frame+2250&&one.RpgId==0&&w.Shots.Last().Kind==ToolKind.RPG,"projectile committed and timer armed");
        w.KnockOut(0);w.KnockOut(0);w.ValidateEquipment();
        Check(one.Spent&&first.Instance==replacement&&r.Due==deadline&&w.Shots.Last().Life==shotLife,"death creates no drops or second timer");
        w.RememberCenters();for(int k=0;k<65;k++){w.Frame++;w.AdvanceShots(damage,hits,gain);}
        Check(hits[6]==1,"old projectile resolves once");w.Frame=one.ReturnFrame;w.AdvanceRespawns();Check(!one.Out&&one.Spent,"unarmed return");
        Stand(two,r);w.Frame=deadline-1;w.AdvanceSites();string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".fwa");
        try{
            w.Save(file);var copy=World.Load(g,file);Check(copy.Central.Due-copy.Frame==1&&Pack(copy.Sites)==Pack(w.Sites),"remaining time preserved");
            copy.Frame++;copy.AdvanceSites();copy.AdvanceSites();Check(copy.Central.State==PickupState.Waiting,"blocked central replacement");
            copy.Save(file);copy=World.Load(g,file);copy.Bodies[6].X+=5;copy.AdvanceSites();int id=copy.Central.Instance;copy.AdvanceSites();copy.ValidateEquipment();
            Check(id>0&&id==copy.Central.Instance,"one central replacement after blocked save");
            copy.Bodies[3].RpgId=id;bool rejected=false;try{copy.ValidateEquipment();}catch(InvalidDataException){rejected=true;}Check(rejected,"duplicate rejected");
            // Write the old pre-registry layout, including two stocked launchers and a learned coefficient.
            var legacy=new World(g,c);legacy.Brains[2].Gain[3]=.37;legacy.Book.Flies[2].Policy.Weights[3]=.74;
            legacy.Book.Version=World.PriorPolicy;legacy.Bodies[2].RpgLoaded=legacy.Bodies[5].RpgLoaded=1;
            using(var stream=File.Create(file))using(var zip=new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Compress))using(var wr=new BinaryWriter(zip)){
                wr.Write("FWA-CHECKPOINT-6");wr.Write(g.Hash);wr.Write(Pack(c));wr.Write(legacy.Frame);wr.Write(false);wr.Write("");
                wr.Write(Pack(legacy.Bodies));wr.Write(Pack(legacy.Events));wr.Write(Pack(legacy.Control));wr.Write(0);wr.Write(false);
                wr.Write(Pack(legacy.Roster));wr.Write(Pack(legacy.Changes));wr.Write(legacy.MatchResetPolicy);
                wr.Write(legacy.MatchId);wr.Write(0);wr.Write(Pack(legacy.Shots));wr.Write(Pack(legacy.Book));foreach(var brain in legacy.Brains)brain.Save(wr);
            }
            string original=Files.Hash(file);copy=World.Load(g,file);
            Check(copy.MigratedEquipment&&copy.Bodies.All(f=>f.Spent)&&copy.Central.State==PickupState.Available&&
                copy.Roster[2].Id==legacy.Roster[2].Id&&copy.Brains[2].Gain[3]==.37&&copy.Book.Flies[2].Policy.Weights[3]==.74&&Files.Hash(file)==original,"legacy multi-launcher save retains identity and learning");
        }finally{if(File.Exists(file))File.Delete(file);}
        var geo=new World(g,CityChecks.Defaults());var lot=City.Lots[0];var fly=geo.Bodies[0];var ground=new Pickup{X=lot.Left-.1,Y=0,Z=0};
        fly.X=lot.Right+.1;fly.Y=0;fly.Z=0;Check(!geo.CanReachPickup(fly,ground,9),"solid occludes pickup sensor");
        var bite=new World(g,CityChecks.Defaults());var a=bite.Bodies[0];var b=bite.Bodies[6];
        a.X=b.X=0;a.Y=b.Y=0;a.Z=4;b.Z=7;
        foreach(var actor in new[]{a,b}){actor.Flight=FlightState.Airborne;actor.AltitudeGoal=actor.Z;actor.NextFlight=int.MaxValue;}
        a.NextDecision=int.MaxValue;a.Action="Engage";bite.Brains[0].Signal[4]=.6;bite.Step();Check(a.EmptyContacts==0,"vertical range excludes bite");
        b.Z=a.Z;b.X=a.X+1.8;a.Action="Engage";bite.Brains[0].Signal[4]=.6;bite.Step();int count=a.EmptyContacts;
        bite.Step();Check(count==1&&a.EmptyContacts==count&&b.Damage>0,"airborne bite once per cooldown");
        using(var session=new Session(g,c)){
            session.PauseAtBoundary();session.Reset(c,false,true,true);EquipmentChecks.Take(session.World,0,0);
            var state=Pack(session.World.Sites);int frame=session.World.Frame;
            System.Threading.Thread.Sleep(65);Check(session.World.Frame==frame&&state==Pack(session.World.Sites),"pause freezes pending return");
            session.ChangeMap(ArenaMap.SmallCity);Check(session.World.Sites[0].Due==frame+1000&&session.World.Bodies[0].RifleId!=0,"transfer preserves source timer and owner");
            for(int n=0;n<3;n++){
                session.World.KnockOut(0);session.World.Frame=session.World.Bodies[0].ReturnFrame;session.World.AdvanceRespawns();session.World.ValidateEquipment();
                Check(session.World.Bodies[0].Spent&&session.World.Sites[0].Due==frame+1000,"repeated lives never duplicate rifle timer");
            }
        }
        Files.JsonFile(Files.PathOf("validation/pickup-checks.json"),new{rules="pickups-v1",maps=3,race=true,global_limit=true,obstruction=true,flight=true,timers=true,exhaustion=true,respawn=true,policy=true,checkpoint=true});
    }
}
}
