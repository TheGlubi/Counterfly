using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Linq;

namespace FlyWireArena {
internal static class CityArt {
    public const int A=0x54a7a0,B=0xdda950;
    public static readonly List<Mesh> Blocks=new List<Mesh>();
    public static readonly Mesh Streets=Build(),Disk=Chamber(),FlyBody=Biped.BodyMesh();
    static Mesh Chamber(){var m=new Mesh();m.Ring(0,0,13.6,13.6,0,0xc4cbb8);m.Ring(0,0,13.6,.55,.03,0x7c8976);
        for(int i=2;i<=12;i+=2)m.Ring(0,0,i,.035,.01,0xacb79e);return m;}
    public static readonly Mesh[] Wings=Enumerable.Range(0,17).Select(FlyModel.Wings).ToArray();
    public static readonly Mesh[] Badges={Badge(A,false),Badge(B,true)};
    static Mesh Badge(int color,bool split){
        var m=new Mesh();m.Ellipsoid(-.02,0,1.04,.38,.33,.14,color);
        m.Flat(-.18,-.045,.30,.09,1.181,0x292c29);
        if(split)m.Flat(-.18,.095,.27,.07,1.173,0x292c29);return m;
    }
    static void Facade(Mesh m,Lot b,int side,int trim){
        bool alongX=side<2;double lo=alongX?b.Left:b.Bottom,hi=alongX?b.Right:b.Top;
        double plane=side==0?b.Bottom-.014:side==1?b.Top+.014:side==2?b.Left-.014:b.Right+.014;
        Func<double,double,V3> p=(u,z)=>alongX?new V3(u,plane,z):new V3(plane,u,z);
        Action<double,double,double,double,int> pane=(u,v,z,h,col)=>m.Quad(p(u,z),p(v,z),p(v,h),p(u,h),col);
        int n=Math.Max(3,(int)((hi-lo)/1.05));double step=(hi-lo)/n;
        for(int k=0;k<n;k++){
            double u=lo+(k+.17)*step,v=lo+(k+.81)*step;
            pane(u,v,.12,1.38,k==n/2?0x44544f:0x436469);
            pane(u,v,1.55,1.82,trim);
            for(double z=2.08;z+.52<b.Height;z+=.88)pane(u,v,z,z+.53,(k+side)%3==0?0xdcc5a0:0x687c7b);
            if(b.Style==0){
                // Striped canvas fascia on the market hall, kept flush with the solid facade.
                for(int stripe=0;stripe<4;stripe++){double u0=lo+(k+stripe*.25)*step;
                    pane(u0,u0+step*.235,1.40,1.54,stripe%2==0?0xe7d8ba:0x975744);}
            }
            if(b.Style==1)pane(u+.1*step,v-.1*step,.48,.57,0xc7b685);
            if(b.Style==2)pane(lo+k*step,lo+(k+.08)*step,1.91,b.Height-.12,0xbda782);
        }
    }
    static Mesh Build(){var m=new Mesh();
        m.Flat(-43,-29,86,58,-.16,0x79877c);m.Flat(-42,-28,84,56,0,0xb5b9ad);
        for(int sign=-1;sign<=1;sign+=2){
            m.Flat(-40,sign*15.5-1.2,80,2.4,.005,0xa9b2ac);
            for(int x=-38;x<40;x+=3)m.Flat(x,sign*15.5,1.25,.08,.014,0xe9dcb5);
            m.Flat(sign*28.4-.7,-25,1.4,50,.007,0xaeafa2);
            for(int y=-23;y<25;y+=3)m.Flat(sign*28.4,y,.07,1.05,.016,0xe7d8b3);
        }
        // A paved square between four streets with a pair of crosswalks on each side.
        m.Flat(-6.35,-6.35,12.7,12.7,.012,0xd6c9ac);
        for(int i=-6;i<=6;i++){m.Flat(i,-6.3,.025,12.6,.020,0xc4b89f);m.Flat(-6.3,i,12.6,.025,.020,0xc4b89f);}
        for(int side=-1;side<=1;side+=2){
            double sx=side*27;int team=side<0?A:B;
            m.Flat(sx-2.8,-6.6,5.6,13.2,.012,side<0?0xa0b8b9:0xc6b0a1);
            for(int k=-3;k<=3;k++)m.Flat(sx-1.1,k*1.8,.14,.75,.021,team);
            for(int row=-1;row<=1;row+=2){
                for(int k=0;k<7;k++)m.Flat(side*6.95-.48,row*4.8+(k-3)*.35,.96,.18,.032,0xf2eada);
                for(int k=0;k<4;k++)m.Flat(side*(9+k*1.9)-.4,row*5.2,.85,.07,.024,0xe6dfc3);
            }
        }
        var ground=m;
        foreach(var b in City.Lots){m=new Mesh();Blocks.Add(m);
            int[] walls={0xc1977c,0xc4c5ae,0xb49d88,0xc8b8a0};
            int[] roofs={0xb07f68,0x849e93,0x9d8d82,0xaf9c7b};
            int[] trims={0x9c5141,0x627e72,0x65777c,0xb17f42};
            double w=b.Right-b.Left,d=b.Top-b.Bottom;
            m.Flat(b.Left-.39,b.Bottom-.39,w+.78,d+.78,.03,0xe4dbbf);
            m.Box(b.Left,b.Bottom,b.Right,b.Top,.031,b.Height,walls[b.Style],roofs[b.Style]);
            // Parapet and skylight details lie on the roof plane, within the solid envelope.
            m.Flat(b.Left+.14,b.Bottom+.14,w-.28,d-.28,b.Height+.006,0xd6cbb1);
            m.Flat(b.Left+.29,b.Bottom+.29,w-.58,d-.58,b.Height+.014,roofs[b.Style]);
            for(int k=0;k<3;k++)m.Flat(b.Left+.63+k*.49,b.Top-1.35,.40,.8,b.Height+.022,0x718780);
            m.Flat(b.Right-1.32,b.Bottom+.65,.72,.64,b.Height+.022,0xcfbfaa);
            for(int face=0;face<4;face++)Facade(m,b,face,trims[b.Style]);
        }return ground;
    }
}
internal sealed partial class ArenaView {
    readonly StreetView street=new StreetView();readonly Body equipmentPose=new Body();
    internal readonly ChaseRig Rig=new ChaseRig();
    readonly Stopwatch renderClock=Stopwatch.StartNew();double lastRender;
    public void Recenter(){Follow=true;Rig.Recenter();lookYaw=lookPitch=0;Invalidate();}
    public void Orbit(double dx,double dy){var now=Session.Latest;
        if(Follow&&FirstPerson&&Selected<now.Bodies.Length&&!now.Bodies[Selected].Out)Look(dx*.8,dy*.8);
        else if(Follow)Rig.Orbit(dx,dy);else {yaw+=dx;tilt=World.Clamp(tilt+dy,.18,1.49);}Invalidate();}
    public void ZoomView(double factor){if(Follow)Rig.Zoom(1/factor);else zoom=World.Clamp(zoom*factor,.55,5);Invalidate();}
    static Color TeamColor(int team){return Color.FromArgb(Mesh.RGB(team==0?CityArt.A:CityArt.B));}
    readonly Dictionary<int,Mesh> rings=new Dictionary<int,Mesh>();Mesh pointArt;ArenaMap paintedMap;ArenaMode paintedMode;double paintedRadius;int paintedZone;
    static Mesh CaptureArt(bool control,bool trench,int zone,double radius){var floor=new Mesh();
        double ground=trench?Trench.Height(0):0;
        if(control){floor.Ring(0,0,City.PointRadius+.13,.55,ground+.04,0x413d34);floor.Ring(0,0,City.PointRadius,.28,ground+.043,zone);floor.Ring(0,0,City.PointRadius-.25,.05,ground+.044,zone,true);
            floor.Ring(0,0,1.12,.095,ground+.047,zone);floor.Flat(-.32,-.48,.16,.96,ground+.05,zone);floor.Flat(-.32,.32,.66,.16,ground+.05,zone);floor.Flat(-.32,-.48,.66,.16,ground+.05,zone);floor.Ring(0,0,City.PointRadius,.042,ground+City.PointTop,zone,true);
            for(int k=0;k<8;k++){double a=k*Math.PI/4,x=City.PointRadius*Math.Cos(a),y=City.PointRadius*Math.Sin(a);
                floor.Strut(new V3(x,y,ground+.045),new V3(x,y,ground+City.PointTop),.025,zone);}}
        else floor.Ring(0,0,radius,radius,.05,0xadb78a);
        return floor;
    }
    void DrawStreets(Graphics g,Sample s){
        bool trench=s.Config.Map==ArenaMap.Trenches,city=s.Config.Map==ArenaMap.SmallCity,control=s.Config.Mode==ArenaMode.CityControlPoint,lab=s.Config.Mode==ArenaMode.ScrollLab;
        var positions=DisplayPoses(s);Body selected=positions[Selected];double now=renderClock.Elapsed.TotalSeconds;
        bool fp=false;V3 fpEye=new V3(),fpLook=new V3();double frameTime=Math.Min(.1,Math.Max(.001,now-lastRender));
        // Following cameras hide other flies right at the lens: within 1.8 units in first person, and in the chase
        // view anywhere in the near half of the camera arm, where they would cover the watched fly.
        V3 camera=new V3();bool close=false;double hide=1.8;
        if(Follow&&FirstPerson&&FirstPersonEye(s,positions,frameTime,out fpEye,out fpLook)){
            fp=true;Rig.Focus=new V3(selected.X,selected.Y,selected.Z+1.34);camera=fpEye;close=true;
            street.Begin(Width,Height,fpEye,fpLook,FirstPersonFov);street.StaticScenery(s.Config.Map,false,fpEye,fpLook,FirstPersonFov,0,0);
        }else if(Follow){
            Rig.Update(selected,Selected,city,frameTime,trench,s.Config.Map==ArenaMap.Dust2);camera=Rig.Eye;close=true;
            hide=World.Clamp(.55*City.Distance(Rig.Eye,Rig.Focus),1.8,5);
            street.Begin(Width,Height,Rig.Eye,Rig.Focus,.91);street.StaticScenery(s.Config.Map,false,Rig.Eye,Rig.Focus,.91,0,0);
        }else{
            double fit=(s.Config.Map==ArenaMap.Dust2?2.5:city?1:trench?.75:lab?.42:.33)*Math.Max(101,148/Math.Max(1,(double)Width/Height)),d=fit/zoom;
            var eye=new V3(-Math.Sin(yaw)*d*Math.Cos(tilt),d*Math.Cos(yaw)*Math.Cos(tilt),d*Math.Sin(tilt));
            var look=new V3(0,0,.3);street.Begin(Width,Height,eye,look,.91,panX,panY);
            street.StaticScenery(s.Config.Map,true,eye,look,.91,panX,panY);
        }
        lastRender=now;
        int zone=s.Control.InsideA>0&&s.Control.InsideB==0?CityArt.A:s.Control.InsideB>0&&s.Control.InsideA==0?CityArt.B:0xf1dfad;
        if(control||s.Config.Mode==ArenaMode.Competition){
            if(paintedMap!=s.Config.Map||paintedZone!=zone||paintedMode!=s.Config.Mode||paintedRadius!=s.Config.PatchRadius||pointArt==null){
                paintedMap=s.Config.Map;paintedZone=zone;paintedRadius=s.Config.PatchRadius;paintedMode=s.Config.Mode;
                pointArt=CaptureArt(control,trench,zone,s.Config.PatchRadius);
            }street.Draw(pointArt);
        }
        if(s.Round!=null){
            var markers=new Mesh();var r=s.Round;
            for(int k=0;k<2;k++){var site=s.Config.RoundMap.ObjectiveRegions[k];double z=s.Config.Map==ArenaMap.Dust2?DustMap.Data.Floor(site.X,site.Y,site.Z):s.Config.Map==ArenaMap.Trenches?Landscape.Height(site.X,site.Y):0;
                markers.Ring(site.X,site.Y,site.Radius,.075,z+.04,k==0?0x54a7a0:0xdda950,true);}
            if(r.Token==BombState.Dropped||r.Token==BombState.Planted){
                markers.Ellipsoid(r.X,r.Y,r.Z+.36,.35,.35,.31,0xefbd64);markers.Ring(r.X,r.Y,.67,.08,r.Z+.07,0xf5dd99);}
            if(r.Phase==RoundPhase.Result&&r.Activated&&r.Reason=="Bomb expired"){
                double pulse=.5+.5*Math.Sin(s.Time*6);markers.Ring(r.X,r.Y,1+2*pulse,.10,r.Z+.18,0xffdc88,true);}
            foreach(var loot in r.Drops)markers.Box(loot.X-.2,loot.Y-.13,loot.X+.2,loot.Y+.13,loot.Z+.04,loot.Z+.27,0x547c78,0xead5a0);
            street.Draw(markers);
        }
        if(lab){var watched=s.Phones[Selected];street.Draw(DoomArt.WallScreen(watched.Phone?watched.Cat:-1,(int)(s.Time*3)&3));}
        KitArt.DrawPickups(street,s);KitArt.Effects(street,s,DisplayLagSeconds);
        for(int i=0;i<s.Bodies.Length;i++){if(s.Bodies[i].Out||fp&&i==Selected)continue;
            int tint=(control||s.Round!=null)?(s.Bodies[i].Team==0?CityArt.A:CityArt.B):Ink.Accent[i%12].ToArgb();
            int key=(tint&0xffffff)|(i==Selected?1<<24:0);Mesh ring;
            if(!rings.TryGetValue(key,out ring)){ring=new Mesh();ring.Ring(.07,.06,.98,.98,.032,0x5c5146);
                ring.Ring(0,0,i==Selected?1.35:1.06,i==Selected?.09:.045,.050,tint);rings[key]=ring;}
            street.Fly(ring,positions[i],i,0,1,Math.Min(0,s.Bodies[i].LocalGround-positions[i].Z));
            if(s.Phones!=null&&s.Frame<s.Phones[i].LockUntil)street.Fly(DoomArt.LockRing(s.Time),positions[i],i,0,1,Math.Min(0,s.Bodies[i].LocalGround-positions[i].Z));}
        var culled=new bool[s.Bodies.Length];
        for(int i=0;i<s.Bodies.Length;i++){var b=s.Bodies[i];int down=s.Frame-b.DownAt;if(b.Out&&(down<0||down>14)||fp&&i==Selected)continue;
            // In first person the opponent being aimed at always stays visible; behind the fly, anything at the lens goes.
            if(close&&i!=Selected&&!(fp&&i==s.Bodies[Selected].Target)&&City.Distance(camera,new V3(positions[i].X,positions[i].Y,positions[i].Z+1.0))<hide){culled[i]=true;continue;}
            Func<int,int,double> pulse=(stamp,span)=>World.Clamp(1-(s.Frame-stamp)/(double)span);
            double tag=pulse(b.TaggedAt,9),hit=pulse(b.StruckAt,11),returned=pulse(b.ReturnedAt,15);
            double lean=.40*tag-.31*hit+.032*b.VerticalSpeed,squash=b.Out?Math.Max(.08,1-down/14.0):1-.17*hit-.32*returned;
            double lift=b.Out?0:.11*tag+.21*Math.Sin(returned*Math.PI);
            Biped.Draw(street,positions[i],s,i,lean,squash,lift,DisplayLagSeconds);
            int wing=b.Flight==FlightState.Grounded||b.Out?0:1+((int)((s.Time-DisplayLagSeconds)*65)+i*3)%16;
            street.Fly(CityArt.Wings[wing],positions[i],i,lean,squash,lift);
            double handle=b.Handling==ToolState.Switching||b.Handling==ToolState.Reloading?.13*Math.Sin((s.Time-DisplayLagSeconds)*6):0;
            if(!lab&&(s.Phones==null||!s.Phones[i].Phone))KitArt.Equipment(street,equipmentPose,positions,s,i,lean,squash,lift,handle);
            if(b.Team>=0)street.Fly(CityArt.Badges[b.Team],positions[i],i,lean,squash,lift+.71);}
        if(fp)KitArt.ViewModel(street,s,Selected,fpEye,fpLook,s.Time-DisplayLagSeconds);
        Timing.BeginPresent();street.Present(g,ClientSize);Timing.EndPresent();if(BodyTargets.Length!=s.Bodies.Length){BodyTargets=new RectangleF[s.Bodies.Length];nameTargets=new Rectangle[s.Bodies.Length];}
        if(s.Round!=null)for(int k=0;k<2;k++){var site=s.Config.RoundMap.ObjectiveRegions[k];PointF point;
            double h=s.Config.Map==ArenaMap.Dust2?DustMap.Data.Floor(site.X,site.Y,site.Z):s.Config.Map==ArenaMap.Trenches?Landscape.Height(site.X,site.Y):0;
            if(street.Marker(new V3(site.X,site.Y,h+.25),ClientSize,out point))Ink.Label(g,k==0?"A":"B",subtitle,Ink.Amber,point.X,point.Y);}
        var tags=new List<Rectangle>(); // Give the selected animal first choice of label position.
        foreach(var p in s.Sites){
            PointF pt;if(p.State!=PickupState.Available||!street.Marker(p.Grip,ClientSize,out pt))continue;
            if(Follow&&City.Distance(p.Grip,Rig.Focus)>9)continue;
            var r=new Rectangle((int)pt.X-19,(int)pt.Y+7,39,17);
            FillRect(g,Ink.Dark,r.X,r.Y,r.Width,r.Height);
            System.Windows.Forms.TextRenderer.DrawText(g,p.Kind.ToString(),small,r,p.Kind==ToolKind.RPG?Ink.Amber:Ink.Green,System.Windows.Forms.TextFormatFlags.HorizontalCenter);
        }
        for(int order=0;order<s.Bodies.Length;order++){int i=(order+Selected)%s.Bodies.Length;var b=positions[i];PointF pt;
            BodyTargets[i]=RectangleF.Empty;nameTargets[i]=Rectangle.Empty;
            if(fp&&i==Selected||culled[i])continue;
            if(!s.Bodies[i].Out){
                PointF body;double size;
                if(street.BodyMarker(new V3(b.X,b.Y,b.Z+.85),ClientSize,out body,out size)){
                    float rx=(float)Math.Max(8,size*1.1),ry=(float)Math.Max(7,size*.74);
                    BodyTargets[i]=new RectangleF(body.X-rx,body.Y-ry,rx*2,ry*2);
                }
            }
            if(s.Bodies[i].Out||!street.Marker(new V3(b.X,b.Y,b.Z+2.90),ClientSize,out pt))continue;
            if(s.Frame-s.Bodies[i].BiteAt<=12)Ink.Label(g,"Bite!",subtitle,Ink.Amber,pt.X+11,pt.Y-34);
            if(Follow&&i!=Selected&&City.Distance(new V3(b.X,b.Y,0),Rig.Focus)>=8)continue;
            string id=Vibes.Name(i);int tagW=Math.Max(46,System.Windows.Forms.TextRenderer.MeasureText(id,small).Width+10);
            var r=new Rectangle((int)pt.X-tagW/2,(int)pt.Y-23,tagW,19);
            if(tags.Exists(other=>other.IntersectsWith(r)))continue;
            tags.Add(r);nameTargets[i]=r;
            Color col=(control||s.Round!=null||lab)?TeamColor(s.Bodies[i].Team):Ink.Accent[i%12];
            PhoneTag(g,s,i,r);
            using(var brush=new SolidBrush(i==Selected?col:Ink.Dark))g.FillRectangle(brush,r);
            System.Windows.Forms.TextRenderer.DrawText(g,id,small,r,i==Selected?Ink.Dark:col,System.Windows.Forms.TextFormatFlags.HorizontalCenter|System.Windows.Forms.TextFormatFlags.VerticalCenter|System.Windows.Forms.TextFormatFlags.NoPadding);
        }
        if(fp)DrawFirstPersonOverlay(g,s);
        DrawMatchHud(g,s);
    }
}
}
