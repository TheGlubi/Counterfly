using System;
using System.ComponentModel;
namespace FlyWireArena {
public enum FlightState { Grounded,TakingOff,Airborne,Landing,KnockedOut }
public enum ToolKind { Rifle,RPG }
public enum ToolState { Ready,Firing,Reloading,Switching,Empty }
public sealed partial class Settings {
    [Category("Equipment")] public int RifleMagazine {get;set;}
    [Category("Equipment")] public int RifleReserve {get;set;}
    [Category("Equipment")] public int RpgMagazine {get;set;}
    [Category("Equipment")] public int RpgReserve {get;set;}
    [Category("Equipment")] public double RifleInterval {get;set;}
    [Category("Equipment")] public double RifleReload {get;set;}
    [Category("Equipment")] public double RpgReload {get;set;}
    [Category("Equipment")] public double SwitchSeconds {get;set;}
    [Category("Equipment")] public double RifleDamage {get;set;}
    [Category("Equipment")] public double RpgDamage {get;set;}
    [Category("Equipment")] public double SplashRadius {get;set;}
    [Category("Flight")] public double TrenchCeiling {get;set;}
    [Category("Flight")] public double CityCeiling {get;set;}
    [Category("Flight")] public double ChamberCeiling {get;set;}
    void EquipmentDefaults(){
        RoundDefaults();RifleLocations=4;RifleReturnSeconds=20;RpgReturnSeconds=45;
        RifleMagazine=8;RifleReserve=24;RpgMagazine=1;RpgReserve=2;
        RifleInterval=.9;RifleReload=3;RpgReload=2.6;SwitchSeconds=.75;
        RifleDamage=34;RpgDamage=60;SplashRadius=3.6;
        TrenchCeiling=13;CityCeiling=16;ChamberCeiling=9;
    }
    void CheckEquipment(){
        Bound(RifleLocations,0,4,"Rifle locations");Bound(RifleReturnSeconds,.02,600,"Rifle return");Bound(RpgReturnSeconds,.02,600,"RPG return");
        Bound(RifleMagazine,1,64,"Rifle capacity");Bound(RpgMagazine,1,8,"RPG capacity");
        Bound(RifleReserve,0,256,"Rifle reserve");Bound(RpgReserve,0,32,"RPG reserve");
        Bound(RifleInterval,.2,15,"Shot interval");Bound(RifleReload,.2,30,"Rifle reload");
        Bound(RpgReload,.2,30,"RPG reload");Bound(SwitchSeconds,.1,10,"Switch time");
        Bound(RifleDamage,1,50,"Rifle damage");Bound(RpgDamage,1,75,"RPG damage");Bound(SplashRadius,.5,6,"Effect radius");
        foreach(double c in new[]{TrenchCeiling,CityCeiling,ChamberCeiling})Bound(c,6,30,"Flight ceiling");
    }
}
public sealed partial class Body {
    public FlightState Flight;
    public ToolKind Weapon,SwitchTo;
    public ToolState Handling;
    public int RifleLoaded,RifleStock,RpgLoaded,RpgStock,RifleReady,RpgReady,FinishAt,NextIntent,NextFlight;
    public int Takeoffs,Landings,RifleShots,RpgShots,AirShots,GroundShots,AirRifleShots,AirRpgShots,Reloads,Switches,EmptyContacts;
    public int RpgScoringShots;
    public double AltitudeGoal,VerticalSpeed,LocalGround,ObstacleCue,LiftIntent,FireIntent,ReloadIntent,ChoiceIntent;
    public int AcceptedAt;
    public string LastAcceptance="Entered arena";
    internal int Loaded {get{return Weapon==ToolKind.Rifle?RifleLoaded:RpgLoaded;}}
    internal int Stock {get{return Weapon==ToolKind.Rifle?RifleStock:RpgStock;}}
    internal bool Spent {get{return RifleLoaded+RifleStock+RpgLoaded+RpgStock==0;}}
}
internal sealed partial class World {
    static readonly Lot[] NoLots=new Lot[0];
    Lot[] Structures {get{return IsCity?City.Lots:IsTrench?Trench.Solids:NoLots;}}
    internal double Ceiling {get{return IsCounter?Config.RoundMap.FlightCeiling:IsCity?Config.CityCeiling:IsTrench?Config.TrenchCeiling:Config.ChamberCeiling;}}
    internal bool IsDust {get{return Config.Map==ArenaMap.Dust2;}}
    internal double Ground(double x,double y,double z,double pad=0){return IsDust?DustMap.Data.Floor(x,y,z):Support(x,y,pad);}
    internal double Support(double x,double y,double pad=0){
        double h=IsTrench?Landscape.Height(x,y):0;
        foreach(var lot in Structures)if(lot.Height>h&&lot.Contains(x,y,pad))h=lot.Height;
        if(IsTrench)foreach(var lot in Trench.Details)if(lot.Height>h&&lot.Contains(x,y,pad))h=lot.Height;
        return h;
    }
    internal bool InBounds(double x,double y){
        if(IsTrench||IsCity)return Math.Abs(x)<=(IsTrench?Trench.HalfX:City.HalfX)-City.BodyRadius&&Math.Abs(y)<=(IsTrench?Trench.HalfY:City.HalfY)-City.BodyRadius;
        return x*x+y*y<=(Radius-1)*(Radius-1);
    }
    internal void Move3D(Body b,double dx,double dy){
        if(IsDust){DustMap.Data.Move(b,dx,dy);return;}
        double old=b.Z;
        for(int axis=0;axis<2;axis++){
            double x=b.X+(axis==0?dx:0),y=b.Y+(axis==1?dy:0);
            if(!InBounds(x,y))continue;
            double floor=Support(x,y,City.BodyRadius);
            bool ground=b.Flight==FlightState.Grounded;
            if(floor>b.Z+(ground?.16:.00001))continue;
            b.X=x;b.Y=y;
            if(ground){
                if(b.Z-floor>.23){b.Flight=FlightState.Landing;b.AltitudeGoal=floor;}
                else b.Z=floor;
            }
        }
        if(b.Flight!=FlightState.Grounded)b.Z=Math.Max(b.Z,Math.Min(old,Support(b.X,b.Y,City.BodyRadius)));
    }
    internal void ObserveMovement(Body b){
        b.LocalGround=Ground(b.X,b.Y,b.Z,City.BodyRadius);
        double x=b.X+Math.Cos(b.Angle)*1.5,y=b.Y+Math.Sin(b.Angle)*1.5;
        b.ObstacleCue=IsDust?(DustMap.Data.Fits(x,y,b.Z)?0:1):InBounds(x,y)?Clamp((Support(x,y,City.BodyRadius)-b.Z)/2):1;
        // Small proprioceptive drives share existing sensory populations.
        b.Cue[0]=Clamp(b.Cue[0]+.024*b.ObstacleCue);
        b.Cue[1]=Clamp(b.Cue[1]+.018*Clamp((b.Z-b.LocalGround)/4));
        double capacity=b.Weapon==ToolKind.Rifle?Config.RifleMagazine:Config.RpgMagazine;
        bool ready=b.Has(b.Weapon)&&b.Handling==ToolState.Ready && Frame>=(b.Weapon==ToolKind.Rifle?b.RifleReady:b.RpgReady);
        b.Cue[2]=Clamp(b.Cue[2]+.010*b.Loaded/capacity+(ready?.006:0));
        b.Cue[3]=Clamp(b.Cue[3]+(b.Stock>0&&b.Loaded==0?.030:0));
    }
    internal void FlyStep(int i){
        var b=Bodies[i];var brain=Brains[i];var s=brain.Signal;
        b.LiftIntent=s[0]+s[1]+.35*s[2]+.6*b.ObstacleCue;
        double floor=Ground(b.X,b.Y,b.Z,City.BodyRadius);
        bool nearGoal=IsControl&&b.X*b.X+b.Y*b.Y<City.PointRadius*City.PointRadius;
        if(Frame>=b.NextFlight){
            b.NextFlight=Frame+25;
            if(b.Flight==FlightState.Grounded&&s[0]+s[1]+s[2]>.045&&b.LiftIntent>.08&&brain.Random01()<(nearGoal?.055:.56)){
                b.Flight=FlightState.TakingOff;b.Takeoffs++;b.NextFlight=Frame+75;
                b.AltitudeGoal=Clamp(floor+1.8+5.4*brain.Random01()+1.5*s[2],floor,Ceiling);
            }else if(b.Flight==FlightState.Airborne){
                if((nearGoal||b.Action=="Rest"||brain.Random01()<.18)&&s[0]+s[1]+s[4]>.04){
                    b.Flight=FlightState.Landing;
                }else{
                    b.AltitudeGoal=Clamp(b.AltitudeGoal+2.6*(brain.Random01()-.5)+2*b.ObstacleCue+1.8*(s[2]-s[3]),floor+.5,Ceiling);
                }
            }
        }
        double crossing=IsDust&&IsCounter?Round.Flies[i].Route.Crossing:0;
        if(crossing>0&&b.Flight!=FlightState.Grounded&&b.Action!="Landing"){
            b.Flight=b.Flight==FlightState.Landing?FlightState.Airborne:b.Flight;
            b.AltitudeGoal=Clamp(Math.Max(b.AltitudeGoal,crossing),floor,Ceiling);
        }
        if(b.Flight==FlightState.Grounded){b.VerticalSpeed=0;b.Z=floor;return;}
        double wanted=b.Flight==FlightState.Landing?floor:Clamp(b.AltitudeGoal,floor+.35,Ceiling);
        double diff=wanted-b.Z;
        double vz=Clamp(diff*2.5,-2.8,3.2);b.VerticalSpeed+=Clamp(vz-b.VerticalSpeed,-.20,.20);
        double nextZ=Clamp(b.Z+b.VerticalSpeed*Dt,floor,Ceiling);
        if(!IsDust||DustMap.Data.Fits(b.X,b.Y,nextZ))b.Z=nextZ;
        else{
            b.VerticalSpeed=0;
            if(IsCounter&&b.Flight==FlightState.Landing&&!DustMap.Data.CanLandHere(b)){
                b.Flight=FlightState.Airborne;b.AltitudeGoal=b.Z;b.NextFlight=Frame+25;
            }else b.Flight=FlightState.Landing;
        }
        if(b.Flight==FlightState.TakingOff&&b.Z-floor>.48)b.Flight=FlightState.Airborne;
        if(b.Flight==FlightState.Landing&&b.Z-floor<.055){
            b.Flight=FlightState.Grounded;b.Z=floor;b.VerticalSpeed=0;b.Landings++;b.NextFlight=Frame+42;
        }
    }
}
}
