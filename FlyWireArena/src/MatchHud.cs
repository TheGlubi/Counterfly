using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace FlyWireArena {
internal static class MapCard {
    public static string Name(ArenaMap map){return map==ArenaMap.ScrollRoom?"Scroll Lab":map==ArenaMap.Dust2?"Dust II":map==ArenaMap.Trenches?"Silt Crossing":map==ArenaMap.SmallCity?"Market Square":"Observation Chamber";}
    public static string Description(ArenaMap map){return map==ArenaMap.ScrollRoom?"Ten flies, ten big phones. Pick a fly and train its algorithm: like, skip, search, binge or touch grass. What it learns follows it into Bomb Defusal.":map==ArenaMap.Trenches?"Recessed timber walks rise to one muddy crossing. Two outer lanes connect the team bases.":map==ArenaMap.SmallCity?"Shopfront alleys and open boulevards meet at the market square.":"A round observation floor for food competition and contact matches.";}
    public static Bitmap Preview(ArenaMap map){
        var bmp=new Bitmap(220,110);
        using(var g=Graphics.FromImage(bmp))using(var render=new StreetView()){
            double scale=map==ArenaMap.Chamber?.37:1;
            var eye=new V3(-20*scale,50*scale,45*scale);var focus=new V3(0,0,0);
            render.Begin(220,110,eye,focus,.92);render.StaticScenery(map,false,eye,focus,.92,0,0);render.Present(g,bmp.Size);
        }return bmp;
    }
}
internal sealed partial class ArenaView {
    static void FillRect(Graphics g,Color c,int x,int y,int w,int h){using(var brush=new SolidBrush(c))g.FillRectangle(brush,x,y,w,h);}
    void DrawMatchHud(Graphics g,Sample s){
        var cfg=s.Config;var b=s.Bodies[Selected];var f=s.Roster[Selected];
        bool control=cfg.Mode==ArenaMode.CityControlPoint;
        Color bg=Color.FromArgb(246,32,38,36);
        int width=Math.Min(416,Width-24),mid=(Width-width)/2;
        Action<string,Font,Color,int,int,int,int> center=(text,font,color,x,y,w,h)=>
            System.Windows.Forms.TextRenderer.DrawText(g,text,font,new Rectangle(x,y,w,h),color,
            System.Windows.Forms.TextFormatFlags.HorizontalCenter|System.Windows.Forms.TextFormatFlags.VerticalCenter|System.Windows.Forms.TextFormatFlags.NoPadding);
        if(s.Round!=null){DrawCounterHud(g,s);return;}
        if(cfg.Mode==ArenaMode.ScrollLab){DrawLabHud(g,s);return;}
        if(control){
            FillRect(g,bg,mid,16,width,72);int side=width/3;
            FillRect(g,Ink.Green,mid,16,side,3);FillRect(g,Ink.Amber,mid+width-side,16,side,3);
            center("Teal team",small,Ink.Green,mid,24,side,20);center("Amber team",small,Ink.Amber,mid+width-side,24,side,20);
            center(s.Control.Score(0,cfg).ToString("0.0"),head,Ink.Text,mid,46,side,32);
            center(s.Control.Score(1,cfg).ToString("0.0"),head,Ink.Text,mid+width-side,46,side,32);
            center(TimeSpan.FromSeconds(Math.Ceiling(Math.Max(0,cfg.CitySeconds-s.Time))).ToString(@"mm\:ss"),head,Ink.Text,mid+side,22,width-side*2,34);
            string point=s.Control.Status.Replace("Team A","Teal").Replace("Team B","Amber");
            center(point,subtitle,Ink.Muted,mid+side,58,width-side*2,23);
        }
        bool manual=Ink.Manual(f);
        var central=s.Sites[s.Sites.Length-1];
        int stripWidth=Math.Min(236,width),stripX=(Width-stripWidth)/2,stripY=control?88:15;
        FillRect(g,bg,stripX,stripY,stripWidth,22);
        center("Central RPG · "+central.Status(s.Frame),small,Ink.Amber,stripX,stripY,stripWidth,21);
        string cond=b.Out?(control?"Respawn in "+(Math.Max(0,b.ReturnFrame-s.Frame)*World.Dt).ToString("0.0")+" s":"Out"):"Condition "+(100-b.Damage).ToString("0")+" / 100";
        int sy=Height-110;
        string warning=b.HidingWarning;
        if(b.Out&&b.BurstAt==b.DownAt+1)warning="Burst after 10 s of hiding";
        if(warning!=""){
            FillRect(g,bg,16,sy-34,Math.Min(Width-32,380),32);
            Ink.Label(g,warning,subtitle,Ink.Amber,33,sy-29);
        }
        FillRect(g,bg,16,sy,Math.Min(Width-32,380),94);
        FillRect(g,b.Team==1?Ink.Amber:Ink.Green,16,sy,4,94);
        Ink.Label(g,Ink.FlyName(Selected,b.Team),subtitle,Ink.Text,33,sy+9);
        Ink.Label(g,(Follow&&FirstPerson?"First person":Follow?"Following":"Overview")+" · "+(b.Out?"Out":b.Flight==FlightState.Grounded?"Grounded":"Flying")+" · "+cond,small,Ink.Muted,33,sy+39);
        string status=b.Spent?"Empty · contact":b.Handling==ToolState.Ready?"":b.Handling.ToString();
        string gear=b.Spent?"Unarmed — Bite":!b.Has(b.Weapon)?"Drawing "+(b.Has(ToolKind.RPG)?"RPG":"Rifle"):
            b.Weapon+"   Loaded "+b.Loaded+"   Reserve "+b.Stock+"   "+status;
        if(!b.Out&&s.Frame-b.BiteAt<=12)gear+="   ·   Bite!";
        Ink.Label(g,gear,small,Ink.Amber,33,sy+65);
        if(manual)Ink.Label(g,"◆ Manual",small,Ink.Amber,268,sy+10);
        if(s.Result!=""){FillRect(g,Ink.Dark,mid,Height/2-22,width,46);Ink.Label(g,s.Result,subtitle,Ink.Text,mid+14,Height/2-7);}
    }
}
}
