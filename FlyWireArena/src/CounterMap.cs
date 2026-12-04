using System;
using System.IO;
using System.Linq;
using System.ComponentModel;
namespace FlyWireArena {
public sealed class RoundRegion {
    public double X,Y,Z,Radius,HalfX,HalfY,Low,High;
    internal bool Inside(Body b){double x=X-b.X,y=Y-b.Y;return HalfX>0?Math.Abs(x)<=HalfX&&Math.Abs(y)<=HalfY:x*x+y*y<=Radius*Radius;}
}
public sealed class CounterMap {
    public string Schema,Name,Geometry,SourceSHA256,AssetSHA256;
    public RoundRegion[] AttackerSpawns,DefenderSpawns,BuyRegions,ObjectiveRegions;
    public double FlightCeiling;
    public const string Metadata="maps/counterfly.json";
    internal ArenaMap Arena {get{ArenaMap value;if(!Enum.TryParse(Geometry,false,out value)||!Enum.IsDefined(typeof(ArenaMap),value))throw new InvalidDataException("Missing supported geometry adapter.");return value;}}
    internal string Validate(){
        if(Schema!="counterfly-map-1"||string.IsNullOrWhiteSpace(Name))return "Missing map schema or name.";
        var map=Arena;
        if(map==ArenaMap.Dust2&&(!File.Exists(Files.PathOf("maps/de_dust2_cs2.arena"))||AssetSHA256!=DustMap.Digest))return "Missing or mismatched de_dust2_cs2.arena";
        if(AttackerSpawns==null||DefenderSpawns==null||AttackerSpawns.Length!=5||DefenderSpawns.Length!=5)return "Each side needs five spawn positions.";
        if(BuyRegions==null||BuyRegions.Length!=2||ObjectiveRegions==null||ObjectiveRegions.Length!=2)return "Two buy regions and objective regions A and B are required.";
        if(!(FlightCeiling>=6&&FlightCeiling<=144))return "Invalid flight ceiling.";
        var spawns=AttackerSpawns.Concat(DefenderSpawns).ToArray();
        foreach(var p in spawns.Concat(BuyRegions).Concat(ObjectiveRegions)){
            if(p==null||double.IsNaN(p.X+p.Y+p.Z+p.Radius+p.HalfX+p.HalfY+p.Low+p.High)||double.IsInfinity(p.X+p.Y+p.Z+p.Radius+p.HalfX+p.HalfY+p.Low+p.High)||p.HalfX<0||p.HalfY<0||p.HalfX>0&&(p.HalfY<=0||p.High<=p.Low)||(map==ArenaMap.Dust2?!DustMap.Data.Fits(p.X,p.Y,DustMap.Data.Floor(p.X,p.Y,p.Z)):!Walkable(map,p.X,p.Y)))return "Region or spawn outside walkable geometry.";
        }
        foreach(var p in BuyRegions.Concat(ObjectiveRegions))if(!(p.Radius>=.85&&p.Radius<=20))return "Invalid region radius.";
        for(int i=0;i<10;i++){
            var p=spawns[i];if(!BuyRegions[i/5].Inside(new Body{X=p.X,Y=p.Y}))return "Spawn outside its buy region.";
            for(int j=0;j<i;j++)if(Distance(p,spawns[j])<1.7)return "Overlapping spawn positions.";
        }
        if(Distance(ObjectiveRegions[0],ObjectiveRegions[1])<=ObjectiveRegions.Sum(p=>p.Radius))return "Objective regions overlap.";
        return null;
    }
    static double Distance(RoundRegion a,RoundRegion b){return Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));}
    static bool Walkable(ArenaMap m,double x,double y){if(double.IsNaN(x+y)||double.IsInfinity(x+y))return false;return m==ArenaMap.Trenches?Trench.Valid(x,y):m==ArenaMap.SmallCity?City.Valid(x,y):x*x+y*y<=144;}
    internal static CounterMap Inspect(out string reason){
        if(!File.Exists(Files.PathOf(Metadata))){reason="Missing maps/counterfly.json";return null;}
        try{var m=Files.Read<CounterMap>(Files.PathOf(Metadata));reason=m.Validate();return reason==null?m:null;}catch(Exception e){reason=e.Message;return null;}
    }
}
public sealed partial class Settings {
    [Browsable(false)] public CounterMap RoundMap {get;set;}
    [Category("Counterfly")] public int WinRounds {get;set;}
    [Category("Counterfly")] public int HalfRounds {get;set;}
    [Category("Counterfly")] public double BuyTime {get;set;}
    [Category("Counterfly")] public double LiveTime {get;set;}
    [Category("Counterfly")] public double SignalTime {get;set;}
    [Category("Counterfly")] public double ResultTime {get;set;}
    [Category("Counterfly")] public double PlantTime {get;set;}
    [Category("Counterfly")] public double DefuseTime {get;set;}
    [Category("Counterfly")] public double MovingAccuracy {get;set;}
    [Category("Counterfly")] public double StillAccuracy {get;set;}
    [Category("Counterfly")] public double RoundWinReward {get;set;}
    [Category("Counterfly")] public double RoundLossReward {get;set;}
    [Category("Counterfly")] public double InteractionReward {get;set;}
    [Category("Counterfly")] public double FinalWinReward {get;set;}
    [Category("Counterfly")] public double FinalLossReward {get;set;}
    [Category("Counterfly")] public int WinCredits {get;set;}
    [Category("Counterfly")] public int LossCredits {get;set;}
    [Category("Counterfly")] public int ActivationCredits {get;set;}
    [Category("Counterfly")] public bool Overtime {get;set;}
    [Category("Counterfly")] public int ObjectiveWinCredits {get;set;}
    [Category("Counterfly")] public int KnockoutCredits {get;set;}
    [Category("Counterfly")] public int RiflePrice {get;set;}
    [Category("Counterfly")] public int UpgradePrice {get;set;}
    [Category("Counterfly")] public int ArmorPrice {get;set;}
    [Category("Counterfly")] public int KitPrice {get;set;}
    [Category("Counterfly")] public int StartingCredits {get;set;}
    [Category("Counterfly")] public int OvertimeCredits {get;set;}
    [Category("Counterfly")] public int LossStep {get;set;}
    [Category("Counterfly"),Description("Flies carry phones and scroll FlyTube Shorts, each by its personality (src/Doomscroll.cs).")] public bool Doomscrolling {get;set;}
    internal int Price(ShopItem item){switch(item){case ShopItem.Pulse:return RiflePrice;case ShopItem.Upgrade:return UpgradePrice;case ShopItem.Shield:return ArmorPrice;case ShopItem.Boost:return KitPrice;default:return 0;}}
    void RoundDefaults(){
        Doomscrolling=true;WinRounds=13;HalfRounds=12;Overtime=true;BuyTime=15;LiveTime=115;SignalTime=40;ResultTime=5;PlantTime=3;DefuseTime=10;
        MovingAccuracy=.55;StillAccuracy=1;RoundWinReward=1;RoundLossReward=-1;InteractionReward=.2;FinalWinReward=3;FinalLossReward=-3;
        WinCredits=3250;ObjectiveWinCredits=3500;LossCredits=1400;LossStep=500;ActivationCredits=KnockoutCredits=300;
        StartingCredits=800;OvertimeCredits=10000;RiflePrice=2700;UpgradePrice=500;ArmorPrice=650;KitPrice=400;
    }
    void CheckRounds(){
        if(Flies!=10||RoundMap==null||RoundMap.Arena!=Map)throw new ArgumentException("Counterfly needs ten flies and a compatible map.");
        string error=RoundMap.Validate();if(error!=null)throw new ArgumentException(error);
        if(Map==ArenaMap.Dust2)DustMap.Data.ValidateRoutes();
        Bound(HalfRounds,1,60,"Half length");Bound(WinRounds,1,HalfRounds+1,"Win target");
        foreach(double v in new[]{BuyTime,LiveTime,SignalTime,ResultTime,PlantTime,DefuseTime})Bound(v,.02,1800,"Round duration");
        Bound(MovingAccuracy,0,1,"Moving accuracy");Bound(StillAccuracy,MovingAccuracy,1,"Ground accuracy");
        foreach(double v in new[]{RoundWinReward,RoundLossReward,InteractionReward,FinalWinReward,FinalLossReward})Bound(v,-50,50,"Round reward");
        foreach(int v in new[]{WinCredits,LossCredits,ActivationCredits,ObjectiveWinCredits,KnockoutCredits,RiflePrice,UpgradePrice,ArmorPrice,KitPrice,StartingCredits,OvertimeCredits,LossStep})Bound(v,0,16000,"Payout");
    }
}
}
