using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace FlyWireArena {
// First-person spectating, as in round-based tactical shooters: the camera sits in the watched fly's head and
// turns to the opponent it is aiming at. A crosshair opens up while the fly walks or flies (its shots are less
// accurate then), a hit marker flashes when it lands a hit and the screen edges flash red when it is hit.
// V toggles the view, dragging looks around and R recenters the look. A knocked-out fly falls back to the chase camera.
// Written for C# 5: Build.cmd uses the .NET Framework compiler.
internal sealed partial class ArenaView {
    public bool FirstPerson;
    const double EyeHeight=2.0,FirstPersonFov=1.05;
    double fpYaw,fpPitch,lookYaw,lookPitch,crossGap=3;int fpWatched=-1;
    int markerFly=-1,markerHits;long markerUntil;

    internal void ToggleFirstPerson(){
        FirstPerson=!FirstPerson;
        if(FirstPerson){Follow=true;lookYaw=lookPitch=0;fpWatched=-1;}
        Invalidate();
    }
    void Look(double dx,double dy){lookYaw=City.Wrap(lookYaw-dx);lookPitch=World.Clamp(lookPitch-dy,-1.0,1.0);}

    /// <summary>Eye and look point inside the watched fly's head. False when the fly is out, so the chase camera takes over.</summary>
    bool FirstPersonEye(Sample s,Body[] positions,double elapsed,out V3 eye,out V3 look){
        eye=look=new V3();
        if(Selected<0||Selected>=positions.Length||s.Bodies[Selected].Out)return false;
        var b=s.Bodies[Selected];var p=positions[Selected];
        double yaw=p.Angle,pitch=-.06;
        int t=b.Target;
        if(t>=0&&t<positions.Length&&t!=Selected&&!s.Bodies[t].Out){
            var o=positions[t];double x=o.X-p.X,y=o.Y-p.Y,flat=Math.Sqrt(x*x+y*y);
            if(flat>.3){yaw=Math.Atan2(y,x);pitch=Math.Atan2(o.Z+.85-(p.Z+EyeHeight),flat);}
        }
        if(fpWatched!=Selected){fpWatched=Selected;fpYaw=yaw;fpPitch=pitch;}
        else{double blend=1-Math.Exp(-elapsed*10);fpYaw+=City.Wrap(yaw-fpYaw)*blend;fpPitch+=(pitch-fpPitch)*blend;}
        var anchor=new V3(p.X,p.Y,p.Z+1.34);
        var head=new V3(p.X+.18*Math.Cos(p.Angle),p.Y+.18*Math.Sin(p.Angle),p.Z+EyeHeight);
        double clear=Clearance(s.Config.Map,anchor,head);
        if(clear<1){clear*=.9;head=new V3(anchor.X+(head.X-anchor.X)*clear,anchor.Y+(head.Y-anchor.Y)*clear,anchor.Z+(head.Z-anchor.Z)*clear);}
        double a=fpYaw+lookYaw,e=World.Clamp(fpPitch+lookPitch,-1.3,1.3);
        eye=head;look=new V3(head.X+Math.Cos(a)*Math.Cos(e),head.Y+Math.Sin(a)*Math.Cos(e),head.Z+Math.Sin(e));
        return true;
    }
    static double Clearance(ArenaMap map,V3 from,V3 to){
        if(map==ArenaMap.Dust2)return DustMap.Data.Ray(from,to);
        if(map==ArenaMap.Trenches)return Trench.Ray(from,to,.1);
        if(map==ArenaMap.SmallCity&&!City.Clear(from,to,.1)){double safe=1;foreach(var lot in City.Lots)safe=Math.Min(safe,lot.Ray(from,to,.1));return safe;}
        return 1;
    }

    void DrawFirstPersonOverlay(Graphics g,Sample s){
        var b=s.Bodies[Selected];
        int since=s.Frame-b.StruckAt;
        if(since>=0&&since<15){
            int alpha=(int)(120*(1-since/15.0));
            using(var path=new GraphicsPath()){
                path.AddEllipse(-Width*.25f,-Height*.25f,Width*1.5f,Height*1.5f);
                using(var brush=new PathGradientBrush(path)){
                    brush.CenterColor=Color.FromArgb(0,190,25,15);brush.SurroundColors=new[]{Color.FromArgb(alpha,190,25,15)};
                    brush.FocusScales=new PointF(.55f,.55f);g.FillRectangle(brush,0,0,Width,Height);
                }
            }
        }
        bool steady=b.Flight==FlightState.Grounded&&(s.Round!=null&&Selected<s.Round.Flies.Length?!s.Round.Flies[Selected].Moving:Math.Abs(b.Speed)<.05);
        crossGap+=((steady?3:9)-crossGap)*.25;
        float cx=Width/2f,cy=Height/2f,gap=(float)crossGap,len=7,th=2;
        Color line=Color.FromArgb(240,95,235,125),edge=Color.FromArgb(170,0,0,0);
        Arm(g,edge,cx-gap-len-1,cy-th/2-1,len+2,th+2);Arm(g,edge,cx+gap-1,cy-th/2-1,len+2,th+2);
        Arm(g,edge,cx-th/2-1,cy-gap-len-1,th+2,len+2);Arm(g,edge,cx-th/2-1,cy+gap-1,th+2,len+2);
        Arm(g,line,cx-gap-len,cy-th/2,len,th);Arm(g,line,cx+gap,cy-th/2,len,th);
        Arm(g,line,cx-th/2,cy-gap-len,th,len);Arm(g,line,cx-th/2,cy+gap,th,len);
        if(markerFly!=Selected){markerFly=Selected;markerHits=b.Hits;}
        else if(b.Hits>markerHits){markerHits=b.Hits;markerUntil=Now+200;}
        else if(b.Hits<markerHits)markerHits=b.Hits;
        if(Now<markerUntil){
            float near=gap+3,far=gap+10;
            for(int k=0;k<4;k++){float sx=k%2==0?1:-1,sy=k<2?1:-1;
                Ink.Line(g,Color.White,2,new PointF(cx+sx*near,cy+sy*near),new PointF(cx+sx*far,cy+sy*far));}
        }
    }
    static void Arm(Graphics g,Color c,float x,float y,float w,float h){using(var brush=new SolidBrush(c))g.FillRectangle(brush,x,y,w,h);}
}
}
