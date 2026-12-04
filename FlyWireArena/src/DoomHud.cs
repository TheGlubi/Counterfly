using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace FlyWireArena {
// Doomscrolling on screen: the watched fly's phone (FlyTube Shorts, drawn from the short's category and
// seed), its dopamine tank, lock-in toasts, the name tags' status line and the Scroll Lab's HUD.
internal sealed partial class ArenaView {
    /// <summary>Shows the watched fly's phone in Bomb Defusal (P toggles it).</summary>
    internal bool PhoneView=true;
    static Font phoneBig,phoneMid,phoneSmall,phoneBold;static int phoneFontWidth;
    /// <summary>Phone text scales with the phone: a short is laid out in tenths of the screen width.</summary>
    static void PhoneFonts(float width){
        int key=(int)Math.Round(width/8);if(key==phoneFontWidth&&phoneBig!=null)return;phoneFontWidth=key;
        foreach(var f in new[]{phoneBig,phoneMid,phoneSmall,phoneBold})if(f!=null)f.Dispose();
        float u=key*8/10f;
        phoneBig=new Font("Segoe UI",Math.Max(10,u*1.25f),FontStyle.Bold,GraphicsUnit.Pixel);phoneMid=new Font("Segoe UI",Math.Max(8,u*.62f),FontStyle.Bold,GraphicsUnit.Pixel);
        phoneSmall=new Font("Segoe UI",Math.Max(7,u*.5f),FontStyle.Regular,GraphicsUnit.Pixel);phoneBold=new Font("Segoe UI",Math.Max(7,u*.5f),FontStyle.Bold,GraphicsUnit.Pixel);
    }
    readonly List<KeyValuePair<Rectangle,Action>> labTargets=new List<KeyValuePair<Rectangle,Action>>();
    string labNote="";long labNoteUntil;

    // ---------- name tags ----------
    void PhoneTag(Graphics g,Sample s,int i,Rectangle tag){
        if(s.Phones==null)return;var p=s.Phones[i];string text;Color c;
        if(s.Frame<p.LockUntil){text="LOCKED IN";c=HudGold;}
        else if(p.Phone){text="scrolling";c=Fade(HudInk,215);}
        else if(s.Frame<p.GrassUntil){text="touching grass";c=Ink.Green;}
        else return;
        float w=g.MeasureString(text,hudTiny).Width+8;
        Box(g,Fade(Color.Black,150),tag.X+tag.Width/2f-w/2,tag.Bottom+1,w,hudTiny.Height+2);
        HudText(g,text,hudTiny,c,tag.X+tag.Width/2f,tag.Bottom+1,1);
    }

    // ---------- the phone ----------
    static GraphicsPath Rounded(RectangleF r,float radius){
        var path=new GraphicsPath();float d=Math.Max(1,radius*2);
        path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();return path;
    }
    static Color Rgb(int rgb,int alpha=255){return Color.FromArgb(alpha,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    static Color Hue(double h,double s,double v){
        h=(h%1+1)%1*6;int k=(int)h;double f=h-k,p=v*(1-s),q=v*(1-s*f),t=v*(1-s*(1-f));
        double r,gr,b;switch(k){case 0:r=v;gr=t;b=p;break;case 1:r=q;gr=v;b=p;break;case 2:r=p;gr=v;b=t;break;case 3:r=p;gr=q;b=v;break;case 4:r=t;gr=p;b=v;break;default:r=v;gr=p;b=q;break;}
        return Color.FromArgb((int)(r*255),(int)(gr*255),(int)(b*255));
    }
    static string Count(int n){return n>=1000000?(n/1000000.0).ToString("0.0")+"M":n>=1000?(n/1000.0).ToString(n>=100000?"0":"0.0")+"K":n.ToString();}
    static void Heart(Graphics g,Color c,float x,float y,float s){
        using(var b=new SolidBrush(c)){g.FillEllipse(b,x,y,s*.56f,s*.56f);g.FillEllipse(b,x+s*.44f,y,s*.56f,s*.56f);}
        Ink.Fill(g,c,new[]{P(x+s*.03f,y+s*.38f),P(x+s*.97f,y+s*.38f),P(x+s*.5f,y+s*.95f)});
    }
    static void Bubble(Graphics g,Color c,float x,float y,float s){
        using(var b=new SolidBrush(c)){g.FillEllipse(b,x,y,s,s*.8f);}Ink.Fill(g,c,new[]{P(x+s*.2f,y+s*.6f),P(x+s*.45f,y+s*.7f),P(x+s*.1f,y+s)});
    }
    static void Share(Graphics g,Color c,float x,float y,float s){
        Ink.Fill(g,c,new[]{P(x+s*.55f,y),P(x+s,y+s*.42f),P(x+s*.55f,y+s*.84f),P(x+s*.55f,y+s*.6f),P(x,y+s*.75f),P(x+s*.12f,y+s*.3f),P(x+s*.55f,y+s*.24f)});
    }
    /// <summary>The category's video, animated by time.</summary>
    static void ShortArt(Graphics g,int cat,int clip,RectangleF r,double t){
        float cx=r.X+r.Width/2,cy=r.Y+r.Height*.4f,u=r.Width/10;
        var rng=new Random(clip);
        using(var bg=new LinearGradientBrush(r,Rgb(Feed.Tint[cat]),Rgb(Mesh.Shade(Feed.Tint[cat],.45)),LinearGradientMode.Vertical))g.FillRectangle(bg,r);
        Color accent=Rgb(Feed.Accent[cat]);
        switch(cat){
            case 0:{ // lock-in edit: pulsing title over a dumbbell
                float pulse=1+.08f*(float)Math.Sin(t*7);var keep=g.Save();g.TranslateTransform(cx,cy-u*1.5f);g.ScaleTransform(pulse,pulse);
                HudText(g,"LOCK IN",phoneBig,accent,0,-phoneBig.Height/2f,1);g.Restore(keep);
                float bob=(float)Math.Abs(Math.Sin(t*2.4))*u*1.2f;
                Box(g,Rgb(0xC8CCD4),cx-u*3,cy+u*1.6f-bob,u*6,u*.35f);
                foreach(float side in new[]{-1f,1f}){Box(g,Rgb(0x50545C),cx+side*u*2.6f-u*.45f,cy+u*.9f-bob,u*.9f,u*1.75f);}
                HudText(g,"day "+(rng.Next(1,400))+" of 365",phoneMid,Fade(HudInk,200),cx,cy+u*3.2f,1);break;}
            case 1:{ // bomb tips: a little map, a route and a bomb walking it
                var a=new RectangleF(cx-u*3.6f,cy-u*3,u*2.4f,u*2.4f);var b=new RectangleF(cx+u*1.2f,cy-u*3,u*2.4f,u*2.4f);
                using(var p=new Pen(Rgb(0x6B4F2A),2)){g.DrawRectangle(p,a.X,a.Y,a.Width,a.Height);g.DrawRectangle(p,b.X,b.Y,b.Width,b.Height);}
                HudText(g,"A",phoneMid,Rgb(0x6B4F2A),a.X+a.Width/2,a.Y+a.Height/2-phoneMid.Height/2f,1);HudText(g,"B",phoneMid,Rgb(0x6B4F2A),b.X+b.Width/2,b.Y+b.Height/2-phoneMid.Height/2f,1);
                bool toB=clip%2==0;var start=P(cx,cy+u*3);var end=toB?P(b.X+b.Width/2,b.Bottom):P(a.X+a.Width/2,a.Bottom);
                using(var p=new Pen(HudRed,2.4f){DashStyle=DashStyle.Dash})g.DrawLine(p,start,end);
                float k=(float)((t*.35)%1);BombIcon(g,HudRed,start.X+(end.X-start.X)*k-u*.5f,start.Y+(end.Y-start.Y)*k-u*.6f,u,true);
                HudText(g,"TIP #"+(clip%40+1),phoneBig,Rgb(0x3A2A12),cx,cy+u*3.8f,1);break;}
            case 2:{ // brainrot: colours, bouncing faces, shaking text
                using(var bg=new SolidBrush(Hue(t*.6+clip%7*.1,.75,.95)))g.FillRectangle(bg,r);
                for(int k=0;k<6;k++){
                    float fx=r.X+(float)((rng.NextDouble()*r.Width+t*60*(k%2==0?1:-1)*(1+k*.3))%r.Width+r.Width)%r.Width;
                    float fy=r.Y+r.Height*.15f+(float)Math.Abs(Math.Sin(t*3+k))*r.Height*.45f,fs=u*(1.2f+k%3*.4f);
                    using(var b=new SolidBrush(Hue(t+k*.17,.6,1)))g.FillEllipse(b,fx-fs/2,fy-fs/2,fs,fs);
                    Box(g,Color.Black,fx-fs*.25f,fy-fs*.15f,fs*.14f,fs*.18f);Box(g,Color.Black,fx+fs*.1f,fy-fs*.15f,fs*.14f,fs*.18f);
                    Box(g,Color.Black,fx-fs*.2f,fy+fs*.18f,fs*.4f,fs*.08f);
                }
                var keep=g.Save();g.TranslateTransform(cx+(float)Math.Sin(t*31)*u*.3f,cy+u*2.2f);g.RotateTransform((float)Math.Sin(t*13)*9);
                HudText(g,clip%3==0?"BRO?!":clip%3==1?"WHAT":"OHIO",phoneBig,Color.White,0,-phoneBig.Height/2f,1);g.Restore(keep);break;}
            case 3:{ // sugar water ASMR: a glass filling drop by drop
                var glass=new RectangleF(cx-u*1.8f,cy-u*1.2f,u*3.6f,u*4.2f);float level=(float)((t*.08)%1);
                using(var b=new SolidBrush(Color.FromArgb(150,255,236,170)))g.FillRectangle(b,glass.X,glass.Bottom-glass.Height*(.2f+.7f*level),glass.Width,glass.Height*(.2f+.7f*level));
                using(var p=new Pen(Color.FromArgb(220,255,255,255),2))g.DrawRectangle(p,glass.X,glass.Y,glass.Width,glass.Height);
                for(int k=0;k<3;k++){float d=(float)((t*1.3+k/3.0)%1);using(var b=new SolidBrush(Color.FromArgb(230,255,236,170)))g.FillEllipse(b,cx-u*.25f,cy-u*4+d*u*3.4f,u*.5f,u*.7f);}
                HudText(g,"ASMR",phoneBig,Color.White,cx,cy+u*3.6f,1);break;}
            case 4:{ // fly fails: flying into a window, over and over
                var win=new RectangleF(cx+u*1.6f,cy-u*3,u*2.6f,u*4.4f);
                using(var b=new SolidBrush(Color.FromArgb(120,230,246,255)))g.FillRectangle(b,win);
                using(var p=new Pen(Color.White,2.4f)){g.DrawRectangle(p,win.X,win.Y,win.Width,win.Height);g.DrawLine(p,win.X+win.Width/2,win.Y,win.X+win.Width/2,win.Bottom);g.DrawLine(p,win.X,win.Y+win.Height/2,win.Right,win.Y+win.Height/2);}
                float k=(float)Math.Abs(Math.Sin(t*2.2));float fx=cx-u*3.2f+k*u*4.4f,fy=cy-u*.6f+(float)Math.Sin(t*9)*u*.25f;
                using(var b=new SolidBrush(Color.FromArgb(200,255,255,255))){g.FillEllipse(b,fx-u*.9f,fy-u*1.1f,u*1.1f,u*.7f);g.FillEllipse(b,fx-u*.4f,fy-u*1.2f,u*1.1f,u*.7f);}
                using(var b=new SolidBrush(Rgb(0x2B2F3A)))g.FillEllipse(b,fx-u*.8f,fy-u*.45f,u*1.6f,u*.9f);
                using(var b=new SolidBrush(Rgb(0xB0302A)))g.FillEllipse(b,fx+u*.45f,fy-u*.4f,u*.55f,u*.55f);
                if(k>.93)HudText(g,"BONK",phoneBig,Rgb(0xFFE36B),cx+u*.4f,cy-u*4.4f,1);
                HudText(g,"part "+(clip%40+2),phoneMid,Color.White,cx,cy+u*3.4f,1);break;}
            case 5:{ // rage bait: an angry take
                float shake=(float)Math.Sin(t*40)*u*.12f;
                using(var b=new SolidBrush(Rgb(0xFFE36B)))g.FillEllipse(b,cx-u*2+shake,cy-u*3.2f,u*4,u*4);
                using(var p=new Pen(Color.Black,3)){g.DrawLine(p,cx-u*1.2f+shake,cy-u*2.2f,cx-u*.3f+shake,cy-u*1.8f);g.DrawLine(p,cx+u*1.2f+shake,cy-u*2.2f,cx+u*.3f+shake,cy-u*1.8f);
                    g.DrawArc(p,cx-u*1+shake,cy-u*.8f,u*2,u*1.2f,200,140);}
                HudText(g,clip%2==0?"WRONG.":"RATIO",phoneBig,Color.White,cx,cy+u*1.6f,1);
                HudText(g,"comments: 9.8K angry flies",phoneSmall,Fade(HudInk,220),cx,cy+u*1.6f+phoneBig.Height,1);break;}
            case 6:{ // satisfying: stripes slide while a blade cuts soap
                float off=(float)((t*30)%(u*2));var keep=g.Save();g.SetClip(r,CombineMode.Intersect);
                for(float x=r.X-u*4+off;x<r.Right+u*4;x+=u*2)Ink.Fill(g,Color.FromArgb(40,255,255,255),new[]{P(x,r.Y),P(x+u,r.Y),P(x+u-r.Height*.5f,r.Bottom),P(x-r.Height*.5f,r.Bottom)});
                g.Restore(keep);
                var soap=new RectangleF(cx-u*2.4f,cy-u*.8f,u*4.8f,u*2.4f);
                for(int k=0;k<4;k++)Box(g,Hue(.45+k*.12,.35,1),soap.X,soap.Y+k*soap.Height/4,soap.Width,soap.Height/4+1);
                float cut=(float)((t*.5)%1);Box(g,Color.FromArgb(235,220,226,232),soap.X+soap.Width*cut-u*.08f,soap.Y-u*2.4f+(float)Math.Abs(Math.Sin(t*6))*u*1.6f,u*.16f,u*2.6f);
                break;}
            default:{ // clutch clips: crosshair, enemies dropping, ACE
                using(var p=new Pen(Color.FromArgb(70,255,255,255),1))for(int k=0;k<6;k++){g.DrawLine(p,cx,cy+u*1.5f,r.X+k*r.Width/5,r.Bottom);}
                int alive=4-(int)((t*.7)%5);
                for(int k=0;k<4;k++){float ex=cx-u*3+k*u*2,ey=cy-u*.5f+(k%2)*u*.6f;
                    if(k<4-alive){using(var p=new Pen(HudRed,2)){g.DrawLine(p,ex-u*.3f,ey-u*.3f,ex+u*.3f,ey+u*.3f);g.DrawLine(p,ex+u*.3f,ey-u*.3f,ex-u*.3f,ey+u*.3f);}}
                    else using(var b=new SolidBrush(Ink.Amber))g.FillEllipse(b,ex-u*.35f,ey-u*.35f,u*.7f,u*.7f);}
                using(var p=new Pen(accent,2)){g.DrawLine(p,cx-u,cy-u*2,cx-u*.3f,cy-u*2);g.DrawLine(p,cx+u*.3f,cy-u*2,cx+u,cy-u*2);g.DrawLine(p,cx,cy-u*3,cx,cy-u*2.3f);g.DrawLine(p,cx,cy-u*1.7f,cx,cy-u);}
                HudText(g,alive==0?"ACE":"1v"+Math.Max(1,alive),phoneBig,alive==0?HudGold:Color.White,cx,cy+u*2.2f,1);break;}
        }
    }
    /// <summary>One short with its overlay: like / comment / share, the account, the title and progress.</summary>
    static void DrawShort(Graphics g,int cat,int clip,RectangleF r,double t,double progress){
        ShortArt(g,cat,clip,r,t);
        float u=r.Width/10,x=r.Right-u*1.5f,y=r.Y+r.Height*.5f;
        using(var shade=new LinearGradientBrush(new RectangleF(r.X,r.Bottom-r.Height*.32f,r.Width,r.Height*.32f+1),Color.FromArgb(0,0,0,0),Color.FromArgb(170,0,0,0),LinearGradientMode.Vertical))
            g.FillRectangle(shade,r.X,r.Bottom-r.Height*.32f,r.Width,r.Height*.32f);
        Heart(g,Color.White,x-u*.4f,y,u*.8f);HudText(g,Count(Feed.Likes(clip)),phoneBold,Color.White,x,y+u*.85f,1);
        Bubble(g,Color.White,x-u*.4f,y+u*1.9f,u*.8f);HudText(g,Count(Feed.Comments(clip)),phoneBold,Color.White,x,y+u*2.75f,1);
        Share(g,Color.White,x-u*.4f,y+u*3.8f,u*.8f);HudText(g,"Share",phoneBold,Color.White,x,y+u*4.65f,1);
        float ty=r.Bottom-u*2.6f;
        using(var b=new SolidBrush(Rgb(Feed.Tint[cat])))g.FillEllipse(b,r.X+u*.4f,ty-u*.15f,u*.8f,u*.8f);
        using(var p=new Pen(Color.White,1.4f))g.DrawEllipse(p,r.X+u*.4f,ty-u*.15f,u*.8f,u*.8f);
        HudText(g,Feed.Handle(cat,clip),phoneBold,Color.White,r.X+u*1.4f,ty);
        HudText(g,Feed.Title(cat,clip),phoneSmall,Color.White,r.X+u*.4f,ty+u*.9f);
        HudText(g,"original sound · "+Feed.Names[cat],phoneSmall,Fade(HudInk,190),r.X+u*.4f,ty+u*1.6f);
        Box(g,Color.FromArgb(90,255,255,255),r.X,r.Bottom-3,r.Width,3);Box(g,Rgb(0xFF2E4D),r.X,r.Bottom-3,(float)(r.Width*World.Clamp(progress)),3);
    }
    /// <summary>The fly's phone as the spectator sees it, swiping included.</summary>
    void DrawPhone(Graphics g,Sample s,int i,RectangleF o){
        var p=s.Phones[i];var keep=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var body=Rounded(o,o.Width*.12f)){using(var b=new SolidBrush(Rgb(0x16181C)))g.FillPath(b,body);using(var pen=new Pen(Rgb(0x4A4E57),2))g.DrawPath(pen,body);}
        float bezel=o.Width*.045f;var scr=new RectangleF(o.X+bezel,o.Y+bezel,o.Width-2*bezel,o.Height-2*bezel);PhoneFonts(scr.Width);
        using(var clip=Rounded(scr,o.Width*.09f)){
            g.SetClip(clip,CombineMode.Intersect);
            if(!p.Phone||p.Cat<0){
                bool locked=s.Frame<p.LockUntil,grass=s.Frame<p.GrassUntil;
                using(var bg=new LinearGradientBrush(scr,Rgb(locked?0x3A2E10:grass?0x1F3A1A:0x1E2230),Rgb(0x08090B),LinearGradientMode.Vertical))g.FillRectangle(bg,scr);
                var clock=TimeSpan.FromSeconds(9*3600+40*60+s.Time);
                HudText(g,clock.ToString(@"hh\:mm"),phoneBig,Fade(HudInk,230),scr.X+scr.Width/2,scr.Y+scr.Height*.16f,1);
                string line=locked?"LOCKED IN":grass?"touching grass":"phone in pocket";
                HudText(g,line,phoneMid,locked?HudGold:grass?Ink.Green:HudDim,scr.X+scr.Width/2,scr.Y+scr.Height*.16f+phoneBig.Height+6,1);
                if(locked){double left=(p.LockUntil-s.Frame)*World.Dt;
                    HudText(g,"no notifications for "+left.ToString("0")+" s",phoneSmall,HudDim,scr.X+scr.Width/2,scr.Y+scr.Height*.16f+phoneBig.Height+phoneMid.Height+12,1);}
                HudText(g,p.Shorts.ToString("N0")+" shorts watched",phoneSmall,HudDim,scr.X+scr.Width/2,scr.Bottom-phoneSmall.Height*3,1);
            }else{
                double age=(s.Frame-p.ClipFrame)*World.Dt,slide=World.Clamp(age/.28);slide=1-(1-slide)*(1-slide);
                float off=(float)((1-slide)*scr.Height);double progress=(s.Frame-p.ClipFrame)/(double)Math.Max(1,p.ClipLength);
                if(off>0&&p.Prev>=0)DrawShort(g,p.Prev,p.PrevClip,new RectangleF(scr.X,scr.Y+off-scr.Height,scr.Width,scr.Height),s.Time,1);
                DrawShort(g,p.Cat,p.Clip,new RectangleF(scr.X,scr.Y+off,scr.Width,scr.Height),s.Time,progress);
                // app bar
                float u=scr.Width/10;
                using(var b=new SolidBrush(Rgb(0xFF2E4D))){var logo=new RectangleF(scr.X+u*.4f,scr.Y+u*.9f,u*1.1f,u*.8f);using(var path=Rounded(logo,u*.2f))g.FillPath(b,path);
                    Ink.Fill(g,Color.White,new[]{P(logo.X+logo.Width*.38f,logo.Y+logo.Height*.25f),P(logo.X+logo.Width*.38f,logo.Y+logo.Height*.75f),P(logo.X+logo.Width*.72f,logo.Y+logo.Height*.5f)});}
                HudText(g,"FlyTube Shorts",phoneBold,Color.White,scr.X+u*1.7f,scr.Y+u*.95f);
            }
            g.ResetClip();
        }
        Box(g,Color.Black,o.X+o.Width/2-o.Width*.12f,o.Y+bezel+3,o.Width*.24f,o.Width*.05f);
        g.Restore(keep);
    }

    // ---------- Bomb Defusal ----------
    void DrawDoomHud(Graphics g,Sample s,int me){
        if(s.Phones==null)return;var p=s.Phones[me];var v=Vibes.Info(p.Vibe);
        // dopamine tank above the health box
        int h=hudHuge.Height+12,w=262,x=12,y=Height-h-30-hudMid.Height-hudSmall.Height-8-34;
        bool locked=s.Frame<p.LockUntil;
        Box(g,HudBack,x,y,w,28);
        double fill=locked?(p.LockUntil-s.Frame)/(double)Math.Max(1,p.LockUntil-p.LockStart):p.Dopamine;
        Color bar=locked?HudGold:Ink.C("E040C8");
        HudText(g,locked?"LOCKED IN  "+((p.LockUntil-s.Frame)*World.Dt).ToString("0")+" s":"DOPAMINE",hudTiny,locked?HudGold:HudDim,x+8,y+2);
        HudText(g,v.Kind+(p.Rot>.05?"  ·  brainrot "+(p.Rot*100).ToString("0")+"%":""),hudTiny,HudDim,x+w-8,y+2,2);
        Box(g,Fade(HudInk,40),x+8,y+18,w-16,5);Box(g,bar,x+8,y+18,(float)((w-16)*World.Clamp(fill)),5);
        if(v.LockAt>0&&!locked)Box(g,HudGold,x+8+(float)((w-16)*v.LockAt)-2,y+15,2,11);
        // lock-in toasts for any fly, under the round clock
        int ty=78;
        for(int e=s.Events.Length-1;e>=0;e--){var ev=s.Events[e];
            if(ev.Fly<0||ev.Text!="locked in"||ev.Step>s.Frame||s.Frame-ev.Step>Steps(3))continue;
            string t=Vibes.Name(ev.Fly).ToUpperInvariant()+" LOCKED IN";float tw=g.MeasureString(t,hudMid).Width+26;
            Box(g,HudBackStrong,Width/2f-tw/2,ty,tw,hudMid.Height+8);Box(g,HudGold,Width/2f-tw/2,ty,3,hudMid.Height+8);
            HudText(g,t,hudMid,HudGold,Width/2f,ty+4,1);ty+=hudMid.Height+12;
        }
        // the watched fly's phone on the right, between the kill feed and the inventory
        if(!PhoneView||!p.Phone||Scoreboard)return;
        float ph=Math.Min(520,Height-150-215),pw=ph*.52f;if(ph<200)return;
        var o=new RectangleF(Width-pw-16,150,pw,ph);DrawPhone(g,s,me,o);
        HudText(g,Vibes.Name(me)+"'s phone  ·  P hides",hudTiny,HudDim,o.X+o.Width/2,o.Bottom+4,1);
    }
    static string ScrollActivity(Sample s,int me){
        if(s.Phones==null)return null;var p=s.Phones[me];
        if(s.Frame<p.LockUntil)return "LOCKED IN · "+((p.LockUntil-s.Frame)*World.Dt).ToString("0")+" s";
        if(p.Phone&&p.Cat>=0)return "Scrolling FlyTube Shorts · "+Feed.Names[p.Cat];
        return null;
    }

    // ---------- Scroll Lab ----------
    void LabNote(string text){labNote=text;labNoteUntil=Now+2600;Invalidate();}
    void LabCommand(string command,int category=-1){LabNote(Session.Feed(Selected,command,category));}
    internal bool LabKey(Keys k){
        if(Session.Latest.Config.Mode!=ArenaMode.ScrollLab)return false;
        if(k==Keys.L)LabCommand("like");else if(k==Keys.N)LabCommand("skip");else if(k==Keys.S||k==Keys.Down)LabCommand("swipe");
        else if(k==Keys.G)LabCommand("grass");else if(k==Keys.X)LabCommand("binge");else if(k==Keys.Back)LabCommand("reset");
        else if(k>=Keys.D1&&k<=Keys.D8)LabCommand("search",k-Keys.D1);else if(k>=Keys.NumPad1&&k<=Keys.NumPad8)LabCommand("search",k-Keys.NumPad1);
        else return false;
        return true;
    }
    internal bool TogglePhone(){if(Session.Latest.Round==null)return false;PhoneView=!PhoneView;Invalidate();return true;}
    bool LabClick(Point at){foreach(var t in labTargets)if(t.Key.Contains(at)){t.Value();return true;}return false;}
    void LabButton(Graphics g,string key,string text,Rectangle r,Action click,bool on=true){
        labTargets.Add(new KeyValuePair<Rectangle,Action>(r,click));
        Box(g,HudBackStrong,r.X,r.Y,r.Width,r.Height);using(var pen=new Pen(on?Fade(HudInk,90):HudOff,1))g.DrawRectangle(pen,r);
        float kw=HudText(g,key,hudTiny,HudGold,r.X+7,r.Y+r.Height/2f-hudTiny.Height/2f);
        HudText(g,text,hudSmall,on?HudInk:HudOff,r.X+12+kw,r.Y+r.Height/2f-hudSmall.Height/2f);
    }
    /// <summary>Feed share weighted rates, for the "in matches" forecast.</summary>
    static double Rate(Scroller p,double[] perCategory,bool dopamine){
        var share=p.Share();var v=Vibes.Info(p.Vibe);double sum=0;
        for(int k=0;k<Feed.Count;k++)sum+=share[k]*perCategory[k]*(.4+p.Liking[k])*(dopamine?v.Dope*(1-.6*p.Rot)*.07:1);
        return sum;
    }
    void DrawLabHud(Graphics g,Sample s){
        labTargets.Clear();scoreTargets.Clear();menuTargets.Clear();
        var oldText=g.TextRenderingHint;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        int me=Math.Min(Selected,s.Phones.Length-1);var p=s.Phones[me];var v=Vibes.Info(p.Vibe);
        // the roster: everyone's state at a glance
        int x=12,y=12,w=292,rowH=hudMid.Height+hudTiny.Height+12;
        Box(g,HudBackStrong,x,y,w,hudBig.Height+hudTiny.Height+14);
        HudText(g,"SCROLL LAB",hudBig,Ink.C("E040C8"),x+10,y+4);
        HudText(g,"train each fly's algorithm",hudTiny,HudDim,x+10,y+hudBig.Height+6);
        y+=hudBig.Height+hudTiny.Height+16;
        for(int i=0;i<s.Phones.Length;i++){
            var q=s.Phones[i];var rect=new Rectangle(x,y,w,rowH-2);int slot=i;
            labTargets.Add(new KeyValuePair<Rectangle,Action>(rect,()=>{var pick=Pick;if(pick!=null)pick(slot);}));
            Box(g,i==me?Fade(HudInk,46):HudBack,rect.X,rect.Y,rect.Width,rect.Height);
            Box(g,Team(s.Bodies[i].Team),rect.X,rect.Y,3,rect.Height);
            HudText(g,Vibes.Name(i),hudMid,Team(s.Bodies[i].Team),x+10,y+3);
            HudText(g,Vibes.Info(q.Vibe).Kind,hudTiny,HudDim,x+10,y+hudMid.Height+5);
            string state=s.Frame<q.LockUntil?"LOCKED IN":s.Frame<q.GrassUntil?"touching grass":q.Phone&&q.Cat>=0?Feed.Names[q.Cat]:"-";
            HudText(g,state,hudTiny,s.Frame<q.LockUntil?HudGold:q.Phone&&q.Cat>=0?Rgb(Mesh.Shade(Feed.Tint[q.Cat],1)|0x404040):HudDim,x+w-8,y+4,2);
            float bx=x+w-118,bw=110,by=y+hudMid.Height+6;
            Box(g,Fade(HudInk,35),bx,by,bw,3);Box(g,Ink.C("E040C8"),bx,by,(float)(bw*q.Dopamine),3);
            Box(g,Fade(HudInk,35),bx,by+5,bw,3);Box(g,Ink.C("9C7BEA"),bx,by+5,(float)(bw*q.Rot),3);
            y+=rowH;
        }
        HudText(g,"bars: dopamine, brainrot  ·  click a fly to train it",hudTiny,HudDim,x+4,y+2);y+=hudTiny.Height+10;
        // training buttons
        int bwid=(w-8)/3,bh=hudSmall.Height+14;
        LabButton(g,"L","Like",new Rectangle(x,y,bwid,bh),()=>LabCommand("like"),p.Phone);
        LabButton(g,"N","Not interested",new Rectangle(x+bwid+4,y,bwid,bh),()=>LabCommand("skip"),p.Phone);
        LabButton(g,"S","Swipe",new Rectangle(x+2*bwid+8,y,bwid,bh),()=>LabCommand("swipe"));
        y+=bh+4;
        LabButton(g,"G","Touch grass",new Rectangle(x,y,bwid,bh),()=>LabCommand("grass"));
        LabButton(g,"X","Binge 50",new Rectangle(x+bwid+4,y,bwid,bh),()=>LabCommand("binge"));
        LabButton(g,"Bksp","Reset feed",new Rectangle(x+2*bwid+8,y,bwid,bh),()=>LabCommand("reset"));
        y+=bh+6;
        if(Now<labNoteUntil)HudText(g,labNote,hudSmall,HudGold,x+4,y);
        // the selected fly's phone, big, on the right
        float ph=Math.Min(560,Height-110),pw=ph*.52f;
        var phone=new RectangleF(Width-pw-20,Math.Max(12,(Height-ph)/2f-10),pw,ph);
        if(ph>=200){DrawPhone(g,s,me,phone);HudText(g,Vibes.Name(me)+"'s phone",hudSmall,Team(s.Bodies[me].Team),phone.X+pw/2,phone.Bottom+6,1);}
        // its algorithm and what it means in a match
        int aw=330,ax=(int)phone.X-aw-16;if(ax<x+w+12)ax=x+w+12;
        int line=hudSmall.Height+9;int blurb=Wrap(g,v.Blurb,hudSmall,HudDim,0,0,aw-24,false);
        int ah=hudBig.Height+2+blurb+6+hudTiny.Height+6+Feed.Count*line+4+(hudSmall.Height+5)+(hudSmall.Height+7)+(hudTiny.Height+3)+(hudSmall.Height+3)+hudSmall.Height+14;
        int ay=Height-ah-14;
        Box(g,HudBackStrong,ax,ay,aw,ah);Box(g,Team(s.Bodies[me].Team),ax,ay,3,ah);
        int cy=ay+6;
        HudText(g,Vibes.Name(me),hudBig,Team(s.Bodies[me].Team),ax+12,cy);HudText(g,v.Kind,hudSmall,HudGold,ax+aw-10,cy+6,2);cy+=hudBig.Height+2;
        cy=Wrap(g,v.Blurb,hudSmall,HudDim,ax+12,cy,aw-24)+6;
        HudText(g,"ALGORITHM  ·  what the feed serves next",hudTiny,HudDim,ax+12,cy);HudText(g,"click or 1-8: search",hudTiny,HudDim,ax+aw-10,cy,2);cy+=hudTiny.Height+6;
        var share=p.Share();
        for(int k=0;k<Feed.Count;k++){
            var rect=new Rectangle(ax+6,cy-2,aw-12,line);int cat=k;
            labTargets.Add(new KeyValuePair<Rectangle,Action>(rect,()=>LabCommand("search",cat)));
            if(p.Phone&&p.Cat==k)Box(g,Fade(HudInk,30),rect.X,rect.Y,rect.Width,rect.Height);
            HudText(g,(k+1).ToString(),hudTiny,HudGold,ax+12,cy+1);
            HudText(g,Feed.Names[k],hudSmall,HudInk,ax+26,cy);
            float bx=ax+170,bw=aw-230;Box(g,Fade(HudInk,30),bx,cy+4,bw,hudSmall.Height-6);
            Box(g,Rgb(Feed.Tint[k]|0x202020),bx,cy+4,(float)(bw*Math.Min(1,share[k]*2.5)),hudSmall.Height-6);
            HudText(g,(share[k]*100).ToString("0")+"%",hudTiny,HudInk,ax+aw-46,cy+1,2);
            Heart(g,Color.FromArgb((int)(40+215*p.Liking[k]),255,77,109),ax+aw-36,cy+2,hudSmall.Height*.7f);
            cy+=line;
        }
        cy+=4;
        Func<double,string> pct=d=>(d*100).ToString("0")+"%";
        HudText(g,"brainrot "+pct(p.Rot)+"   ·   bomb tips "+pct(p.Tips)+"   ·   "+p.Likes+" likes",hudSmall,HudInk,ax+12,cy);cy+=hudSmall.Height+5;
        var time=TimeSpan.FromSeconds(p.Seconds);
        HudText(g,p.Shorts.ToString("N0")+" shorts  ·  "+(time.TotalHours>=1?(int)time.TotalHours+" h "+time.Minutes+" min":time.Minutes+" min "+time.Seconds+" s")+" screen time  ·  "+p.Lockins+" lock-ins",hudSmall,HudDim,ax+12,cy);cy+=hudSmall.Height+7;
        HudText(g,"IN BOMB DEFUSAL",hudTiny,HudDim,ax+12,cy);cy+=hudTiny.Height+3;
        string lockLine;
        double dope=Rate(p,Feed.Hit,true),focus=Rate(p,Feed.FocusRate,false);
        double toLock=Math.Min(v.LockAt>0&&dope>0?v.LockAt/dope:double.PositiveInfinity,focus>0?1/focus:double.PositiveInfinity);
        lockLine=toLock<900?"locks in after about "+toLock.ToString("0")+" s of scrolling":"never locks in on this feed";
        double aim=(p.Vibe==Vibe.LockedIn?1.1:1)*(1-.25*p.Rot)-1,work=.2*p.Tips;
        HudText(g,lockLine,hudSmall,toLock<900?HudGold:HudDim,ax+12,cy);cy+=hudSmall.Height+3;
        HudText(g,"aim "+(aim>=0?"+":"−")+pct(Math.Abs(aim))+"   ·   plants and defuses "+pct(work)+" faster",hudSmall,HudInk,ax+12,cy);
        // hints
        string keys="L like   N not interested   S swipe   1-8 search   G touch grass   X binge   [ ] fly   Space pause";
        float kw=g.MeasureString(keys,hudTiny).Width+24;Box(g,HudBack,Width/2f-kw/2,Height-hudTiny.Height-9,kw,hudTiny.Height+6);
        HudText(g,keys,hudTiny,Fade(HudInk,210),Width/2f,Height-hudTiny.Height-6,1);
        g.TextRenderingHint=oldText;
    }
    static int Wrap(Graphics g,string text,Font f,Color c,float x,int y,float width,bool draw=true){
        string line="";
        foreach(var word in text.Split(' ')){
            string next=line==""?word:line+" "+word;
            if(g.MeasureString(next,f).Width>width&&line!=""){if(draw)HudText(g,line,f,c,x,y);y+=f.Height+1;line=word;}else line=next;
        }
        if(line!=""){if(draw)HudText(g,line,f,c,x,y);y+=f.Height+1;}
        return y;
    }
}
}
