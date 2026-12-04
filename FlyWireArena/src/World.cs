using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;

namespace FlyWireArena {
public enum ArenaMode { Competition, Combat, CityControlPoint, Counterfly, ScrollLab }
public enum FinishRule { TimerOrLastStanding, TimerOnly }
public sealed partial class Settings {
    [Category("Match"),Description("Participants, 1 to 32. Default 12.")] public int Flies {get;set;}
    [Category("Match")] public ArenaMode Mode {get;set;}
    [Category("Match"),Description("Simulated seconds, 1 to 3600.")] public int DurationSeconds {get;set;}
    [Category("Match")] public FinishRule Ending {get;set;}
    [Category("Experiment")] public int Seed {get;set;}
    [Category("Learning")] public bool Learning {get;set;}
    [Category("Learning"),Description("Readout change per unit outcome and eligibility, 0 to 2.")] public double LearningRate {get;set;}
    [Category("Competition"),Description("Central patch radius in mm, 1 to 8.")] public double PatchRadius {get;set;}
    [Category("Competition"),Description("Total energy units per second shared by occupants, 1 to 60.")] public double PatchSupply {get;set;}
    [Category("Body"),Description("Energy units recovered per second at rest, 0.1 to 30.")] public double RestRecovery {get;set;}
    [Category("Body"),Description("Contact reach in mm, 1.7 to 3.")] public double Reach {get;set;}
    [Category("Body"),Description("Damage points per successful contact attack, 1 to 50.")] public double HitDamage {get;set;}
    [Category("Body"),Description("Energy cost per contact attack, 0.5 to 30.")] public double AttackCost {get;set;}
    [Category("Body"),Description("Minimum seconds between hits by one fly, 0.1 to 3.")] public double HitInterval {get;set;}
    [Category("Body"),Description("Maximum forward mm/s, 1 to 30.")] public double WalkSpeed {get;set;}
    [Category("Signals"),Description("Nociceptive decay time constant in seconds, 0.05 to 10.")] public double NociTau {get;set;}
    [Category("Signals"),Description("Damage points producing a unit nociceptive impulse, 1 to 100.")] public double NociScale {get;set;}
    [Category("Body"),Description("Walking energy cost per second, 0 to 10.")] public double MoveCost {get;set;}
    [Category("Competition"),Description("Damage points recovered per second while resting, 0 to 15.")] public double Repair {get;set;}

