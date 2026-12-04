using System;
using System.Collections.Generic;
using System.Linq;

namespace FlyWireArena {
public enum ArenaMap { Chamber=0, SmallCity=1, Trenches=2, Dust2=3, ScrollRoom=4 }
internal struct Lot {
    public double Left,Right,Bottom,Top,Height,Base;
    public int Style;
    public Lot(double x,double y,double w,double d,double h,int style) {
        Left=x-w/2;Right=x+w/2;Bottom=y-d/2;Top=y+d/2;Height=h;Style=style;Base=0;
    }
    static bool Slab(double a,double delta,double lo,double hi,ref double enter,ref double exit) {
        if(Math.Abs(delta)<1e-9)return a>=lo && a<=hi;
        double u=(lo-a)/delta,v=(hi-a)/delta;
        enter=Math.Max(enter,Math.Min(u,v));exit=Math.Min(exit,Math.Max(u,v));return enter<=exit;
    }
    public double Ray(V3 a,V3 b,double pad) {
        double t=0,end=1;
        if(Slab(a.X,b.X-a.X,Left-pad,Right+pad,ref t,ref end) &&
           Slab(a.Y,b.Y-a.Y,Bottom-pad,Top+pad,ref t,ref end) &&
           Slab(a.Z,b.Z-a.Z,Base-pad,Height+pad,ref t,ref end))return t;
        return 1;
    }
    public bool Contains(double x,double y,double radius) {
        return x>Left-radius&&x<Right+radius&&y>Bottom-radius&&y<Top+radius;
    }
}
internal sealed class CornerRoutes {
    readonly V3[] corners,goals;readonly double[][] cost;
    readonly Func<V3,V3,double,bool> clear;
    public V3 Goal(int i){return goals[i%12];}
    public CornerRoutes(Lot[] lots,double hx,double hy,Func<double,double,bool> valid,Func<V3,V3,double,bool> visible){
        clear=visible;
        var nodes=new List<V3>();
        foreach(var b in lots)foreach(double x in new[]{b.Left-1.15,b.Right+1.15})
            foreach(double y in new[]{b.Bottom-1.15,b.Top+1.15}){
                double cx=World.Clamp(x,-hx+City.BodyRadius,hx-City.BodyRadius);
                double cy=World.Clamp(y,-hy+City.BodyRadius,hy-City.BodyRadius);
                if(valid(cx,cy))nodes.Add(new V3(cx,cy,.5));
            }
        corners=nodes.ToArray();
        var links=new double[corners.Length,corners.Length];
        for(int i=0;i<corners.Length;i++)for(int j=0;j<i;j++)
            links[i,j]=links[j,i]=clear(corners[i],corners[j],City.BodyRadius+.06)?City.Distance(corners[i],corners[j]):double.PositiveInfinity;
        goals=new V3[12];cost=new double[12][];
        for(int k=0;k<12;k++){
            double angle=(k%6)*Math.PI/3+(k<6?0:Math.PI/6);
            var goal=new V3(2.8*Math.Cos(angle),2.8*Math.Sin(angle),.5);
            goals[k]=goal;var dist=new double[corners.Length];var done=new bool[corners.Length];
            for(int i=0;i<dist.Length;i++)dist[i]=clear(corners[i],goal,City.BodyRadius+.06)?City.Distance(corners[i],goal):double.PositiveInfinity;
            for(int round=0;round<dist.Length;round++){
                int best=-1;for(int i=0;i<dist.Length;i++)if(!done[i]&&(best<0||dist[i]<dist[best]))best=i;
                if(best<0||double.IsInfinity(dist[best]))break;
                done[best]=true;for(int j=0;j<dist.Length;j++)dist[j]=Math.Min(dist[j],dist[best]+links[best,j]);
            }
            cost[k]=dist;
        }
    }
    public V3 Waypoint(Body b,int i){
        var from=new V3(b.X,b.Y,.5);var goal=goals[i%12];
        // A retreat or a crowd can leave a legal center inside the planner's
        // extra clearance margin. Allow that fly to leave the wall shoulder.
        double pad=clear(from,from,City.BodyRadius+.06)?City.BodyRadius+.06:City.BodyRadius-1e-6;
        if(clear(from,goal,pad))return goal;
        double shortest=double.PositiveInfinity;V3 next=from;
        for(int k=0;k<corners.Length;k++){
            double leg=City.Distance(from,corners[k]);if(leg<.09)continue;
            double d=leg+cost[i%12][k];
            if(d<shortest&&clear(from,corners[k],pad)){shortest=d;next=corners[k];}
        }
        return next;
    }
}
internal static class City {
    public const double HalfX=42,HalfY=28,BodyRadius=.84,PointRadius=4.8,PointTop=1.35;
    public static readonly Lot[] Lots;
    static readonly CornerRoutes routes;
    static City() {
        var lots=new List<Lot>();
        for(int side=-1;side<=1;side+=2){
            lots.Add(new Lot(side*10.5,0,4.8,4.8,3.4,0));
            for(int row=-1;row<=1;row+=2){
                lots.Add(new Lot(side*4,row*10.2,5.1,4.7,3.3,1));
                lots.Add(new Lot(side*11,row*10,4.7,5,4.4,2));
                lots.Add(new Lot(side*17.6,row*10.1,4,4.8,3.0,3));
            }
        }
        // The historic market stays at fly scale. Outer streets connect both depots
        // to the north and south boulevards and back through the original square.
        for(int side=-1;side<=1;side+=2){
            lots.Add(new Lot(side*20,0,4.0,4.0,3.0,0));
            lots.Add(new Lot(side*32.6,0,4.4,5,3.6,2));
            lots.Add(new Lot(side*38.3,0,2.8,4.2,2.7,3));
            for(int row=-1;row<=1;row+=2){
                lots.Add(new Lot(side*24.3,row*10.1,5,5.4,3.6,1));
                lots.Add(new Lot(side*31.7,row*10,4.7,5.6,4.4,2));
                lots.Add(new Lot(side*38.1,row*10,3.3,4.5,3.0,3));
                for(int k=0;k<5;k++)
                    lots.Add(new Lot(side*(4+7.9*k),row*(20.7+(k%2)*.55),5+(k%2)*.5,5.2,3.0+(k%3)*.65,(k+1)%4));
            }
        }
        Lots=lots.ToArray();
        routes=new CornerRoutes(Lots,HalfX,HalfY,Valid,Clear);
    }
    public static double Distance(V3 a,V3 b){double x=a.X-b.X,y=a.Y-b.Y;return Math.Sqrt(x*x+y*y);}
    public static bool Clear(V3 a,V3 b,double pad){double l=Math.Min(a.X,b.X)-pad,r=Math.Max(a.X,b.X)+pad,lo=Math.Min(a.Y,b.Y)-pad,hi=Math.Max(a.Y,b.Y)+pad;
        foreach(var lot in Lots)if(lot.Left<=r&&lot.Right>=l&&lot.Bottom<=hi&&lot.Top>=lo&&lot.Ray(a,b,pad)<1)return false;return true;}
    public static bool Valid(double x,double y){
        if(Math.Abs(x)>HalfX-BodyRadius||Math.Abs(y)>HalfY-BodyRadius)return false;
        foreach(var b in Lots)if(b.Contains(x,y,BodyRadius))return false;return true;
    }
    public static V3 Goal(int i){return routes.Goal(i);}
    public static V3 Waypoint(Body b,int i){return routes.Waypoint(b,i);}
    public static void Move(Body b,double dx,double dy){
        // Axis sweeps slide along the same solid footprints used by the renderer.
        double x=World.Clamp(b.X+dx,-HalfX+BodyRadius,HalfX-BodyRadius);
        if(Valid(x,b.Y))b.X=x;
        double y=World.Clamp(b.Y+dy,-HalfY+BodyRadius,HalfY-BodyRadius);
        if(Valid(b.X,y))b.Y=y;
    }
    public static bool InPoint(Body b){return !b.Out && b.Z>=0 && b.Z<=PointTop && b.X*b.X+b.Y*b.Y<=PointRadius*PointRadius;}
    public static V3 SpawnSlot(int team,int slot){
        return new V3((team==0?-1:1)*(25+2*(slot/6)),(slot%6-2.5)*2.2,0);
    }
    public static bool Spawn(Body[] bodies,int i,int team,out V3 at){
        for(int j=0;j<18;j++){
            at=SpawnSlot(team,(i%6+j)%18);if(!Valid(at.X,at.Y))continue;
            bool occupied=false;
            for(int k=0;k<bodies.Length;k++)if(k!=i&&bodies[k]!=null&&!bodies[k].Out&&
                Distance(at,new V3(bodies[k].X,bodies[k].Y,0))<1.72){occupied=true;break;}
            if(!occupied)return true;
        }
        at=new V3();return false;
    }
    public static double Wrap(double angle){return Math.Atan2(Math.Sin(angle),Math.Cos(angle));}
}
public sealed class ControlState {
    public int TicksA,TicksB,InsideA,InsideB;
    public string Status {get{return InsideA>0?(InsideB>0?"Contested":"Team A holds"):InsideB>0?"Team B holds":"Neutral";}}
    public ControlState Copy(){return (ControlState)MemberwiseClone();}
    public double Score(int team,Settings s){return (team==0?TicksA:TicksB)*World.Dt*s.PointsPerSecond;}
}
internal sealed partial class World {
    readonly V3[] objectiveWaypoints;
    public ControlState Control=new ControlState();
    public int Watched;public bool Chase;
    public bool IsControl {get{return Config.Mode==ArenaMode.CityControlPoint;}}
    public bool IsTrench {get{return Config.Map==ArenaMap.Trenches;}}
    public bool IsCity {get{return Config.Map==ArenaMap.SmallCity;}}
    internal bool Opponent(int i,int j) {
        return i!=j&&!Bodies[j].Out&&(IsCounter?Bodies[i].Team!=Bodies[j].Team:(!IsControl||Config.FriendlyFire||Bodies[i].Team!=Bodies[j].Team));
    }
    void SteerObjective(Body b,int i) {
        if(b.Action!="Take point")return;
        V3 next=objectiveWaypoints[i];
        double angle=Math.Atan2(next.Y-b.Y,next.X-b.X);
        b.Angle+=Clamp(City.Wrap(angle-b.Angle),-.18,.18);
        // A local low-level path follower executes only a neural objective selection.
        b.Speed*=Clamp(Math.Cos(City.Wrap(angle-b.Angle)),0,1);
        if(City.Distance(new V3(b.X,b.Y,0),City.Goal(i))<.82){b.Speed=0;b.Action="Hold point";}
    }
    internal void KnockOut(int i) {
        var b=Bodies[i];if(b.Out)return;
        RemoveTool(i,ToolKind.Rifle);RemoveTool(i,ToolKind.RPG);b.SeenPickup=-1;b.ClaimIntent=b.SeenInstance=0;
        PayKnockout(i);b.DownAt=Frame;b.Out=true;CancelActions(b);b.Action="Out";b.Speed=0;b.Target=-1;
        if(IsControl){b.Knockouts++;b.ReturnFrame=Frame+1+(int)Math.Ceiling(Config.RespawnSeconds/Dt);}
        Log(i,-1,IsControl?"Waiting to respawn":"Unable to continue");
    }
    internal void ResolveControl(double[] gain) {
        if(Ended||Frame==Book.ResolvedFrame)return;Book.ResolvedFrame=Frame;
        int prevA=Control.InsideA,prevB=Control.InsideB;
        Control.InsideA=Control.InsideB=0;
        int holders=0;
        for(int i=0;i<Bodies.Length;i++){
            var b=Bodies[i];if(!InCapture(b))continue;
            if(b.Team==0)Control.InsideA++;else Control.InsideB++;
            holders|=1<<i;Book.Flies[i].Occupied++;
        }
        if((prevA>0)!=(Control.InsideA>0)||(prevB>0)!=(Control.InsideB>0))Log(-1,-1,Control.Status);
        int owner=-1;
        if(Control.InsideA>0&&Control.InsideB==0){Control.TicksA++;owner=0;}
        if(Control.InsideB>0&&Control.InsideA==0){Control.TicksB++;owner=1;}
        ScoreTick(owner,holders,gain);
        bool reached=Control.Score(0,Config)+1e-10>=Config.TargetScore||Control.Score(1,Config)+1e-10>=Config.TargetScore;
        if(reached || Frame>=Config.CitySeconds*50){
            Ended=true;Settle();
            string winner=Control.TicksA==Control.TicksB?"Draw":Control.TicksA>Control.TicksB?"Team A wins":"Team B wins";
            Result=winner+"  /  "+(reached?"target reached":"time limit");Log(-1,-1,Result);return;
        }
    }
    internal void AdvanceRespawns(){
        for(int i=0;i<Bodies.Length;i++){
            var b=Bodies[i];if(!b.Out||Frame<b.ReturnFrame)continue;V3 slot;
            if(!Place(i,b.Team,out slot)){
                if(b.Action!="Spawn blocked"){b.Action="Spawn blocked";Log(i,-1,b.Action);}continue;
            }
            b.X=slot.X;b.Y=slot.Y;b.Z=slot.Z;b.ReturnedAt=Frame;b.Angle=(b.Team==0)!=Config.SwapBases?0:Math.PI;b.Out=false;b.Respawns++;
            b.Energy=Config.StartEnergy;b.Damage=b.Fatigue=b.Noci=b.Positive=b.Negative=b.Speed=b.Turn=0;
            b.Target=-1;b.NextHit=b.NextDecision=Frame;b.ReturnFrame=0;b.Action="Rest";Array.Clear(b.Cue,0,6);
            Refill(b,i);Brains[i].ResetTransient();Roster[i].ClearReadings();Log(i,-1,"Respawned at team base");
        }
    }
}
}
