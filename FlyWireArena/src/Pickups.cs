using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace FlyWireArena {
public sealed partial class Settings {
    [Category("Map pickups"),Description("Number of active rifle locations, 0 to 4.")] public int RifleLocations {get;set;}
    [Category("Map pickups")] public double RifleReturnSeconds {get;set;}
    [Category("Map pickups")] public double RpgReturnSeconds {get;set;}
}
public enum PickupState {Waiting,Available,Carried,Cooldown}
public sealed class Pickup {
    public ToolKind Kind;
    public PickupState State;
    public int Instance,Owner=-1,Due;
    public double X,Y,Z;
    internal V3 Grip {get{return new V3(X,Y,Z+.32);}}
    internal Pickup Copy(){return (Pickup)MemberwiseClone();}
    internal string Status(int frame){
        if(State==PickupState.Carried)return "Carried by Fly "+(Owner+1);
        if(State==PickupState.Available)return "Available";
        return Due>frame?"Returns in "+Math.Ceiling((Due-frame)*World.Dt)+" s":"Waiting for space";
    }
}
public sealed partial class Body {
    public int RifleId,RpgId,RifleSource=-1,SeenPickup=-1,SeenInstance,ClaimIntent,Collections,BiteAt=-10000;
    public bool Has(ToolKind kind){return kind==ToolKind.Rifle?RifleId!=0:RpgId!=0;}
}
internal sealed partial class World {
    public Pickup[] Sites;
    public int LastInstance;
    public bool MigratedEquipment;
    internal Pickup Central {get{return Sites[Sites.Length-1];}}
    internal const double GrabRange=1.65;
    internal void PlaceSites(bool fresh){
        if(fresh)Sites=new Pickup[Config.RifleLocations+1];
        for(int k=0;k<Sites.Length;k++){
            bool heavy=k==Sites.Length-1;
            var site=fresh?(Sites[k]=new Pickup{Kind=heavy?ToolKind.RPG:ToolKind.Rifle}):Sites[k];
            double side=k%2==0?-1:1;
            site.X=heavy?0:side*(IsCity||IsTrench?20:1.8);
            site.Y=heavy?0:(k<2?1:-1)*side*(IsCity?4.5:IsTrench?2.8:1.7);
            site.Z=Support(site.X,site.Y);
        }
        AdvanceSites();
    }
    bool ClearSite(Pickup p){
        if(!InBounds(p.X,p.Y)||(IsTrench&&!Trench.Valid(p.X,p.Y))||(IsCity&&!City.Valid(p.X,p.Y)))return false;
        foreach(var b in Bodies)if(!b.Out&&Length(Minus(Center(b),p.Grip))<=GrabRange+.02)return false;
        return true;
    }
    internal void AdvanceSites(){
        foreach(var p in Sites){
            if(p.State==PickupState.Available||p.State==PickupState.Carried||Frame<p.Due)continue;
            p.State=PickupState.Waiting;
            if(ClearSite(p)){p.State=PickupState.Available;p.Instance=++LastInstance;p.Due=0;}
        }
    }
    void StartReturn(Pickup p){
        p.Owner=-1;p.Instance=0;p.State=PickupState.Cooldown;
        p.Due=Frame+Steps(p.Kind==ToolKind.Rifle?Config.RifleReturnSeconds:Config.RpgReturnSeconds);
    }
    internal void RemoveTool(int i,ToolKind kind){
        var b=Bodies[i];
        if(kind==ToolKind.RPG){
            if(Central.State==PickupState.Carried&&Central.Owner==i)StartReturn(Central);
            b.RpgId=b.RpgLoaded=b.RpgStock=0;
        }else{b.RifleId=b.RifleLoaded=b.RifleStock=0;b.RifleSource=-1;}
    }
    internal bool CanReachPickup(Body b,Pickup p,double distance){
        var delta=Minus(p.Grip,Center(b));
        return Length(delta)<=distance&&b.Z+.035>=Support(b.X,b.Y)&&Obstruction(Center(b),p.Grip)>=1;
    }
    void SeePickups(Body b){
        b.SeenPickup=-1;b.SeenInstance=b.ClaimIntent=0;double best=9;
        for(int k=0;k<Sites.Length;k++){
            var p=Sites[k];
            if(p.State!=PickupState.Available||b.Has(p.Kind)||!CanReachPickup(b,p,best))continue;
            b.SeenPickup=k;b.SeenInstance=p.Instance;best=Length(Minus(p.Grip,Center(b)));
        }
        if(b.SeenPickup<0)return;
        var seen=Sites[b.SeenPickup];double side=Math.Sin(Math.Atan2(seen.Y-b.Y,seen.X-b.X)-b.Angle);
        double strength=.09*(1-best/10);
        b.Cue[0]=Clamp(b.Cue[0]+strength*(1+side));b.Cue[1]=Clamp(b.Cue[1]+strength*(1-side));
    }
    void PursuePickup(int i){
        var b=Bodies[i];if(b.SeenPickup<0||b.Out||b.Handling==ToolState.Switching||b.Handling==ToolState.Reloading||b.Handling==ToolState.Firing||Frame-b.BiteAt<7)return;
        var s=Brains[i].Signal;
        if(b.Target>=0&&b.Spent&&Dist(b,Bodies[b.Target])<=Config.Reach&&s[4]>.025)return;
        double drive=(s[0]+s[1]+.3*(s[2]+s[3]))*(.8+.4*Approach(s,Brains[i].Gain,Config));
        if(drive<.025||(!b.Spent&&(b.Target>=0||drive<.09)))return;
        var p=Sites[b.SeenPickup];double heading=Math.Atan2(p.Y-b.Y,p.X-b.X);
        b.ClaimIntent=p.Instance;b.Action="Collect "+p.Kind;
        b.Angle+=Clamp(City.Wrap(heading-b.Angle),-.22,.22);
        b.Speed=Config.WalkSpeed*Config.MovementScale*Clamp(drive*3)*Math.Max(0,Math.Cos(heading-b.Angle));
        if(City.Distance(Center(b),p.Grip)<1){b.Speed=0;}
        if(b.Flight!=FlightState.Grounded)b.Flight=FlightState.Landing;
        b.NextFlight=Math.Max(b.NextFlight,Frame+12);
    }
    internal bool Claim(int i,int site,int instance){
        if(site<0||site>=Sites.Length)return false;
        var p=Sites[site];var b=Bodies[i];
        if(b.Out||p.State!=PickupState.Available||p.Instance!=instance||b.Has(p.Kind)||
           !(b.Handling==ToolState.Ready||b.Handling==ToolState.Empty)||Frame-b.BiteAt<7||!CanReachPickup(b,p,GrabRange))return false;
        bool empty=b.Spent;
        if(p.Kind==ToolKind.RPG){
            b.RpgId=p.Instance;b.RpgReady=Frame;b.RpgLoaded=Config.RpgMagazine;b.RpgStock=Config.RpgReserve;
            p.Owner=i;p.State=PickupState.Carried;
        }else{
            b.RifleId=p.Instance;b.RifleReady=Frame;b.RifleSource=site;b.RifleLoaded=Config.RifleMagazine;b.RifleStock=Config.RifleReserve;StartReturn(p);
        }
        if(empty){b.Weapon=b.SwitchTo=p.Kind;b.Handling=ToolState.Ready;}
        b.ClaimIntent=0;b.Collections++;b.NextIntent=Frame+8;b.AcceptedAt=Frame;b.LastAcceptance="Collected "+p.Kind;Log(i,-1,b.LastAcceptance);
        return true;
    }
    internal void ResolveClaims(){
        for(int i=0;i<Bodies.Length;i++){var b=Bodies[i];if(b.ClaimIntent!=0)Claim(i,b.SeenPickup,b.ClaimIntent);}
    }
    internal void CheckLauncher(){
        int count=Central.State==PickupState.Available?1:0;
        for(int i=0;i<Bodies.Length;i++)if(Bodies[i].RpgId!=0){
            count++;if(Central.Owner!=i||Central.Instance!=Bodies[i].RpgId||Central.State!=PickupState.Carried)
                throw new InvalidDataException("RPG ownership mismatch.");
        }
        if(count!=((Central.State==PickupState.Available||Central.State==PickupState.Carried)?1:0))
            throw new InvalidDataException("Invalid number of launchers.");
    }
    internal void ValidateEquipment(){
        if(Sites==null||Sites.Length!=Config.RifleLocations+1||Central==null||Central.Kind!=ToolKind.RPG)throw new InvalidDataException("Invalid central pickup.");
        CheckLauncher();var ids=new HashSet<int>();
        for(int k=0;k<Sites.Length;k++){
            var p=Sites[k];
            if(p==null||p.Kind!=(k==Sites.Length-1?ToolKind.RPG:ToolKind.Rifle)||!Enum.IsDefined(typeof(PickupState),p.State)||
                !InBounds(p.X,p.Y)||Math.Abs(p.Z-Support(p.X,p.Y))>.001||double.IsNaN(p.Z)||
                (p.Kind==ToolKind.RPG&&(p.X!=0||p.Y!=0)))throw new InvalidDataException("Invalid pickup site.");
            if(p.State==PickupState.Carried){
                if(p!=Central||p.Owner<0||p.Owner>=Bodies.Length||Bodies[p.Owner].RpgId!=p.Instance||p.Instance<=0)throw new InvalidDataException("RPG owner mismatch.");
            }else if(p.Owner!=-1||(p.State==PickupState.Available?(p.Instance<=0||p.Instance>LastInstance||!ids.Add(p.Instance)):p.Instance!=0))
                throw new InvalidDataException("Invalid ground weapon.");
        }
        for(int i=0;i<Bodies.Length;i++){
            var b=Bodies[i];if(b.RpgId!=0&&(Central.State!=PickupState.Carried||Central.Owner!=i))throw new InvalidDataException("Duplicate RPG.");
            foreach(var kind in new[]{ToolKind.Rifle,ToolKind.RPG}){
                bool rifle=kind==ToolKind.Rifle;int id=rifle?b.RifleId:b.RpgId,loaded=rifle?b.RifleLoaded:b.RpgLoaded,stock=rifle?b.RifleStock:b.RpgStock;
                if(loaded<0||stock<0||(id==0)!=(loaded+stock==0)||id<0||id>LastInstance||(id!=0&&(b.Out||!ids.Add(id)))||
                    (rifle&&id!=0&&(b.RifleSource<0||b.RifleSource>=Sites.Length-1)))throw new InvalidDataException("Invalid carried equipment.");
            }
        }
    }
}
}