    [Category("Body"),Description("Energy at or below which a fly rests, 1 to 40 units.")] public double RestAtEnergy {get;set;}
    [Category("Body"),Description("Fatigue added per walking second, 0 to 0.2.")] public double WalkFatigue {get;set;}
    [Category("Body"),Description("Fatigue added per hit delivered, 0 to 0.5.")] public double HitFatigue {get;set;}
    [Category("Body"),Description("Fatigue removed per resting second, 0.01 to 1.")] public double RestFatigueRecovery {get;set;}
    [Category("Body"),Description("Fraction of speed lost at 100 damage, 0 to 1.")] public double DamageSlowing {get;set;}
    [Category("Body"),Description("Fraction of speed lost at unit fatigue, 0 to 1.")] public double FatigueSlowing {get;set;}
    [Category("Learning"),Description("Appetitive impulse per delivered hit, 0 to 1.")] public double HitReward {get;set;}
    [Category("Competition"),Description("Appetitive impulse per food unit, 0 to 1.")] public double FoodReward {get;set;}
    [Category("Signals"),Description("Appetitive trace decay in seconds, 0.02 to 10.")] public double AppetitiveTau {get;set;}
    [Category("Signals"),Description("Aversive trace decay in seconds, 0.02 to 10.")] public double AversiveTau {get;set;}
    [Category("Body"),Description("Initial energy units, 10 to 100.")] public double StartEnergy {get;set;}
    [Category("Body"),Description("Damage points causing combat incapacity, 10 to 100.")] public double DamageLimit {get;set;}
    [Category("Body"),Description("Fatigue threshold for a probabilistic rest, 0.1 to 1.")] public double TiredAt {get;set;}
    [Category("Body"),Description("Probability of resting per decision when tired, 0 to 1.")] public double TiredRestChance {get;set;}
    [Category("Body"),Description("Fraction of forward speed during withdrawal, 0.1 to 1.")] public double ReverseSpeed {get;set;}
    [Category("Decoder"),Description("Seconds between action samples, rounded up to 20 ms, 0.02 to 1.")] public double HoldSeconds {get;set;}
    [Category("Decoder"),Description("Touch readout enabling engagement or withdrawal, 0.001 to 1.")] public double TouchGate {get;set;}
    [Category("Decoder"),Description("Nociceptive readout enabling withdrawal, 0.001 to 1.")] public double NociGate {get;set;}
    [Category("Decoder"),Description("Baseline approach probability, 0 to 1.")] public double ApproachBias {get;set;}
    [Category("Decoder"),Description("Gain multiplying learned readout preference, 0 to 5.")] public double LearnedGain {get;set;}
    [Category("Decoder"),Description("Gain multiplying touch minus nociceptive readout, 0 to 5.")] public double ContactGain {get;set;}
    [Category("Match")] public ArenaMap Map {get;set;}
    [Category("City control"),Description("Simulated seconds to respawn, 0.02 to 60.")] public double RespawnSeconds {get;set;}
    [Category("City control"),Description("Points per uncontested simulated second, 0.1 to 20.")] public double PointsPerSecond {get;set;}
    [Category("City control"),Description("Points required to win, 1 to 10000.")] public int TargetScore {get;set;}
    [Category("City control"),Description("Match time limit in simulated seconds, 1 to 3600.")] public int CitySeconds {get;set;}
    [Category("City control"),Description("Allow teammates to be targeted and tagged.")] public bool FriendlyFire {get;set;}
    [Category("City control"),Description("Personal objective reward and appetitive input per simulated second holding an uncontested point, 0 to 1.")] public double HoldReward {get;set;}
    [Category("Pacing"),Description("Multiplier on commanded forward and withdrawal speed, 0.1 to 2. Prior value 1.")] public double MovementScale {get;set;}
    public void PriorPace(){MovementScale=1;HitDamage=12;HitInterval=.55;}
    public Settings() {
        LocalPlasticityScale=.05;KnockoutCredit=KnockoutCost=1;ScoreRewardScale=2;MatchReward=10;PositiveBudget=PenaltyBudget=3;EquipmentDefaults();MovementScale=.65;
        RespawnSeconds=5;PointsPerSecond=1;TargetScore=120;CitySeconds=600;HoldReward=1;
        StartEnergy=85; DamageLimit=100; TiredAt=0.68; TiredRestChance=0.6; ReverseSpeed=0.9; HoldSeconds=0.16; TouchGate=0.025; NociGate=0.018; ApproachBias=0.48; LearnedGain=2.2; ContactGain=1.4;
        RestAtEnergy=6; WalkFatigue=.006; HitFatigue=.06; RestFatigueRecovery=.15; DamageSlowing=.65; FatigueSlowing=.4; HitReward=.2; FoodReward=.08; AppetitiveTau=.45; AversiveTau=.65;
        Flies=12; DurationSeconds=90; Seed=783; Learning=true; LearningRate=.3; PatchRadius=3; PatchSupply=22;
        RestRecovery=8; Reach=2.4; HitDamage=8; AttackCost=5; HitInterval=.70; WalkSpeed=9; NociTau=.6; NociScale=18; MoveCost=1.1; Repair=2;
    }
    public Settings Copy() { return (Settings)MemberwiseClone(); }
    static void Bound(double v,double lo,double hi,string name) {
        if(!(v>=lo && v<=hi)) throw new ArgumentException(name+" must be between "+lo+" and "+hi+".");
    }
    public void Check() {
        if(Mode==ArenaMode.ScrollLab||Map==ArenaMap.ScrollRoom){if(Mode!=ArenaMode.ScrollLab||Map!=ArenaMap.ScrollRoom||Flies!=10)throw new ArgumentException("The Scroll Lab uses its own room and ten flies.");}
        else if(Mode==ArenaMode.Counterfly)CheckRounds();
        else if(Map==ArenaMap.Dust2)throw new ArgumentException("Dust II uses the Bomb Defusal profile.");
        else if(Map==ArenaMap.Trenches&&Mode!=ArenaMode.CityControlPoint)throw new ArgumentException("Silt Crossing uses the twelve-fly control-point match.");
        if(!Enum.IsDefined(typeof(ArenaMap),Map))throw new ArgumentException("Unknown map");
        if(Mode==ArenaMode.CityControlPoint && (Map==ArenaMap.Chamber||Flies!=12))throw new ArgumentException("City Control Point uses the city or trench map and exactly twelve flies.");
        Bound(RespawnSeconds,.02,60,"Respawn delay");Bound(PointsPerSecond,.1,20,"Scoring rate");Bound(TargetScore,1,10000,"Score target");Bound(CitySeconds,1,3600,"City time limit");Bound(HoldReward,0,1,"Holding reward");
        Bound(LocalPlasticityScale,0,1,"Local plasticity scale");foreach(double r in new[]{KnockoutCredit,KnockoutCost,ScoreRewardScale,MatchReward,PositiveBudget,PenaltyBudget})Bound(r,0,50,"Learning reward");CheckEquipment();Bound(MovementScale,.1,2,"Movement multiplier");
        Bound(Flies,1,32,"Fly count"); Bound(DurationSeconds,1,3600,"Duration"); Bound(LearningRate,0,2,"Learning rate");
        Bound(PatchRadius,1,8,"Patch radius"); Bound(PatchSupply,1,60,"Patch supply"); Bound(RestRecovery,.1,30,"Recovery");
        Bound(Reach,1.7,3,"Reach"); Bound(HitDamage,1,50,"Damage"); Bound(AttackCost,.5,30,"Cost");
        Bound(HitInterval,.1,3,"Attack interval"); Bound(WalkSpeed,1,30,"Speed"); Bound(NociTau,.05,10,"Nociceptive decay");
        Bound(NociScale,1,100,"Nociceptive scale"); Bound(MoveCost,0,10,"Movement cost"); Bound(Repair,0,15,"Repair");
        Bound(RestAtEnergy,1,40,"Rest energy"); Bound(WalkFatigue,0,.2,"Walking fatigue"); Bound(HitFatigue,0,.5,"Hit fatigue");
        Bound(RestFatigueRecovery,.01,1,"Fatigue recovery"); Bound(DamageSlowing,0,1,"Damage impairment"); Bound(FatigueSlowing,0,1,"Fatigue impairment");
        Bound(HitReward,0,1,"Contact reward"); Bound(FoodReward,0,1,"Food reward"); Bound(AppetitiveTau,.02,10,"Appetitive decay"); Bound(AversiveTau,.02,10,"Aversive decay");
        Bound(StartEnergy,10,100,"StartEnergy");
        Bound(DamageLimit,10,100,"DamageLimit");
        Bound(TiredAt,0.1,1,"TiredAt");
        Bound(TiredRestChance,0,1,"TiredRestChance");
        Bound(ReverseSpeed,0.1,1,"ReverseSpeed");
        Bound(HoldSeconds,0.02,1,"HoldSeconds");
        Bound(TouchGate,0.001,1,"TouchGate");
        Bound(NociGate,0.001,1,"NociGate");
        Bound(ApproachBias,0,1,"ApproachBias");
        Bound(LearnedGain,0,5,"LearnedGain");
        Bound(ContactGain,0,5,"ContactGain");
        if(!Enum.IsDefined(typeof(ArenaMode),Mode)||!Enum.IsDefined(typeof(FinishRule),Ending)) throw new ArgumentException("Invalid match setting");
    }
}
public sealed partial class Body {
    public int Team=-1,ReturnFrame,Respawns,Knockouts; public double Z;
    public double X,Y,Angle,Energy=85,Damage,Fatigue,Noci,Positive,Negative,Food,Distance,Turn,Speed;
    public int TaggedAt=-10000,StruckAt=-10000,DownAt=-10000,ReturnedAt=-10000;
    public int Hits,Received,NextHit,NextDecision; public string Action="Rest",Recent="Entered the arena";
    public bool Out,OnPatch; public int Target=-1; public double[] Cue=new double[6];
    public Body Copy() {var copy=(Body)MemberwiseClone(); copy.Cue=(double[])Cue.Clone(); return copy;}
}
public sealed class Entry { public int Step,Fly,Other; public string Text; }
internal sealed partial class World {
    public const double Dt=.02, Radius=13;
    public Graph Graph; public Settings Config; public Body[] Bodies; public Brain[] Brains;
    public int Frame; public bool Ended; public string Result="";
    public List<Entry> Events=new List<Entry>();
    public double Sim { get {return Frame*Dt;} }
    internal static long Stepped; // world steps taken by every world in this process (CounterflySim's speed readout)
    public static double Clamp(double x,double lo=0,double hi=1) {return Math.Max(lo,Math.Min(hi,x));}
    public World(Graph g,Settings c) {
        c.Check(); objectiveWaypoints=new V3[c.Flies]; Roster=Enumerable.Range(0,c.Flies).Select(Individual.New).ToArray(); Graph=g; Config=c.Copy(); Bodies=new Body[c.Flies]; Brains=new Brain[c.Flies];
        for(int i=0;i<c.Flies;i++) {
            var b=Brains[i]=new Brain(g,unchecked((uint)c.Seed*747796405u+2891336453u+(uint)i*277803737u));
            double angle=Math.PI*2*i/c.Flies, r=4.6+3*b.Random01();
            Bodies[i]=new Body{Energy=c.StartEnergy,X=r*Math.Cos(angle),Y=r*Math.Sin(angle),Angle=angle+Math.PI+(b.Random01()-.5)*1.3};
        }
        InitPhones();
        if(IsLab){InitBook();Sites=new Pickup[0];InitLab();return;}
        if(IsCounter){InitBook();Sites=new Pickup[0];Round=new CounterRound();Round.Phones=Phones;for(int i=0;i<Bodies.Length;i++)Bodies[i].Team=i/5;return;}
        if(IsCity||IsTrench){
            for(int i=0;i<c.Flies;i++){
                int side=IsControl?i/6:i%2;V3 slot;
                if(!Place(i,side,out slot))throw new ArgumentException("No free spawn");
                var b=Bodies[i];b.Team=IsControl?side:-1;b.X=slot.X;b.Y=slot.Y;b.Z=slot.Z;b.Angle=(side==0)!=Config.SwapBases?0:Math.PI;
            }
        }
        InitBook();for(int i=0;i<Bodies.Length;i++)Refill(Bodies[i],i);
        PlaceSites(true);ValidateEquipment();
        Log(-1,-1,IsControl?"City control point opened":c.Mode==ArenaMode.Combat?"Combat match opened":"Resource patch opened");
    }
    void Log(int fly,int other,string message) {
        Events.Add(new Entry {Step=Frame,Fly=fly,Other=other,Text=message});
        if(Events.Count>512) Events.RemoveAt(0);
        if(fly>=0) Bodies[fly].Recent=message;
    }
    static double Dist(Body a,Body b) { double dx=a.X-b.X,dy=a.Y-b.Y;double dz=a.Z-b.Z;return Math.Sqrt(dx*dx+dy*dy+dz*dz); }
    internal void Sense(int i) {
        var a=Bodies[i]; double d=Math.Sqrt(a.X*a.X+a.Y*a.Y);
        double bearing=Math.Atan2(-a.Y,-a.X)-a.Angle;
        double odor=Config.Mode==ArenaMode.Competition?Clamp(1-d/12):0;
        if(IsControl){var p=a.Flight==FlightState.Airborne?City.Goal(i):IsTrench?Trench.Routes.Waypoint(a,i):City.Waypoint(a,i);objectiveWaypoints[i]=p;bearing=Math.Atan2(p.Y-a.Y,p.X-a.X)-a.Angle;odor=.56;}
        a.Cue[0]=.08+odor*(.48+.42*Math.Sin(bearing));
        a.Cue[1]=.08+odor*(.48-.42*Math.Sin(bearing));
        double best=7; a.Target=-1;
        for(int j=0;j<Bodies.Length;j++) if(Opponent(i,j)) {
            double distance=Dist(a,Bodies[j]); if(distance<best && Visible(a,Bodies[j])) {best=distance;a.Target=j;}
        }
        double side=0, near=1-best/7;
        if(a.Target>=0) {Body b=Bodies[a.Target];side=Math.Sin(Math.Atan2(b.Y-a.Y,b.X-a.X)-a.Angle);}
        a.Cue[2]=.04+near*(.5+.48*side); a.Cue[3]=.04+near*(.5-.48*side);
        a.Cue[4]=best<=Config.Reach?1:0; a.Cue[5]=a.Noci;ObserveMovement(a);SeePickups(a);SensoryArousal(i,near);
    }
    public static double Approach(double[] s,double[] w,Settings c) {
        double drive=0; for(int k=0;k<6;k++) drive+=w[k]*s[k];
        return Clamp(c.ApproachBias+c.LearnedGain*drive+c.ContactGain*(s[4]-s[5]),0,1);
    }
    public static void Decode(Body body, Brain brain,Settings c,int frame) {
        var s=brain.Signal; double arousal=s.Sum();
        double lateral=1.8*(s[0]-s[1])+2.8*(s[2]-s[3]);
        if(frame>=body.NextDecision || arousal<.00001) {
            body.NextDecision=frame+(int)Math.Ceiling(c.HoldSeconds/Dt);
            double preference=Approach(s,brain.Gain,c);
            bool localContact=c.Mode!=ArenaMode.CityControlPoint||body.Target>=0;
            if(arousal<.00001) body.Action="Rest";
            else if(body.Energy<c.RestAtEnergy || (body.Fatigue>c.TiredAt && brain.Random01()<c.TiredRestChance)) body.Action="Rest";
            else if((localContact||body.Noci>.05) && (s[5]>c.NociGate || s[4]>c.TouchGate) && brain.Random01()>preference) body.Action="Withdraw";
            else if(localContact && s[4]>c.TouchGate && brain.Random01()<preference) body.Action="Engage";
            else body.Action=s[0]+s[1]>.06?(c.Mode==ArenaMode.Competition?"Forage":c.Mode==ArenaMode.CityControlPoint?"Take point":"Approach"):"Investigate";
            if(arousal>.00001) body.Turn=(brain.Random01()-.5)*1.4;
        }
        double steering=Clamp(lateral,-1,1)*6+body.Turn;
        body.Angle+=Dt*steering;
        body.Speed=(body.Action=="Rest"||body.Action=="Hold point")?0:c.MovementScale*c.WalkSpeed*Clamp(arousal*2.1,0,1)*(1-c.DamageSlowing*body.Damage/100)*(1-c.FatigueSlowing*body.Fatigue);
        if(body.Action=="Withdraw") body.Speed*=-c.ReverseSpeed;
    }
    public void Step() {
        if(Ended) return;
        System.Threading.Interlocked.Increment(ref Stepped);
        if(IsCounter){CounterStep();return;}
        if(IsLab){LabStep();return;}
        if(IsControl){
            for(int i=0;i<Bodies.Length;i++){
                var f=Book.Flies[i];if(Config.Learning)for(int j=0;j<12;j++)f.Trace[j]*=Discount;
                if(!Book.Manual&&Ink.Manual(Roster[i]))Book.Manual=true;
            }
        }
        AdvanceSites();RememberCenters();BeginControls();
        for(int i=0;i<Bodies.Length;i++) if(!Bodies[i].Out) Sense(i);
        Parallel.For(0,Bodies.Length,i=>{
            if(Bodies[i].Out) return;
            Brain b=Brains[i]; b.WindowSpikes=0;
            b.Steps(Bodies[i].Cue,20);
        });
        int n=Bodies.Length; var hit=new int[n];var damageByFly=new double[n]; var gain=new double[n]; var patch=new List<int>();
        for(int i=0;i<n;i++) {
            Body a=Bodies[i]; if(a.Out) continue;
            string prev=a.Action; Decode(a,Brains[i],Config,Frame);
            if(prev!=a.Action && (a.Action=="Withdraw"||a.Action=="Engage")) Log(i,-1,a.Action=="Withdraw"?"Withdrew":"Engaged");
            RespondToAlarm(i);
            PursuePickup(i);
            if(IsControl){SteerObjective(a,i);if(a.ClaimIntent==0)ObjectiveDecision(i);}
            double travel=a.Speed*Dt;
            double x=a.X,y=a.Y,z=a.Z;
            FlyStep(i);
            Move3D(a,Math.Cos(a.Angle)*travel,Math.Sin(a.Angle)*travel);
            if(Config.Mode!=ArenaMode.Competition)TrackOwnMovement(a,a.X-x,a.Y-y,a.Z-z);
            a.Distance+=Math.Sqrt((a.X-x)*(a.X-x)+(a.Y-y)*(a.Y-y)+(a.Z-z)*(a.Z-z));
            a.Energy=Clamp(a.Energy+(a.Action=="Rest"?Config.RestRecovery:-Config.MoveCost)*Dt,0,100);
            a.Fatigue=Clamp(a.Fatigue+(a.Action=="Rest"?-Config.RestFatigueRecovery:Config.WalkFatigue)*Dt);
            if(a.Action=="Rest" && Config.Mode==ArenaMode.Competition) a.Damage=Clamp(a.Damage-Config.Repair*Dt,0,100);
        }
        AdvanceShots(damageByFly,hit,gain);
        // Intent and contact evaluated at common time, before simultaneous consequences.
        for(int i=0;i<n;i++) {
            var a=Bodies[i]; if(a.Out) continue;
            EquipmentStep(i,damageByFly,hit,gain);
            int j=a.Target;
            if(a.Spent&&a.Handling==ToolState.Empty&&a.Action=="Engage" && j>=0 && Opponent(i,j) && Visible(a,Bodies[j]) && Frame>=a.NextHit && a.Energy>=Config.AttackCost && Dist(a,Bodies[j])<=Config.Reach) {
                CreditDamage(j,Origin(i,++ShotNumber),Math.Min(Config.HitDamage,Config.DamageLimit-Bodies[j].Damage-damageByFly[j]));damageByFly[j]+=Config.HitDamage;hit[j]++;a.EmptyContacts++; a.Hits++;a.TaggedAt=Frame; a.NextHit=Frame+(int)Math.Ceiling(Config.HitInterval/Dt);
                a.Energy-=Config.AttackCost; a.Fatigue=Clamp(a.Fatigue+Config.HitFatigue);
                a.BiteAt=a.AcceptedAt=Frame;a.LastAcceptance="Bite";gain[i]+=Config.HitReward; Log(i,j,"Bit Fly "+(j+1));
            }
            bool onPatch=Config.Mode==ArenaMode.Competition && a.X*a.X+a.Y*a.Y<Config.PatchRadius*Config.PatchRadius;
            if(onPatch)patch.Add(i);
            if(onPatch!=a.OnPatch){a.OnPatch=onPatch;Log(i,-1,onPatch?"Reached food patch":"Left food patch");}
        }
        foreach(int i in patch) {
            double food=Config.PatchSupply*Dt/patch.Count; Bodies[i].Food+=food; Bodies[i].Energy=Clamp(Bodies[i].Energy+food,0,100); gain[i]+=food*Config.FoodReward;
        }
        for(int i=0;i<n;i++) {
            var a=Bodies[i]; if(a.Out) continue;
            double damage=damageByFly[i], penalty=Clamp(damage/Config.NociScale);
            a.Damage=Clamp(a.Damage+damage,0,100); a.Received+=hit[i];if(hit[i]>0)a.StruckAt=Frame;
            a.Noci=Clamp(a.Noci*Math.Exp(-Dt/Config.NociTau)+penalty);
            if(!IsControl)Reinforce(i,gain[i],penalty);
            if(hit[i]>0) Log(i,-1,"Contact received");
            if(a.Damage>=Config.DamageLimit && (Config.Mode==ArenaMode.Combat||IsControl)) KnockOut(i);
        }
        CheckEngagement();ResolveClaims();
        // Nonpenetration of body centers, equal displacement.
        for(int i=0;i<n;i++) for(int j=i+1;j<n;j++) {
            Body a=Bodies[i],b=Bodies[j]; if(a.Out||b.Out) continue;
            double d=City.Distance(new V3(a.X,a.Y,0),new V3(b.X,b.Y,0));double dz=a.Z-b.Z;if(Math.Abs(dz)>=1.65)continue;double spacing=Math.Sqrt(1.65*1.65-dz*dz);if(d>=spacing)continue;
            double unitX=d<1e-9?1:(a.X-b.X)/d,unitY=d<1e-9?0:(a.Y-b.Y)/d,move=(spacing-d)/2;
            Move3D(a,unitX*move,unitY*move);Move3D(b,-unitX*move,-unitY*move);
        }
        Frame++;
        if(IsControl){
            ResolveControl(gain);
            for(int i=0;i<n;i++){var b=Bodies[i];if(b.Out&&hit[i]==0)continue;
                double negative=Clamp(damageByFly[i]/Config.NociScale);
                Reinforce(i,gain[i],negative);
            }
            if(!Ended)AdvanceRespawns();
        }
        EndControls();CheckLauncher();
        if(Config.Mode==ArenaMode.Combat && (Sim>=Config.DurationSeconds || (Config.Ending==FinishRule.TimerOrLastStanding && Bodies.Count(a=>!a.Out)<=1))) {
            Ended=true; var rank=Enumerable.Range(0,n).OrderBy(i=>Bodies[i].Out).ThenBy(i=>Bodies[i].Damage).ThenByDescending(i=>Bodies[i].Hits).ToArray();
            var top=Bodies[rank[0]];var winners=rank.Where(i=>Bodies[i].Out==top.Out&&Bodies[i].Damage==top.Damage&&Bodies[i].Hits==top.Hits);
            Result=string.Join(" / ",winners.Select(i=>"F"+(i+1).ToString("00")))+"  •  "+(winners.Count()>1?"joint first":"first place");
            Log(-1,-1,Result);
        }
    }
    public void Save(string path) {
        if(!IsCounter)ValidateEquipment();
        Files.Atomic(path,f=>{using(var z=new GZipStream(f,CompressionMode.Compress,true)) using(var w=new BinaryWriter(z)){
            w.Write(IsCounter?"FWA-COUNTER-2":"FWA-CHECKPOINT-7");w.Write(Graph.Hash); w.Write(Files.Json().Serialize(Config));
            w.Write(Frame);w.Write(Ended);w.Write(Result);w.Write(Files.Json().Serialize(Bodies));w.Write(Files.Json().Serialize(Events));
            w.Write(Files.Json().Serialize(Control));w.Write(Watched);w.Write(Chase);
            w.Write(Files.Json().Serialize(Roster));w.Write(Files.Json().Serialize(Changes));w.Write(MatchResetPolicy);
            w.Write(MatchId);w.Write(ShotNumber);w.Write(Files.Json().Serialize(Shots));
            w.Write(Files.Json().Serialize(Book));w.Write(LastInstance);w.Write(Files.Json().Serialize(Sites));
            if(IsCounter){Round.Phones=Phones;w.Write(Files.Json().Serialize(Round));}
            foreach(var b in Brains)b.Save(w);
        }});
    }
    public static World Load(Graph g,string path) {
        using(var f=File.OpenRead(path)) using(var z=new GZipStream(f,CompressionMode.Decompress)) using(var r=new BinaryReader(z)) {
            string version=r.ReadString();bool counter=version=="FWA-COUNTER-2",pickups=version=="FWA-CHECKPOINT-7"||counter;
            if(pickups)version="FWA-CHECKPOINT-6"; // Shared prefix through the episode book.
            if((version!="FWA-CHECKPOINT-1"&&version!="FWA-CHECKPOINT-2"&&version!="FWA-CHECKPOINT-3"&&version!="FWA-CHECKPOINT-4"&&version!="FWA-CHECKPOINT-5"&&version!="FWA-CHECKPOINT-6")||r.ReadString()!=g.Hash)throw new InvalidDataException("Checkpoint model mismatch");
            string configJson=r.ReadString();var settings=Files.Json().Deserialize<Settings>(configJson);
            if(version!="FWA-CHECKPOINT-3" && version!="FWA-CHECKPOINT-4" && !configJson.Contains("MovementScale"))settings.MovementScale=1;
            if(counter!=(settings.Mode==ArenaMode.Counterfly))throw new InvalidDataException("Mode and checkpoint differ.");
            var world=new World(g,settings);
            world.Frame=r.ReadInt32();world.Ended=r.ReadBoolean();world.Result=r.ReadString();
            world.Bodies=Files.Json().Deserialize<Body[]>(r.ReadString());world.Events=Files.Json().Deserialize<List<Entry>>(r.ReadString());
            if(world.Bodies.Length!=world.Brains.Length)throw new InvalidDataException("Roster mismatch");
            if(version!="FWA-CHECKPOINT-1"){
                world.Control=Files.Json().Deserialize<ControlState>(r.ReadString());world.Watched=r.ReadInt32();world.Chase=r.ReadBoolean();
                if(world.Watched<0||world.Watched>=world.Bodies.Length)throw new InvalidDataException("Invalid spectator index");
                if(world.IsControl && world.Bodies.Where((b,i)=>b.Team!=i/6).Any())throw new InvalidDataException("Invalid team roster");
            }
            if(version=="FWA-CHECKPOINT-3"||version=="FWA-CHECKPOINT-4"||version=="FWA-CHECKPOINT-5"||version=="FWA-CHECKPOINT-6"){
                world.Roster=Files.Json().Deserialize<Individual[]>(r.ReadString());world.ValidateRoster();
                world.Changes=Files.Json().Deserialize<List<InterventionEvent>>(r.ReadString());world.MatchResetPolicy=r.ReadString();
            }else if(world.IsCity){
                for(int i=0;i<world.Bodies.Length;i++){
                    var b=world.Bodies[i];if(City.Valid(b.X,b.Y))continue;
                    V3 slot;if(!City.Spawn(world.Bodies,i,b.Team>=0?b.Team:i%2,out slot))throw new InvalidDataException("No valid legacy spawn.");
                    b.X=slot.X;b.Y=slot.Y;world.Log(i,-1,"Relocated from a newly built block");
                }
            }
            if(version=="FWA-CHECKPOINT-5"||version=="FWA-CHECKPOINT-6"){
                world.MatchId=r.ReadString();world.ShotNumber=r.ReadInt32();world.Shots=Files.Json().Deserialize<List<ArenaShot>>(r.ReadString());
                foreach(var shot in world.Shots)if(shot.Owner<0||shot.Owner>=world.Bodies.Length||shot.Match!=world.MatchId)throw new InvalidDataException("Invalid arena shot");
            }else foreach(var body in world.Bodies){
                body.Z=world.Support(body.X,body.Y,City.BodyRadius);world.Refill(body);if(body.Out)world.CancelActions(body);
            }
            if(version=="FWA-CHECKPOINT-6"){
                world.Book=Files.Json().Deserialize<EpisodeBook>(r.ReadString());
                if(!CompatiblePolicy(world.Book.Version)||world.Book.Flies.Length!=world.Bodies.Length)throw new InvalidDataException("Incompatible training session");
                world.Book.Version=PolicyVersion;
                foreach(var fly in world.Book.Flies){fly.Policy.Check();if(fly.Trace.Length!=12||fly.Gradient.Length!=12||fly.Trace.Concat(fly.Gradient).Any(v=>double.IsNaN(v)||double.IsInfinity(v)))throw new InvalidDataException("Invalid trainer trace");}
            }
            if(pickups){
                world.LastInstance=r.ReadInt32();world.Sites=Files.Json().Deserialize<Pickup[]>(r.ReadString());
            }else{
                foreach(var b in world.Bodies){
                    b.RifleId=b.RpgId=b.RifleLoaded=b.RifleStock=b.RpgLoaded=b.RpgStock=0;
                    b.RifleSource=b.SeenPickup=-1;b.ClaimIntent=b.SeenInstance=0;b.Weapon=b.SwitchTo=ToolKind.Rifle;
                    b.Handling=ToolState.Empty;b.FinishAt=world.Frame;
                }
                world.LastInstance=0;world.PlaceSites(true);world.MigratedEquipment=true;
                world.Log(-1,-1,"Former loadouts retired. Map pickups enabled. Learned state retained.");
            }
            if(counter){world.Round=Files.Json().Deserialize<CounterRound>(r.ReadString());world.ValidateRound();
                if(world.Round.Phones!=null&&world.Round.Phones.Length==world.Bodies.Length&&world.Round.Phones.All(p=>p!=null&&p.Taste!=null&&p.Taste.Length==Feed.Count&&p.Liking!=null&&p.Liking.Length==Feed.Count&&p.Watched!=null&&p.Watched.Length==Feed.Count))world.Phones=world.Round.Phones;
                else world.Round.Phones=world.Phones;}else world.ValidateEquipment();
            foreach(var b in world.Brains)b.Load(r);
            return world;
        }
    }
}
}
