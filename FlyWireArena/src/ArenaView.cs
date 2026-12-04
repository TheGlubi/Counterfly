using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace FlyWireArena {
internal static class Ink {
    public static readonly Color Text=C("E5D9BE"),Muted=C("C2C0A9"),Paper=C("272E2B"),Green=C("69B9AF");
    public static readonly Color Dark=C("202624"),Panel=C("303935"),Edge=C("617069"),Amber=C("DDA950");
    static float Scale(){using(var g=Graphics.FromHwnd(IntPtr.Zero))return Math.Max(1,Math.Min(1.13f,g.DpiX/96f));}
    public static readonly float FontScale=Scale();
    public static string FlyName(int i,int team){return Vibes.Name(i)+(team<0?"":team==0?" · Teal team":" · Amber team");}
    public static bool Manual(Individual f){return f.Appetitive.Active.Mode!=InterventionMode.Natural||f.Arousal.Active.Mode!=InterventionMode.Natural||f.Appetitive.Pending!=null||f.Arousal.Pending!=null;}
    public static void Primary(Button b){b.BackColor=Green;b.ForeColor=Dark;b.FlatAppearance.BorderColor=Green;b.FlatAppearance.MouseOverBackColor=C("95CFC3");b.FlatAppearance.MouseDownBackColor=C("4F9D94");}
    public static readonly Color[] Accent={C("BD4E32"),C("387A8A"),C("A47529"),C("6C6097"),C("358460"),C("BF6987"),C("5D80BB"),C("AA733E"),C("7A8750"),C("A65857"),C("308E94"),C("816849")};
    public static Color C(string hex){return ColorTranslator.FromHtml("#"+hex);}
    public static Font Font(float sz,bool bold=false){return new Font("Segoe UI",sz*1.42f*FontScale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    public static void Label(Graphics g,string s,Font f,Color c,float x,float y){using(var b=new SolidBrush(c))g.DrawString(s,f,b,x,y);}
    public static void Line(Graphics g,Color c,float w,PointF a,PointF b){using(var p=new Pen(c,w))g.DrawLine(p,a,b);}
    public static void Fill(Graphics g,Color c,PointF[] points){using(var b=new SolidBrush(c))g.FillPolygon(b,points);}
}
struct V3 {public double X,Y,Z;public V3(double x,double y,double z){X=x;Y=y;Z=z;}}
internal sealed partial class ArenaView : Control {
    public Session Session; public int Selected;public bool Follow; public event Action<int> Pick;
    double yaw=-.24,tilt=.82,zoom=1,panX,panY;
    Point drag,down;bool moving; public long Paints;public readonly PaintMeter Timing=new PaintMeter();
    readonly Font small=Ink.Font(8,true), head=Ink.Font(18,true), subtitle=Ink.Font(9);
    Rectangle[] nameTargets=new Rectangle[0];
    internal RectangleF[] BodyTargets=new RectangleF[0];
    internal int PickAt(Point point){
        for(int i=0;i<nameTargets.Length;i++)if(nameTargets[i].Contains(point))return i;
        double best=double.MaxValue;int target=-1;
        for(int i=0;i<BodyTargets.Length;i++){
            var r=BodyTargets[i];if(!r.Contains(point))continue;
            double x=(point.X-r.Left)/r.Width-.5,y=(point.Y-r.Top)/r.Height-.5;
            double distance=x*x+y*y;if(distance<best && distance<=.25){best=distance;target=i;}
        }
        return target;
    }
    public string RenderQuality {get{return street.Description;}}
    public int EdgeSamples {get{return street.Quality;}set{street.Quality=value;Invalidate();}}
    double DisplayLagSeconds;Body[] poses;
    Body[] DisplayPoses(Sample snap){
        DisplayLagSeconds=0;if(snap.Previous==null||Session.Paused||snap.Result!="")return snap.Bodies;
        double elapsed=Stopwatch.GetTimestamp()-snap.Published;
        double blend=World.Clamp(elapsed/Math.Max(1,snap.Published-snap.PreviousTick));
        DisplayLagSeconds=World.Dt*(1-blend);
        if(poses==null||poses.Length!=snap.Bodies.Length)poses=new Body[snap.Bodies.Length];
        for(int i=0;i<poses.Length;i++){var cur=snap.Bodies[i];var prev=snap.Previous[i];var p=poses[i]??(poses[i]=new Body());
            double t=cur.Out!=prev.Out||cur.Respawns!=prev.Respawns?1:blend;
            p.X=prev.X+(cur.X-prev.X)*t;p.Y=prev.Y+(cur.Y-prev.Y)*t;p.Z=prev.Z+(cur.Z-prev.Z)*t;
            p.Angle=prev.Angle+City.Wrap(cur.Angle-prev.Angle)*t;
        }
        return poses;
    }
    public ArenaView(Session s) {
        Session=s;Dock=DockStyle.Fill;DoubleBuffered=true;ResizeRedraw=true;BackColor=Ink.C("E9ECE2");
        MouseDown+=(o,e)=>{Focus();down=drag=e.Location;moving=false;Capture=true;};
        MouseUp+=(o,e)=>{Capture=false;if(e.Button==MouseButtons.Left&&!moving){
            if(MenuClick(e.Location))return;
            int selected=PickAt(e.Location);if(selected>=0&&Pick!=null)Pick(selected);
        }};
        MouseMove+=(o,e)=>{if(!Capture)return;int dx=e.X-drag.X,dy=e.Y-drag.Y;
            if(Math.Abs(e.X-down.X)+Math.Abs(e.Y-down.Y)>3)moving=true;
            if(moving && e.Button==MouseButtons.Left)Orbit(dx*.009,dy*.006);
            else if(moving&&!Follow){panX+=dx;panY+=dy;}drag=e.Location;Invalidate();};
        MouseWheel+=(o,e)=>{ZoomView(Math.Pow(1.15,e.Delta/120.0));};
    }
    public void Home(){panX=panY=0;yaw=-.24;tilt=.82;zoom=1;Follow=false;FirstPerson=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);if(Width<=0||Height<=0)return;var snap=Session.Latest;Selected=Math.Min(Selected,snap.Bodies.Length-1);
        Timing.Enter();street.Window=Handle;
        try{DrawStreets(e.Graphics,snap);}catch(System.Runtime.InteropServices.COMException err){street.Fallback(err);DrawStreets(e.Graphics,snap);}
        Timing.Leave();Paints++;
    }
    protected override void Dispose(bool disposing){if(disposing){street.Dispose();small.Dispose();head.Dispose();subtitle.Dispose();}base.Dispose(disposing);}
}
}
