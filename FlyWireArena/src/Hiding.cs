using System;

namespace FlyWireArena {
public sealed partial class Body {
    public int IdleTicks,BurstAt=-10000;
    public double BurstX,BurstY,BurstZ,OwnTravelX,OwnTravelY,OwnTravelZ;
    public double HidingAlarm {get{return World.Clamp((IdleTicks*World.Dt-2)/5);}}
    public string HidingWarning {
        get{return !Out&&IdleTicks>=150?"Hiding · burst in "+(Math.Ceiling((World.HideLimit-IdleTicks)/5.0)/10).ToString("0.0")+" s":"";}
    }
    public void ResetEngagement(){
        IdleTicks=0;OwnTravelX=OwnTravelY=OwnTravelZ=0;
    }
}
internal sealed partial class World {
    internal const int HideLimit=500;

    V3 RallyPoint(int i){
        return IsControl?objectiveWaypoints[i]:new V3(0,0,0);
    }
    internal void RespondToAlarm(int i){
        var b=Bodies[i];double urgency=b.HidingAlarm*Roster[i].Arousal.Effective;
        if(urgency<.30||b.Target>=0||Brains[i].Signal[0]+Brains[i].Signal[1]<.01)return;
        if(IsControl)b.Action="Take point";
        else {
            b.Action="Approach";
            b.Angle+=Clamp(City.Wrap(Math.Atan2(-b.Y,-b.X)-b.Angle),-.18,.18);
        }
        b.Speed=Math.Max(b.Speed,urgency*Config.WalkSpeed*Config.MovementScale*.55);
    }
    internal void TrackOwnMovement(Body b,double dx,double dy,double dz){
        // Start a new approach after a substantial retreat and a turn back.
        double dot=b.OwnTravelX*dx+b.OwnTravelY*dy+b.OwnTravelZ*dz;
        if(dot<0&&b.OwnTravelX*b.OwnTravelX+b.OwnTravelY*b.OwnTravelY+b.OwnTravelZ*b.OwnTravelZ>9)
            b.OwnTravelX=b.OwnTravelY=b.OwnTravelZ=0;
        b.OwnTravelX+=dx;b.OwnTravelY+=dy;b.OwnTravelZ+=dz;
    }
    static bool Approached(V3 here,V3 ownTravel,V3 goal){
        var delta=Minus(here,goal);
        return Length(Minus(delta,ownTravel))-Length(delta)>=.8;
    }
    bool MadeProgress(int i){
        var b=Bodies[i];var here=new V3(b.X,b.Y,b.Z);
        var own=new V3(b.OwnTravelX,b.OwnTravelY,b.OwnTravelZ);
        if(b.Target>=0){
            var seen=Bodies[b.Target];
            if(Opponent(i,b.Target)&&Visible(b,seen)&&Approached(here,own,new V3(seen.X,seen.Y,seen.Z)))return true;
        }
        var rally=RallyPoint(i);
        rally.Z=here.Z;own.Z=0;
        return Approached(here,own,rally);
    }
    internal void CheckEngagement(){
        if(Config.Mode==ArenaMode.Competition)return;
        int a=0,bTeam=0,live=0;
        foreach(var body in Bodies)if(!body.Out){live++;if(body.Team==0)a++;else bTeam++;}
        bool opposition=IsControl?a>0&&bTeam>0:live>1;
        for(int i=0;i<Bodies.Length;i++){
            var b=Bodies[i];if(b.Out)continue;
            if(!opposition||b.TaggedAt==Frame||(IsControl&&InCapture(b))||MadeProgress(i)){
                b.ResetEngagement();continue;
            }
            b.IdleTicks++;
        }
        for(int i=0;i<Bodies.Length;i++){
            var b=Bodies[i];if(b.Out||b.IdleTicks<HideLimit)continue;
            b.BurstAt=Frame+1;b.BurstX=b.X;b.BurstY=b.Y;b.BurstZ=b.Z+.65;
            if(IsControl)Book.Contributions[i].Clear();
            KnockOut(i);
            Log(i,-1,"Hiding timeout · burst");
        }
    }
}
}
