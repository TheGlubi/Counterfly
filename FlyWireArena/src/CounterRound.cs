using System;
using System.Collections.Generic;
using System.Linq;
namespace FlyWireArena {
public enum RoundPhase {Setup,Buy,Live,Planted,Result,Next,Finished}
public enum BombState {Carried,Dropped,Planted,Resolved,Defused,Expired}
public enum ShopItem {Starter,Upgrade,Pulse,Shield,Boost}
public sealed class RoundFly {
    public int Credits,Gear=-1,NextChoice,ChoiceSite,Steps,Site=-1;
    public bool Shield {get{return Armor>0;}}
    public bool Boost,Moving,Working,HasRifle,SiteChosen;
    public int Armor,Sidearm=-1,SideLoaded,SideReserve,PrimaryLoaded,PrimaryReserve,LastEnemy=-1;
    // Scoreboard statistics over the whole match. Score uses the usual points: knockout, plant and defuse 2 each.
    public int Kills,Plants,DefuseCount,Mvps,RoundKills;
    public int Score {get{return 2*(Kills+Plants+DefuseCount);}}
    // Damage report for the current round: damage this fly dealt to each fly, the hits that did it, and who knocked it out.
    public double[] DamageTo=new double[10];public int[] HitsTo=new int[10];public int KnockedBy=-1;
    public double[] Intent=new double[14],IntentTrace=new double[14];
    public long IntentUpdates;
    public int Decisions,Accepted,Rejected;
    public MovementTask Route=new MovementTask();
    // Patrol on Dust II after reaching the goal: route point + 1 being walked to (0 = none), until when, the
    // goal it belongs to, a short hold between points and the time spent at the goal without seeing an enemy.
    public int Patrol,PatrolUntil,HoldUntil,Idle;public double PatrolX,PatrolY;
    // Retake flight after a plant: 0 none, 1 climbing, 2 flying over the map, 3 landing, 4 landed. Cruise altitude,
    // landing point beside the bomb, and when a defender with no clear flight path may look for one again.
    public int Air,AirRetry,AirStalled;public double AirZ,AirX,AirY;
    public double WorkX,WorkY,WorkZ;
    public string LastPurchase="";
    public string Decision="Waiting";
    public double Reward,Contribution;
    public double[] Weights=new double[6],Trace=new double[6];
    internal RoundFly Snapshot(){var copy=(RoundFly)MemberwiseClone();copy.Route=Route.Copy();
        copy.DamageTo=DamageTo==null?null:(double[])DamageTo.Clone();copy.HitsTo=HitsTo==null?null:(int[])HitsTo.Clone();return copy;}
    internal void Dealt(int victim,double damage){DamageTo[victim]+=damage;HitsTo[victim]++;}
    public bool Owns(ShopItem item){return item==ShopItem.Shield?Armor>=100:item==ShopItem.Boost?Boost:item==ShopItem.Pulse?HasRifle:Sidearm>=(int)item;}
}
public sealed class GameDrop {
    public ShopItem Item;public double X,Y,Z;public int Loaded,Reserve;
}
public sealed class RoundEvent {public int Round,Frame,Fly,Team;public string Kind;public double Reward;}
public sealed class CounterRound {
    public RoundPhase Phase;
    public int ResolvedFrame=-1;
    public int Number,Attack,Deadline,Carrier=-1,Site=-1,Winner=-1,Activations,Defuses,Purchases;
    public int[] Score={0,0},LossLevel={0,0};
    public int OvertimeBlock,ObjectiveId;
    public BombState Token;public double X,Y,Z;
    public bool Activated;public string Reason="";
    /// <summary>Two characters per finished round: winning team (0/1) and how (E elimination, T time, B bomb went off, D defused).</summary>
    public string History="";
    public int Planter=-1,Defuser=-1,Mvp=-1;
    public RoundFly[] Flies=Enumerable.Range(0,10).Select(i=>new RoundFly()).ToArray();
    public List<GameDrop> Drops=new List<GameDrop>();
    public List<RoundEvent> Events=new List<RoundEvent>();
    /// <summary>The flies' phones (World.Phones), kept here so checkpoints carry them.</summary>
    public Scroller[] Phones;
    internal CounterRound Snapshot(){var r=(CounterRound)MemberwiseClone();r.Phones=null;r.Flies=Flies.Select(f=>f.Snapshot()).ToArray();r.Score=(int[])Score.Clone();r.LossLevel=(int[])LossLevel.Clone();r.Drops=new List<GameDrop>(Drops);r.Events=null;return r;}
    public static readonly string[] Names={"Pistol","Upgraded pistol","Rifle","Armor","Defuse kit"};
}
internal sealed partial class World {
    public CounterRound Round;
    internal bool IsCounter {get{return Config.Mode==ArenaMode.Counterfly;}}
    internal void ValidateRound(){
        var r=Round;
        if(r==null||r.Flies==null||r.Flies.Length!=10||r.Score==null||r.Score.Length!=2||r.Score.Any(x=>x<0)||
            r.Attack<0||r.Attack>1||!Enum.IsDefined(typeof(RoundPhase),r.Phase)||!Enum.IsDefined(typeof(BombState),r.Token)||
            Bodies.Where((b,i)=>b.Team!=i/5||b.RpgId!=0).Any()||Sites.Length!=0||r.Flies.Any(f=>f==null||f.Credits<0||f.Credits>16000||f.Weights==null||f.Weights.Length!=6||f.Trace==null||f.Trace.Length!=6||f.Weights.Any(v=>!(v>=-2&&v<=2))))throw new System.IO.InvalidDataException("Invalid Counterfly round state.");
        if(r.LossLevel==null||r.LossLevel.Length!=2||r.LossLevel.Any(v=>v<0||v>4)||r.ObjectiveId!=r.Number||r.Drops==null||r.Events==null||
            r.Flies.Any(f=>f.Armor<0||f.Armor>100||f.Sidearm< -1||f.Sidearm>1||f.Gear< -1||f.Gear>2||f.Gear==2&&!f.HasRifle||f.ChoiceSite<0||f.ChoiceSite>1))
            throw new System.IO.InvalidDataException("Invalid economy or inventory.");
        // Checkpoints from before the damage report have no per-round damage; start it empty.
        foreach(var f in r.Flies){if(f.DamageTo==null||f.DamageTo.Length!=10)f.DamageTo=new double[10];if(f.HitsTo==null||f.HitsTo.Length!=10)f.HitsTo=new int[10];if(f.KnockedBy<-1||f.KnockedBy>9)f.KnockedBy=-1;}
        if(r.Phase!=RoundPhase.Setup&&r.Token==BombState.Carried&&(r.Carrier<0||r.Carrier>=10||Bodies[r.Carrier].Out||!Attacks(r.Carrier)))throw new System.IO.InvalidDataException("Invalid Bomb owner.");
        if(r.Token==BombState.Planted&&(r.Site<0||r.Site>1||r.Carrier!=-1))throw new System.IO.InvalidDataException("Invalid planted token.");
    }
    internal bool Attacks(int i){return Bodies[i].Team==Round.Attack;}
    internal void StartRound(){
        var r=Round;if(r.Phase!=RoundPhase.Setup&&r.Phase!=RoundPhase.Next)return;
        int regulation=2*Config.HalfRounds;r.Number++;int extra=r.Number-regulation-1;
        bool overtime=extra>=0,half=r.Number==1||r.Number==Config.HalfRounds+1||(overtime&&extra%3==0);
        r.OvertimeBlock=overtime?extra/6+1:0;r.ObjectiveId=r.Number;
        r.Attack=(Config.SwapBases?1:0)^(overtime?(extra/3)%2:r.Number>Config.HalfRounds?1:0);
        if(half)Array.Clear(r.LossLevel,0,2);
        r.Phase=RoundPhase.Buy;r.Deadline=Frame+Steps(Config.BuyTime);r.Activated=false;r.Winner=-1;r.Site=-1;r.Reason="";r.Planter=r.Defuser=r.Mvp=-1;
        r.Token=BombState.Carried;r.Carrier=r.Attack*5+(r.Number-1)%5;r.Drops.Clear();Shots.Clear();
        for(int i=0;i<10;i++){
            var f=r.Flies[i];var old=Bodies[i];var b=Bodies[i]=new Body{Team=i/5,Respawns=r.Number-1,Energy=Config.StartEnergy,Hits=old.Hits,Received=old.Received,Knockouts=old.Knockouts};
            var p=(Attacks(i)?Config.RoundMap.AttackerSpawns:Config.RoundMap.DefenderSpawns)[i%5];
            b.X=p.X;b.Y=p.Y;b.Z=Ground(p.X,p.Y,p.Z);b.Angle=Math.Atan2(-p.Y,-p.X);Refill(b);Brains[i].ResetTransient();Roster[i].ClearReadings();
            if(half){f.Credits=overtime?Config.OvertimeCredits:Config.StartingCredits;f.Sidearm=-1;f.Armor=0;f.HasRifle=f.Boost=false;}
            f.Route=new MovementTask();f.Contribution=0;f.RoundKills=0;Array.Clear(f.DamageTo,0,10);Array.Clear(f.HitsTo,0,10);f.KnockedBy=-1;f.LastEnemy=-1;f.LastPurchase="";f.SiteChosen=false;f.Patrol=f.PatrolUntil=f.HoldUntil=f.Idle=0;f.Air=f.AirRetry=f.AirStalled=0;
            f.Sidearm=Math.Max(0,f.Sidearm);f.Gear=f.HasRifle?2:f.Sidearm;
            f.PrimaryLoaded=Config.RifleMagazine;f.PrimaryReserve=Config.RifleReserve;
            f.SideLoaded=Math.Min(8,Config.RifleMagazine);f.SideReserve=3*f.SideLoaded;
            f.Gear=Math.Max(0,f.Gear);EquipRound(i);f.Site=-1;f.Steps=0;f.Moving=f.Working=false;f.NextChoice=Frame;f.Decision="Shopping";b.Action="Shopping";
            f.ChoiceSite=(i+r.Number)%2;Array.Clear(f.Trace,0,6);Array.Clear(f.IntentTrace,0,14);
        }
        Log(-1,-1,"Round "+r.Number+" · buy phase");
    }
    void EquipRound(int i){
        var b=Bodies[i];var f=Round.Flies[i];b.RifleId=i+1;b.Weapon=b.SwitchTo=ToolKind.Rifle;b.RifleLoaded=f.Gear==2?f.PrimaryLoaded:f.SideLoaded;b.RifleStock=f.Gear==2?f.PrimaryReserve:f.SideReserve;b.Handling=ToolState.Ready;
        b.RifleReady=b.FinishAt=Frame;

    }
    internal bool CanBuy(int i,ShopItem item){
        if(!Enum.IsDefined(typeof(ShopItem),item)||Round.Phase!=RoundPhase.Buy||Bodies[i].Out)return false;
        var f=Round.Flies[i];return Config.RoundMap.BuyRegions[Attacks(i)?0:1].Inside(Bodies[i])&&GroundedAt(i)&&
            !f.Owns(item)&&(item!=ShopItem.Boost||!Attacks(i))&&f.Credits>=Config.Price(item);
    }
    /// <summary>A purchase made by the person watching (HUD buy menu), with the same rules as the fly's own.</summary>
    internal bool SpectatorBuy(int i,ShopItem item){
        if(!Buy(i,item))return false;
        var f=Round.Flies[i];f.Decision=f.LastPurchase="Bought "+CounterRound.Names[(int)item]+" (you)";
        Log(i,-1,"spectator bought "+CounterRound.Names[(int)item]);return true;
    }
    internal bool Buy(int i,ShopItem item){
        if(!CanBuy(i,item))return false;
        var f=Round.Flies[i];f.Credits-=Config.Price(item);
        if(item==ShopItem.Shield)f.Armor=100;else if(item==ShopItem.Boost)f.Boost=true;
        else TakeRoundWeapon(i,item,item==ShopItem.Pulse?Config.RifleMagazine:Math.Min(8,Config.RifleMagazine),item==ShopItem.Pulse?Config.RifleReserve:3*Math.Min(8,Config.RifleMagazine));
        Round.Purchases++;f.Decision=f.LastPurchase="Bought "+CounterRound.Names[(int)item];return true;
    }
    void StoreRoundAmmo(int i){
        var b=Bodies[i];var f=Round.Flies[i];
        if(f.Gear==2){f.PrimaryLoaded=b.Loaded;f.PrimaryReserve=b.Stock;}else{f.SideLoaded=b.Loaded;f.SideReserve=b.Stock;}
    }
    void DropRoundItem(int i,ShopItem item,int loaded,int reserve){
        var b=Bodies[i];Round.Drops.Add(new GameDrop{Item=item,X=b.X,Y=b.Y,Z=Ground(b.X,b.Y,b.Z),Loaded=loaded,Reserve=reserve});
    }
    void TakeRoundWeapon(int i,ShopItem item,int loaded,int reserve){
        var f=Round.Flies[i];StoreRoundAmmo(i);
        if(item==ShopItem.Pulse){f.HasRifle=true;f.PrimaryLoaded=loaded;f.PrimaryReserve=reserve;}
        else{if(f.Sidearm>=0)DropRoundItem(i,(ShopItem)f.Sidearm,f.SideLoaded,f.SideReserve);
            f.Sidearm=(int)item;f.SideLoaded=loaded;f.SideReserve=reserve;}
        f.Gear=(int)item;EquipRound(i);
    }
    void Credit(int i,int amount){Round.Flies[i].Credits=Math.Min(16000,Round.Flies[i].Credits+amount);}
    bool GroundedAt(int i){var b=Bodies[i];return b.Flight==FlightState.Grounded&&Math.Abs(b.Z-Ground(b.X,b.Y,b.Z,City.BodyRadius))<.12;}
    bool Accessible(int i,double x,double y,double z,double radius){
        var b=Bodies[i];var goal=new V3(x,y,z+.5);
        return City.Distance(Center(b),goal)<=radius&&Math.Abs(b.Z-z)<1.35&&Obstruction(Center(b),goal)>=1;
    }
    internal bool CollectBomb(int i){
        var r=Round;if(r.Phase!=RoundPhase.Live||r.Token!=BombState.Dropped||Bodies[i].Out||!Attacks(i)||!Accessible(i,r.X,r.Y,r.Z,1.6))return false;
        r.Token=BombState.Carried;r.Carrier=i;return true;
    }
    internal void CancelWork(int i){var f=Round.Flies[i];f.Steps=0;f.Site=-1;f.Working=false;}
    internal bool MayWork(int i,int site){
        var r=Round;var b=Bodies[i];if(b.Out||site<0||site>1||!GroundedAt(i)||b.Handling==ToolState.Switching||b.Handling==ToolState.Reloading||b.Handling==ToolState.Firing)return false;
        var p=Config.RoundMap.ObjectiveRegions[site];
        if(Round.Flies[i].Moving)return false;
        if(r.Phase==RoundPhase.Live&&!p.Inside(b))return false;
        if(r.Phase==RoundPhase.Live&&p.HalfX>0&&(b.Z<p.Low-.25||b.Z>p.High+.25))return false;
        return r.Phase==RoundPhase.Live?r.Token==BombState.Carried&&r.Carrier==i&&Attacks(i):
            r.Phase==RoundPhase.Planted&&r.Token==BombState.Planted&&!Attacks(i)&&r.Site==site&&Accessible(i,r.X,r.Y,r.Z,1.75);
    }
    internal void RoundKO(int i){
        var r=Round;var b=Bodies[i];if(b.Out)return;
        var f=r.Flies[i];double z=Ground(b.X,b.Y,b.Z,City.BodyRadius);
        StoreRoundAmmo(i);
        if(f.HasRifle)DropRoundItem(i,ShopItem.Pulse,f.PrimaryLoaded,f.PrimaryReserve);
        if(f.Sidearm>=0)DropRoundItem(i,(ShopItem)f.Sidearm,f.SideLoaded,f.SideReserve);
        if(f.Boost)DropRoundItem(i,ShopItem.Boost,0,0);
        int killer=f.LastEnemy>=0&&Bodies[f.LastEnemy].Team!=b.Team?f.LastEnemy:-1;f.KnockedBy=killer;
        if(killer>=0){Credit(killer,Config.KnockoutCredits);r.Flies[killer].Kills++;r.Flies[killer].RoundKills++;
            var k=r.Flies[killer];string tool=Bodies[killer].BiteAt==Frame||k.Gear<0?"Bite":CounterRound.Names[k.Gear];
            Log(killer,i,"knocked out Fly "+(i+1)+" · "+tool);} // the HUD kill feed reads these entries
        else Log(i,-1,"was knocked out");
        f.Armor=0;f.HasRifle=f.Boost=false;f.Sidearm=f.Gear=-1;CancelWork(i);
        if(r.Token==BombState.Carried&&r.Carrier==i){var drop=new V3(b.X,b.Y,z);if(IsDust)drop=DustMap.Data.Recover(drop);r.Token=BombState.Dropped;r.X=drop.X;r.Y=drop.Y;r.Z=drop.Z;r.Carrier=-1;}
        b.RifleId=b.RifleLoaded=b.RifleStock=0;b.Out=true;b.DownAt=Frame;b.Knockouts++;CancelActions(b);b.Action="Spectating";b.Speed=0;b.Target=-1;
    }
    void RoundPay(int i,double reward,string kind){
        var f=Round.Flies[i];f.Reward+=reward;
        Round.Events.Add(new RoundEvent{Frame=Frame,Round=Round.Number,Kind=kind,Fly=i,Team=i/5,Reward=reward});
        if(Config.Learning){
            for(int j=0;j<6;j++)f.Weights[j]=Clamp(f.Weights[j]+.035*reward*f.Trace[j],-2,2);
            if(reward!=0&&f.IntentTrace.Any(value=>value!=0)){
                for(int j=0;j<14;j++)f.Intent[j]=Clamp(f.Intent[j]+.026*reward*f.IntentTrace[j],-3,3);
                f.IntentUpdates++;
            }
        }
    }
    void FinishRound(int team,string reason){
        var r=Round;if(r.Phase!=RoundPhase.Live&&r.Phase!=RoundPhase.Planted)return;
        r.Phase=RoundPhase.Result;r.Winner=team;r.Score[team]++;r.Reason=reason;r.Deadline=Frame+Steps(Config.ResultTime);r.Token=reason=="Bomb defused"?BombState.Defused:reason=="Bomb expired"?BombState.Expired:BombState.Resolved;r.Carrier=-1;
        for(int i=0;i<10;i++){
            var f=r.Flies[i];bool win=i/5==team;int pay=win?(r.Token==BombState.Defused||r.Token==BombState.Expired?Config.ObjectiveWinCredits:Config.WinCredits):Config.LossCredits+r.LossLevel[i/5]*Config.LossStep;
            Credit(i,pay);if(f.Contribution>0)RoundPay(i,Math.Min(.12,.12*f.Contribution/Config.DamageLimit),"contact");RoundPay(i,win?Config.RoundWinReward:Config.RoundLossReward,"round");CancelWork(i);Bodies[i].Speed=0;
        }
        // Round MVP: the defuser, the planter when the bomb went off, otherwise the winner with most knockouts this round.
        int mvp=reason=="Bomb defused"?r.Defuser:reason=="Bomb expired"?r.Planter:-1;
        if(mvp<0)for(int i=team*5;i<team*5+5;i++)if(mvp<0||r.Flies[i].RoundKills>r.Flies[mvp].RoundKills)mvp=i;
        if(mvp>=0){r.Mvp=mvp;r.Flies[mvp].Mvps++;}
        r.History+=team.ToString()+(reason=="Bomb defused"?"D":reason=="Bomb expired"?"B":reason=="Live timer expired"?"T":"E");
        r.LossLevel[team]=Math.Max(0,r.LossLevel[team]-1);r.LossLevel[1-team]=Math.Min(4,r.LossLevel[1-team]+1);
        Log(-1,-1,reason);
    }
    void MatchFinish(){
        var r=Round;r.Phase=RoundPhase.Finished;Ended=true;int sign=Math.Sign(r.Score[0]-r.Score[1]);
        Result=(sign==0?"Draw":sign>0?"Teal wins":"Amber wins")+" · "+r.Score[0]+"–"+r.Score[1];
        for(int i=0;i<10;i++)RoundPay(i,sign==0?0:(i/5==0)==(sign>0)?Config.FinalWinReward:Config.FinalLossReward,"match");
    }
    internal int WorkTicks(int i){return Steps((Round.Phase==RoundPhase.Live?Config.PlantTime:Config.DefuseTime*(Round.Flies[i].Boost?.5:1))*ScrollWork(i));}
    internal void ResolveRound(){
        var r=Round;if(r.ResolvedFrame==Frame)return;r.ResolvedFrame=Frame;
        if(r.Phase==RoundPhase.Setup||r.Phase==RoundPhase.Next){StartRound();return;}
        if(r.Phase==RoundPhase.Buy){if(Frame>=r.Deadline){r.Phase=RoundPhase.Live;r.Deadline=Frame+Steps(Config.LiveTime);}return;}
        if(r.Phase==RoundPhase.Result){
            if(Frame>=r.Deadline){int reg=2*Config.HalfRounds;
                bool done=r.Number<=reg?(r.Score.Max()>=Config.WinRounds||r.Number==reg&&(!Config.Overtime||r.Score[0]!=r.Score[1])):
                    r.Score.Max()>=Config.HalfRounds+3*(r.OvertimeBlock-1)+4;
                if(done)MatchFinish();else r.Phase=RoundPhase.Next;}return;
        }
        if(r.Phase!=RoundPhase.Live&&r.Phase!=RoundPhase.Planted)return;
        bool planted=r.Phase==RoundPhase.Planted;
        if(Frame>=r.Deadline){FinishRound(planted?r.Attack:1-r.Attack,planted?"Bomb expired":"Live timer expired");return;}
        bool attackLive=false,defendLive=false;
        for(int i=0;i<10;i++)if(!Bodies[i].Out){if(Attacks(i))attackLive=true;else defendLive=true;}
        if(!planted&&!attackLive){FinishRound(1-r.Attack,"Attackers out");return;}
        if(!defendLive){FinishRound(r.Attack,"Defenders out");return;}
        for(int i=0;i<10;i++){
            var f=r.Flies[i];if(!f.Working||!MayWork(i,f.Site)){CancelWork(i);continue;}
            var body=Bodies[i];
            if(f.Steps>0&&(Math.Abs(body.X-f.WorkX)+Math.Abs(body.Y-f.WorkY)+Math.Abs(body.Z-f.WorkZ)>.015)){CancelWork(i);continue;}
            f.WorkX=body.X;f.WorkY=body.Y;f.WorkZ=body.Z;
            if(++f.Steps<WorkTicks(i))continue;
            int site=f.Site;RoundPay(i,Config.InteractionReward,planted?"defuse":"activate");
            foreach(var fly in r.Flies){fly.Working=false;fly.Steps=0;fly.Site=-1;}
            if(planted){r.Defuses++;r.Defuser=i;r.Flies[i].DefuseCount++;FinishRound(1-r.Attack,"Bomb defused");}
            else{Credit(i,Config.ActivationCredits);r.Planter=i;r.Flies[i].Plants++;var b=Bodies[i];r.Phase=RoundPhase.Planted;r.Token=BombState.Planted;r.Carrier=-1;r.Site=site;r.X=b.X;r.Y=b.Y;r.Z=b.Z;r.Activated=true;r.Activations++;r.Deadline=Frame+Steps(Config.SignalTime);Log(i,-1,"Bomb activated at "+(site==0?"A":"B"));}
            return;
        }
    }
}
}
