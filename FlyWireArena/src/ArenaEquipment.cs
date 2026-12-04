using System;
using System.Collections.Generic;
namespace FlyWireArena {
// Tag effects use only this world's synthetic coordinates and locally sensed game actors.
public sealed class ArenaShot {
    public int Owner,Life,Number,Born,Expires;
    public ActionCredit Credit; public string Match;public ToolKind Kind;public bool Impact;
    public double X,Y,Z,DX,DY,DZ,FromX,FromY,FromZ;
    public double? BubbleTravelLeft;
    public ArenaShot Copy(){return (ArenaShot)MemberwiseClone();}
}
internal sealed partial class World {
    internal const int BubbleRingTicks=16;
    public string MatchId=Guid.NewGuid().ToString("N");public int ShotNumber;
    public List<ArenaShot> Shots=new List<ArenaShot>();
    V3[] previousCenters;
    static int Steps(double seconds){return (int)Math.Ceiling(seconds/Dt);}
    internal static V3 MountPoint(Body b){
        double c=Math.Cos(b.Angle),s=Math.Sin(b.Angle);
        return new V3(b.X+.27*c-.73*s,b.Y+.27*s+.73*c,b.Z+1.52);
    }
    static V3 Center(Body b){return new V3(b.X,b.Y,b.Z+.72);}
    static V3 Between(V3 a,V3 b,double t){return new V3(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t,a.Z+(b.Z-a.Z)*t);}
    static double Length(V3 p){return Math.Sqrt(p.X*p.X+p.Y*p.Y+p.Z*p.Z);}
    static V3 Minus(V3 a,V3 b){return new V3(a.X-b.X,a.Y-b.Y,a.Z-b.Z);}
    internal void RememberCenters(){
        if(previousCenters==null)previousCenters=new V3[Bodies.Length];
        for(int i=0;i<Bodies.Length;i++)previousCenters[i]=Center(Bodies[i]);
    }
    internal void Refill(Body b,int slot=-1){
        b.ResetEngagement();b.TaggedAt=-10000;
        b.RifleLoaded=b.RifleStock=b.RpgLoaded=b.RpgStock=b.RpgId=b.RifleId=0;
        b.RifleSource=b.SeenPickup=-1;b.ClaimIntent=b.SeenInstance=0;b.BiteAt=-10000;b.Weapon=b.SwitchTo=ToolKind.Rifle;
        b.RifleReady=b.RpgReady=b.FinishAt=Frame;b.NextIntent=Frame+4;
        b.Handling=ToolState.Empty;b.Flight=FlightState.Grounded;
        b.LocalGround=Ground(b.X,b.Y,b.Z,City.BodyRadius);b.NextFlight=Frame+18;b.AltitudeGoal=b.Z;b.VerticalSpeed=0;b.AcceptedAt=Frame;b.LastAcceptance="Unarmed — Bite";
    }
    internal void CancelActions(Body b){
        b.Handling=b.Spent?ToolState.Empty:ToolState.Ready;b.FinishAt=Frame;b.SwitchTo=b.Weapon;
        b.Flight=b.Out?FlightState.KnockedOut:FlightState.Grounded;b.VerticalSpeed=0;b.NextIntent=Frame+8;
        b.AcceptedAt=Frame;b.LastAcceptance=b.Out?"Knocked out":"Moved to spawn";
    }
    bool Switch(Body b,ToolKind kind){
        if(b.Out||!b.Has(kind)||kind==b.Weapon||b.Handling==ToolState.Switching||b.Handling==ToolState.Firing)return false;
        b.Handling=ToolState.Switching;b.SwitchTo=kind;b.FinishAt=Frame+Steps(Config.SwitchSeconds);
        b.AcceptedAt=Frame;b.LastAcceptance="Switch to "+kind;return true;
    }
    internal bool RequestSwitch(Body b,ToolKind kind){return Switch(b,kind);}
    int Capacity(Body b){return b.Weapon!=ToolKind.Rifle?Config.RpgMagazine:IsCounter&&Round.Flies[b.RifleId-1].Gear<2?Math.Min(8,Config.RifleMagazine):Config.RifleMagazine;}
    internal bool RequestReload(Body b){
        int cap=Capacity(b);
        if(b.Out||b.Handling==ToolState.Reloading||b.Handling==ToolState.Switching||b.Handling==ToolState.Firing||b.Loaded>=cap||b.Stock==0)return false;
        b.Handling=ToolState.Reloading;b.FinishAt=Frame+Steps(b.Weapon==ToolKind.Rifle?Config.RifleReload:Config.RpgReload);
        b.AcceptedAt=Frame;b.LastAcceptance="Reload "+b.Weapon;return true;
    }
    internal void FinishAction(Body b){
        if(b.Out||Frame<b.FinishAt)return;
        if(b.Handling==ToolState.Switching){b.Weapon=b.SwitchTo;b.Switches++;}
        if(b.Handling==ToolState.Reloading){
            if(b.Weapon==ToolKind.Rifle){int n=Math.Min(b.RifleStock,Capacity(b)-b.RifleLoaded);b.RifleStock-=n;b.RifleLoaded+=n;}
            else {int n=Math.Min(b.RpgStock,Config.RpgMagazine-b.RpgLoaded);b.RpgStock-=n;b.RpgLoaded+=n;}
            b.Reloads++;
        }
        b.Handling=b.Loaded==0&&b.Stock==0?ToolState.Empty:ToolState.Ready;
    }
    double Obstruction(V3 a,V3 b){
        if(IsDust)return DustMap.Data.Ray(a,b);
        if(IsTrench)return Trench.Ray(a,b,0);
        double t=1;
        if(b.Z<0&&a.Z>=0)t=a.Z/(a.Z-b.Z);
        if(IsCity)foreach(var lot in City.Lots)t=Math.Min(t,lot.Ray(a,b,0));
        return t;
    }
    // Continuous overlap of a moving tag point and a moving spherical game collider.
    internal static double SweptTouch(V3 a,V3 b,V3 oldCenter,V3 newCenter){
        var p=Minus(a,oldCenter);var v=Minus(Minus(b,a),Minus(newCenter,oldCenter));
        double aa=v.X*v.X+v.Y*v.Y+v.Z*v.Z,bb=p.X*v.X+p.Y*v.Y+p.Z*v.Z;
        double c=p.X*p.X+p.Y*p.Y+p.Z*p.Z-.74*.74;
        if(c<=0)return 0;if(aa<1e-12||bb>=0)return 2;
        double d=bb*bb-aa*c;if(d<0)return 2;
        double t=(-bb-Math.Sqrt(d))/aa;return t>=0&&t<=1?t:2;
    }
    int FirstBody(int owner,V3 a,V3 end,bool swept,ref double t){
        int victim=-1;
        for(int j=0;j<Bodies.Length;j++){
            if(!Opponent(owner,j))continue;
            var center=Center(Bodies[j]);double hit=SweptTouch(a,end,swept&&previousCenters!=null?previousCenters[j]:center,center);
            if(hit<t){t=hit;victim=j;}
        }
        return victim;
    }
    void Tag(ArenaShot shot,int j,double power,double[] damage,int[] hits,double[] gain){
        if(IsCounter&&damage[j]+Bodies[j].Damage<Config.DamageLimit){
            double dealt=Math.Min(power*(Round.Flies[j].Shield?.5:1),Config.DamageLimit-Bodies[j].Damage-damage[j]);
            Round.Flies[j].LastEnemy=shot.Owner;Round.Flies[shot.Owner].Contribution+=dealt;Round.Flies[shot.Owner].Dealt(j,dealt);
        }
        CreditDamage(j,shot.Credit,Math.Min(power,Config.DamageLimit-Bodies[j].Damage-damage[j]));damage[j]+=power;hits[j]++;Bodies[shot.Owner].Hits++;
        var owner=Bodies[shot.Owner];
        if(!owner.Out&&owner.Respawns==shot.Life)gain[shot.Owner]+=Config.HitReward;
    }
    internal bool FireTool(int i,int j,double[] damage,int[] hits,double[] gain){
        var b=Bodies[i];
        if(b.Out||!b.Has(b.Weapon)||j<0||j>=Bodies.Length||!Opponent(i,j)||b.Handling!=ToolState.Ready||b.Loaded<=0||Frame<(b.Weapon==ToolKind.Rifle?b.RifleReady:b.RpgReady))return false;
        if(Dist(b,Bodies[j])>7.1||!Visible(b,Bodies[j]))return false;
        var start=Center(b);var mount=MountPoint(b);var end=Center(Bodies[j]);var direction=Minus(end,mount);double distance=Length(direction);
        if(distance<.001||Obstruction(start,mount)<1)return false;
        var origin=Between(mount,end,Math.Min(1.27/distance,.72));
        if(Obstruction(mount,origin)<1)return false;
        // A near overlap catches a tag at the first body as it leaves the mount.
        double near=1;int touching=FirstBody(i,mount,origin,false,ref near);
        if(touching>=0)origin=Between(mount,origin,near);
        var shot=new ArenaShot{Owner=i,Life=b.Respawns,Number=++ShotNumber,Match=MatchId,Kind=b.Weapon,Born=Frame,
            X=origin.X,Y=origin.Y,Z=origin.Z,FromX=origin.X,FromY=origin.Y,FromZ=origin.Z};
        shot.Credit=IsControl?Origin(i,shot.Number):null;
        if(b.Weapon==ToolKind.Rifle){
            b.RifleLoaded--;b.RifleShots++;b.RifleReady=Frame+Steps(Config.RifleInterval);
            double t=Obstruction(origin,end);int victim=touching>=0?touching:FirstBody(i,origin,end,false,ref t);if(touching>=0)t=0;var p=Between(origin,end,t);
            shot.X=p.X;shot.Y=p.Y;shot.Z=p.Z;shot.Expires=Frame+5;
            if(victim>=0&&(!IsCounter||Brains[i].Random01()<Accuracy(i)))Tag(shot,victim,IsCounter?new[]{16.0,23,34}[Round.Flies[i].Gear]:Config.RifleDamage,damage,hits,gain);
        }else{
            b.RpgLoaded--;b.RpgShots++;b.RpgReady=Frame+Steps(Config.RpgReload);
            double speed=8/distance;shot.DX=direction.X*speed;shot.DY=direction.Y*speed;shot.DZ=direction.Z*speed;shot.Expires=Frame+85;
            shot.BubbleTravelLeft=Length(Minus(end,origin));
        }
        Shots.Add(shot);if(b.Flight==FlightState.Grounded)b.GroundShots++;else{b.AirShots++;if(b.Weapon==ToolKind.Rifle)b.AirRifleShots++;else b.AirRpgShots++;}
        b.Handling=ToolState.Firing;b.FinishAt=Frame+7;b.TaggedAt=Frame;b.AcceptedAt=Frame;b.LastAcceptance="Fired "+b.Weapon+" at fly "+(j+1);
        if(!IsCounter&&b.Loaded+b.Stock==0)RemoveTool(i,b.Weapon);
        return true;
    }
    internal void AdvanceShots(double[] damage,int[] hits,double[] gain){
        for(int k=Shots.Count-1;k>=0;k--){
            var shot=Shots[k];
            if(shot.Expires<=Frame||shot.Match!=MatchId){Shots.RemoveAt(k);continue;}
            if(shot.Kind!=ToolKind.RPG||shot.Impact||shot.Born==Frame)continue;
            var from=new V3(shot.X,shot.Y,shot.Z);var end=new V3(from.X+shot.DX*Dt,from.Y+shot.DY*Dt,from.Z+shot.DZ*Dt);
            bool pop=false;
            if(shot.BubbleTravelLeft.HasValue){
                double step=Length(Minus(end,from)),left=shot.BubbleTravelLeft.Value;
                pop=step>=left;
                if(pop&&step>0)end=Between(from,end,left/step);
                shot.BubbleTravelLeft=Math.Max(0,left-step);
            }
            double wall=Obstruction(from,end),t=wall;int victim=FirstBody(shot.Owner,from,end,true,ref t);
            var pos=Between(from,end,t);shot.X=pos.X;shot.Y=pos.Y;shot.Z=pos.Z;
            if(!pop&&wall==1&&victim<0)continue;
            shot.Impact=true;shot.Expires=Frame+BubbleRingTicks;
            // Sample just on the incoming side of a surface to avoid an ambiguous point exactly on its face.
            var near=Between(from,pos,.995);
            bool scored=false;
            for(int j=0;j<Bodies.Length;j++)if(Opponent(shot.Owner,j)){
                var target=Center(Bodies[j]);double d=Length(Minus(target,pos));
                if(d<=Config.SplashRadius&&Obstruction(near,target)>=1){
                    Tag(shot,j,Config.RpgDamage*(1-.45*d/Config.SplashRadius),damage,hits,gain);
                    scored=true;
                }
            }
            if(scored)Bodies[shot.Owner].RpgScoringShots++;
        }
    }
    void EquipmentStep(int i,double[] damage,int[] hits,double[] gain){
        var b=Bodies[i];FinishAction(b);
        if(b.Out||b.Spent||Frame<b.NextIntent||b.Handling==ToolState.Switching||b.Handling==ToolState.Firing)return;
        b.NextIntent=Frame+8;
        var brain=Brains[i];var s=brain.Signal;
        b.FireIntent=s[2]+s[3]+.65*s[4]+.12*Approach(s,brain.Gain,Config);
        b.ReloadIntent=s[0]+s[1]+s[4];b.ChoiceIntent=s[2]+s[3]+.35*s[5];
        if(!b.Has(b.Weapon)){Switch(b,b.Weapon==ToolKind.Rifle?ToolKind.RPG:ToolKind.Rifle);return;}
        if(b.Handling==ToolState.Reloading){
            if(b.Target>=0&&b.ChoiceIntent>.08&&(Frame/8+i)%23==0&&brain.Random01()<.28){
                if(b.Weapon==ToolKind.Rifle&&b.RpgLoaded>0)Switch(b,ToolKind.RPG);
                else if(b.Weapon==ToolKind.RPG&&b.RifleLoaded>0)Switch(b,ToolKind.Rifle);
            }
            return;
        }
        if(b.Loaded==0){
            if(b.ReloadIntent>.035)RequestReload(b);
            return;
        }
        if(b.Target<0)return;
        // An equipped, loaded bubble gets a chance to fire before another preference draw.
        if(b.Weapon==ToolKind.Rifle&&b.RpgLoaded+b.RpgStock>0&&Frame>=b.RpgReady&&
            (Frame/8+i)%4==0&&b.ChoiceIntent>.05&&brain.Random01()<Clamp(.45+.5*b.ChoiceIntent,.45,.80)){
            Switch(b,ToolKind.RPG);return;
        }
        if(b.FireIntent>.08)FireTool(i,b.Target,damage,hits,gain);
    }
}
}
