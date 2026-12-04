using System;
using System.Collections.Generic;
using System.Linq;

namespace FlyWireArena {
internal static class Trench {
    public const double HalfX=36,HalfY=23;
    public static readonly double[] Breaks={-36,-18,-7,7,18,36};
    public static readonly Lot[] Solids;
    static readonly List<Lot> raisedDetails=new List<Lot>();
    internal static List<Lot> Details{get{return raisedDetails;}}
    public static readonly CornerRoutes Routes;
    public static readonly Mesh Ground;
    public static readonly List<Mesh> Banks=new List<Mesh>();
    public static double Height(double x){return Landscape.Height(x,0);}
    static void Bank(List<Lot> all,double x,double y,double w,double d,double top,int style){
        var l=new Lot(x,y,w,d,top,style);l.Base=-4.1;all.Add(l);
    }
    static Trench(){
        var banks=new List<Lot>();
        foreach(int sign in new[]{-1,1}){
            // Earth islands split the central and outer walks. Crossings at their ends connect the lanes.
            foreach(int side in new[]{-1,1}){
                Bank(banks,side*18,sign*7.5,13,5.6,.9,0);
                Bank(banks,side*29,sign*15.7,9,8.4,1.6,1);
                Bank(banks,side*8,sign*18,15,6,.9,1);
            }
            Bank(banks,sign*34.8,0,2.4,18,.65,0);
            Bank(banks,0,sign*9.7,6.5,3.2,.65,2);
            Bank(banks,0,sign*(HalfY+.8),2*HalfX+3,1.6,1.35,3);
            Bank(banks,sign*(HalfX+.8),0,1.6,2*HalfY,1.35,3);
        }
        Solids=banks.ToArray();
        Routes=new CornerRoutes(Solids,HalfX,HalfY,Valid,PathClear);
        Ground=MakeGround();
        for(int i=0;i<Solids.Length;i++)Banks.Add(BuildBank(Solids[i],i));
    }
    public static bool Valid(double x,double y){
        return Math.Abs(x)<=HalfX-City.BodyRadius&&Math.Abs(y)<=HalfY-City.BodyRadius&&
            !Solids.Any(l=>l.Contains(x,y,City.BodyRadius));
    }
    static bool PathClear(V3 a,V3 b,double pad){
        a.Z=b.Z=0;
        foreach(var lot in Solids)if(lot.Ray(a,b,pad)<1)return false;
        return true;
    }
    public static double Ray(V3 a,V3 b,double pad){
        double best=1;
        foreach(var lot in Solids)best=Math.Min(best,lot.Ray(a,b,pad));
        if(Math.Max(a.Z,b.Z)+pad>.6)foreach(var piece in raisedDetails)best=Math.Min(best,piece.Ray(a,b,pad));
        return Math.Min(best,Landscape.Ray(a,b,pad));
    }
    public static void Move(Body b,double dx,double dy){
        if(Valid(b.X+dx,b.Y))b.X+=dx;
        if(Valid(b.X,b.Y+dy))b.Y+=dy;
        b.Z=Landscape.Height(b.X,b.Y);
    }
    public static V3 Slot(int team,int slot){
        double x=(team==0?-1:1)*(26+2.5*(slot/6));double y=(slot%6-2.5)*2.15;return new V3(x,y,Landscape.Height(x,y));
    }
    public static bool Spawn(Body[] bodies,int i,int team,out V3 p){
        for(int k=0;k<18;k++){p=Slot(team,(i%6+k)%18);if(!Valid(p.X,p.Y))continue;
            bool free=true;for(int j=0;j<bodies.Length;j++)if(j!=i&&bodies[j]!=null&&!bodies[j].Out&&City.Distance(p,new V3(bodies[j].X,bodies[j].Y,0))<1.72){free=false;break;}
            if(free)return true;}
        p=new V3();return false;
    }
    public static bool InPoint(Body b){
        double z=b.Z-Height(0);return !b.Out&&z>=0&&z<=City.PointTop&&b.X*b.X+b.Y*b.Y<=City.PointRadius*City.PointRadius;
    }
    static void Strip(Mesh m,double l,double b,double r,double t,double lift,int color){
        m.Quad(new V3(l,b,Landscape.Height(l,b)+lift),new V3(r,b,Landscape.Height(r,b)+lift),new V3(r,t,Landscape.Height(r,t)+lift),new V3(l,t,Landscape.Height(l,t)+lift),color);
    }
    static Mesh MakeGround(){
        var m=new Mesh();var rng=new Random(1917);
        // Broken meadow and a few wind-bent trunks continue beyond the visible lip of the playfield.
        Landscape.MeshInto(m);
        for(int k=0;k<42;k++){
            double x=rng.NextDouble()*132-66,y=rng.NextDouble()*108-54;
            if(Math.Abs(x)<40&&Math.Abs(y)<27)continue;
            double ground=Landscape.Height(x,y),h=2.6+4*rng.NextDouble();var root=new V3(x,y,ground);var fork=new V3(x+.4,y+.32,ground+h*.66);
            m.Strut(root,fork,.32,0x49483c);m.Strut(fork,new V3(x+.25,y+.55,ground+h),.20,0x4f4d3e);
            m.Strut(fork,new V3(x-1.02,y+.68,ground+h*.91),.15,0x514f40);
            m.Strut(new V3(x+.33,y+.25,ground+h*.54),new V3(x+1.46,y+.16,ground+h*.78),.16,0x4c493c);
        }

        for(int k=0;k<550;k++){
            double x=rng.NextDouble()*70-35,y=rng.NextDouble()*44-22,w=.12+rng.NextDouble()*.8;
            Strip(m,x,y,x+w,y+.07,.014,k%3==0?0x574a41:0x88725f);
        }
        // Duckboard ribbons follow the ramp plane exactly.
        foreach(double lane in new[]{-12.5,0,12.5})for(double x=-32;x<32;x+=.73){
            if(Math.Abs(x)<5.3&&lane==0)continue;
            double width=lane==0?2.35:1.65;
            Strip(m,x,lane-width,x+.66,lane+width,.035,0x493e35);
            Strip(m,x+.045,lane-width+.06,x+.60,lane+width-.07,.045,rng.Next(2)==0?0x937b5e:0x9f8666);
            if((int)Math.Abs(x)%3==0)Strip(m,x+.12,lane+.2,x+.18,lane+width-.16,.055,0x715b49);
        }
        foreach(int side in new[]{-1,1}){
            double x=side*26;Strip(m,x-.28,-6.3,x+.28,6.3,.065,side<0?CityArt.A:CityArt.B);
        }
        return m;
    }
    static Mesh BuildBank(Lot l,int index){
        var m=new Mesh();double w=l.Right-l.Left,d=l.Top-l.Bottom,h=l.Height;
        m.Box(l.Left,l.Bottom,l.Right,l.Top,l.Base,h,0x665044,0x88846a);
        m.Flat(l.Left+.06,l.Bottom+.06,w-.12,d-.12,h+.015,0x47483c);
        m.Flat(l.Left+.16,l.Bottom+.16,w-.32,d-.32,h+.023,l.Style==3?0x766f58:0x89876a);
        if(l.Style==3)return m;
        // Revetment boards are flush with the earth face. Posts lie within the solid envelope.
        for(int face=0;face<4;face++){
            bool along=face<2;double lo=along?l.Left:l.Bottom,hi=along?l.Right:l.Top;
            double plane=face==0?l.Bottom:face==1?l.Top:l.Left;if(face==3)plane=l.Right;
            Func<double,double,V3> p=(u,z)=>along?new V3(u,plane+(face==0?-.012:.012),z):new V3(plane+(face==2?-.012:.012),u,z);
            for(double z=-3.1;z<h-.4;z+=.49)
                m.Quad(p(lo+.1,z),p(hi-.1,z),p(hi-.1,z+.42),p(lo+.1,z+.42),((int)((z+4)*2)+face)%2==0?0x624f42:0x77604d);
            for(double u=lo+.38;u<hi-.26;u+=2.4){
                var a=p(u,-3.1);var b=p(u,h-.12);m.Strut(a,b,.12,0x423b33);}
        }
        // Low sandbag courses sit inside the bank footprint.
        bool longX=w>=d;double length=longX?w:d;int n=Math.Max(2,(int)(length/1.45));
        for(int side=-1;side<=1;side+=2)for(int i=0;i<n;i++){
            double t=(i+.5)/n,x=longX?l.Left+w*t:(side<0?l.Left+.43:l.Right-.43),y=longX?(side<0?l.Bottom+.43:l.Top-.43):l.Bottom+d*t;
            double sx=longX?length/n*.47:.39,sy=longX?.39:length/n*.47;
            raisedDetails.Add(new Lot(x,y,2*sx,2*sy,h+.31,0){Base=h});
            m.Box(x-sx,y-sy,x+sx,y+sy,h+.03,h+.30,0x5f5946,0xb0a383);
            m.Flat(x-sx+.06,y-sy+.05,2*sx-.12,2*sy-.1,h+.31,(i+index)%3==0?0xa29474:0xbeb092);
        }
        if(l.Style==2){
            double x=(l.Right+l.Left)/2,y=(l.Top+l.Bottom)/2;
            m.Box(x-.09,y-.09,x+.09,y+.09,h,h+3.0,0x393a31,0x655343);
            var a=new V3(x,y,h+2.95);var tip=new V3(x+1.9,y+.20,h+2.40);var end=new V3(x,y,h+1.88);
            m.Tri(a,tip,end,0xe7d4a5);m.Strut(a,tip,.034,0x494737);
            raisedDetails.Add(new Lot(x,y,.18,.18,h+3.0,0){Base=h});
        }
        if(l.Style==1){double x=(l.Left+l.Right)/2,y=(l.Bottom+l.Top)/2;
            // The nearby open earth contains a depression cut into the collision mesh.
            raisedDetails.Add(new Lot(x+2,y+.70,.38,.38,h+2.60,0){Base=h});
            m.Box(x+1.81,y+.51,x+2.19,y+.89,h,h+2.60,0x494135,0x91785c);
            m.Strut(new V3(x+2,y+.7,h+2.05),new V3(x+1.49,y+.76,h+2.39),.075,0x4e493c);

        }
        return m;
    }
}
internal sealed partial class World {
    bool Place(int i,int team,out V3 p){int side=Config.SwapBases?1-team:team;return IsTrench?Trench.Spawn(Bodies,i,side,out p):City.Spawn(Bodies,i,side,out p);}
    internal bool InCapture(Body b){return IsTrench?Trench.InPoint(b):City.InPoint(b);}
    void MoveBody(Body b,double x,double y){if(IsTrench)Trench.Move(b,x,y);else City.Move(b,x,y);}
    bool Visible(Body a,Body b){
        var p=new V3(a.X,a.Y,a.Z+.5);var q=new V3(b.X,b.Y,b.Z+.5);
        return IsDust?DustMap.Data.Ray(p,q)>=1:IsTrench?Trench.Ray(p,q,0)>=1:!IsCity||City.Clear(p,q,0);
    }
}
}
