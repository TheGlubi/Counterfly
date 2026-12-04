using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace FlyWireArena {
// Round HUD for Bomb Defusal in the style of tactical shooters: health and armor, money, ammunition,
// round clock with living players, kill feed, radar, a numbered buy menu (B) and a scoreboard (Tab).
// It is drawn over the 3D view for the watched fly. The buy menu spends that fly's money through the
// game's own shop rules (World.Buy), so it only works in the buy phase, inside the buy zone, on the ground.
// Written for C# 5: Build.cmd uses the .NET Framework compiler.
internal sealed partial class ArenaView {
    static readonly Color HudInk=Color.FromArgb(242,238,220),HudDim=Color.FromArgb(170,186,180,160),HudGold=Ink.C("F2C14E"),HudRed=Ink.C("E5583F"),
        HudMoney=Ink.C("9AD47F"),HudBack=Color.FromArgb(150,10,13,12),HudBackStrong=Color.FromArgb(215,14,18,17),HudOff=Color.FromArgb(200,70,74,70);
    static readonly Font hudHuge=Ink.Font(20,true),hudBig=Ink.Font(14,true),hudMid=Ink.Font(10,true),hudSmall=Ink.Font(8,true),hudTiny=Ink.Font(7);
    static readonly Stopwatch hudClock=Stopwatch.StartNew();
    static long Now{get{return hudClock.ElapsedMilliseconds;}}
    /// <summary>0 closed, 1 categories, 2 pistols, 3 rifles, 4 equipment.</summary>
    internal int BuyMenu;
    internal bool Scoreboard;
    string buyNote="";bool buyNoteGood;long buyNoteUntil;
    readonly List<KeyValuePair<Rectangle,int>> menuTargets=new List<KeyValuePair<Rectangle,int>>();
    int moneyFly=-1,moneySeen,moneyDelta;long moneyUntil;

    protected override bool IsInputKey(Keys keyData){return (keyData&Keys.KeyCode)==Keys.Tab||base.IsInputKey(keyData);}

    // ---------- input ----------
    internal void ToggleBuy(){if(Session.Latest.Round==null)return;BuyMenu=BuyMenu==0?1:0;Invalidate();}
    internal void ShowScores(bool on){if(Scoreboard!=on){Scoreboard=on;Invalidate();}}
    internal bool CloseBuy(){if(BuyMenu==0)return false;BuyMenu=0;Invalidate();return true;}
    internal bool MenuKey(int n){
        if(BuyMenu==0)return false;
        if(Session.Latest.Round==null){BuyMenu=0;return true;}
        if(n==0)BuyMenu=BuyMenu==1?0:1;
        else if(BuyMenu==1){if(n>=1&&n<=3)BuyMenu=n+1;}
        else{ShopItem item;if(MenuItem(BuyMenu,n,out item))TryBuy(item);}
        Invalidate();return true;
    }
    internal bool MenuClick(Point p){
        if(LabClick(p))return true;
        foreach(var t in menuTargets)if(t.Key.Contains(p)){MenuKey(t.Value);return true;}
        return (Scoreboard||Session.Latest.Result!="")&&ScoreClick(p);
    }
    static bool MenuItem(int menu,int n,out ShopItem item){
        item=ShopItem.Starter;
        if(menu==2&&n==1)item=ShopItem.Upgrade;else if(menu==3&&n==1)item=ShopItem.Pulse;
        else if(menu==4&&n==1)item=ShopItem.Shield;else if(menu==4&&n==2)item=ShopItem.Boost;else return false;
        return true;
    }
    void Note(string text,bool good){buyNote=text;buyNoteGood=good;buyNoteUntil=Now+2600;}
    void TryBuy(ShopItem item){
        var s=Session.Latest;string why=WhyNot(s,Selected,item);
        if(why==""&&!Session.Buy(Selected,item))why="Could not buy right now";
        if(why==""){Note("Bought "+CounterRound.Names[(int)item],true);BuyMenu=1;}else Note(why,false);
    }
    /// <summary>The shop rules from World.CanBuy, phrased for the player. Empty when the item can be bought.</summary>
    static string WhyNot(Sample s,int i,ShopItem item){
        var r=s.Round;var b=s.Bodies[i];var f=r.Flies[i];bool attacking=b.Team==r.Attack;
        if(r.Phase!=RoundPhase.Buy)return "Buy time is over";
        if(b.Out)return Vibes.Name(i)+" is out";
        if(item==ShopItem.Boost&&attacking)return "Defenders only";
        if(f.Owns(item))return item==ShopItem.Shield?"Armor is full":"Already owned";
        if(f.Credits<s.Config.Price(item))return "Not enough money";
        if(!InBuyZone(s,i))return "Not in the buy zone";
        if(b.Flight!=FlightState.Grounded)return "Land first";
        return "";
    }
    static bool InBuyZone(Sample s,int i){var r=s.Round;return !s.Bodies[i].Out&&s.Config.RoundMap.BuyRegions[s.Bodies[i].Team==r.Attack?0:1].Inside(s.Bodies[i]);}

    // ---------- drawing helpers ----------
    static void Box(Graphics g,Color c,float x,float y,float w,float h){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
    static float HudText(Graphics g,string s,Font f,Color c,float x,float y,int align=0){
        var size=g.MeasureString(s,f);if(align==1)x-=size.Width/2;else if(align==2)x-=size.Width;
        using(var shadow=new SolidBrush(Color.FromArgb(Math.Min(190,(int)c.A),0,0,0)))g.DrawString(s,f,shadow,x+1,y+1);
        using(var brush=new SolidBrush(c))g.DrawString(s,f,brush,x,y);
        return size.Width;
    }
    static Color Team(int team){return team==0?Ink.Green:Ink.Amber;}
    static Color Fade(Color c,int alpha){return Color.FromArgb(alpha,c.R,c.G,c.B);}
    static PointF P(float x,float y){return new PointF(x,y);}
    static void Cross(Graphics g,Color c,float x,float y,float s){Box(g,c,x+s*.36f,y,s*.28f,s);Box(g,c,x,y+s*.36f,s,s*.28f);}
    static void ShieldIcon(Graphics g,Color c,float x,float y,float s){
        Ink.Fill(g,c,new[]{P(x+s*.5f,y),P(x+s,y+s*.17f),P(x+s*.9f,y+s*.64f),P(x+s*.5f,y+s),P(x+s*.1f,y+s*.64f),P(x,y+s*.17f)});
    }
    static void BombIcon(Graphics g,Color c,float x,float y,float s,bool lit){
        Box(g,c,x,y+s*.3f,s,s*.6f);Box(g,Fade(Color.Black,120),x+s*.12f,y+s*.42f,s*.5f,s*.34f);
        Box(g,lit?HudRed:Fade(HudRed,120),x+s*.72f,y+s*.44f,s*.16f,s*.16f);
        Ink.Line(g,c,Math.Max(1,s*.08f),P(x+s*.2f,y+s*.3f),P(x+s*.35f,y));
    }
    static void KitIcon(Graphics g,Color c,float x,float y,float s){
        Box(g,c,x,y+s*.3f,s,s*.62f);Box(g,Fade(Color.Black,140),x+s*.42f,y+s*.4f,s*.16f,s*.42f);Box(g,Fade(Color.Black,140),x+s*.29f,y+s*.53f,s*.42f,s*.16f);
        using(var p=new Pen(c,Math.Max(1,s*.09f)))g.DrawArc(p,x+s*.28f,y+s*.06f,s*.44f,s*.44f,180,180);
    }
    static void CartIcon(Graphics g,Color c,float x,float y,float s){
        using(var p=new Pen(c,Math.Max(1.4f,s*.1f))){
            g.DrawLines(p,new[]{P(x,y+s*.1f),P(x+s*.2f,y+s*.1f),P(x+s*.32f,y+s*.66f),P(x+s*.88f,y+s*.66f),P(x+s,y+s*.26f),P(x+s*.25f,y+s*.26f)});
            g.DrawEllipse(p,x+s*.3f,y+s*.78f,s*.16f,s*.16f);g.DrawEllipse(p,x+s*.74f,y+s*.78f,s*.16f,s*.16f);
        }
    }
    /// <summary>Side view of the equipment, facing right. gear -1 bite, 0 pistol, 1 upgraded pistol, 2 rifle. Returns the width.</summary>
    static float GunIcon(Graphics g,Color c,float x,float y,float h,int gear){
        if(gear<0){
            Ink.Fill(g,c,new[]{P(x,y+h*.15f),P(x+h*.5f,y+h*.15f),P(x+h*.3f,y+h*.95f)});
            Ink.Fill(g,c,new[]{P(x+h*.62f,y+h*.15f),P(x+h*1.12f,y+h*.15f),P(x+h*.92f,y+h*.95f)});
            Box(g,c,x-h*.05f,y,h*1.22f,h*.2f);return h*1.2f;
        }
        if(gear==2){
            Ink.Fill(g,c,new[]{P(x,y+h*.2f),P(x+h*.75f,y+h*.28f),P(x+h*.75f,y+h*.55f),P(x,y+h*.78f)});
            Box(g,c,x+h*.75f,y+h*.18f,h*1.5f,h*.36f);Box(g,c,x+h*2.25f,y+h*.27f,h*.95f,h*.12f);Box(g,c,x+h*1.2f,y+h*.06f,h*.6f,h*.12f);
            Ink.Fill(g,c,new[]{P(x+h*1.35f,y+h*.54f),P(x+h*1.62f,y+h*.54f),P(x+h*1.75f,y+h),P(x+h*1.47f,y+h)});
            Ink.Fill(g,c,new[]{P(x+h*.92f,y+h*.54f),P(x+h*1.12f,y+h*.54f),P(x+h*1.06f,y+h*.92f),P(x+h*.86f,y+h*.92f)});
            return h*3.2f;
        }
        float barrel=gear==1?1.75f:1.4f;
        Box(g,c,x,y+h*.1f,h*barrel,h*.32f);
        Ink.Fill(g,c,new[]{P(x+h*.08f,y+h*.42f),P(x+h*.48f,y+h*.42f),P(x+h*.4f,y+h),P(x,y+h)});
        if(gear==1)Box(g,c,x+h*barrel,y+h*.06f,h*.34f,h*.4f);
        return h*(barrel+(gear==1?.34f:0));
    }

    // ---------- radar ----------
    static Bitmap radarArt;static RectangleF radarWorld;static bool radarTried;
    static void BuildRadar(){
        radarTried=true;
        var pts=DustMap.Data.Walkable;if(pts==null||pts.Length==0)return;
        const double cell=1.3846153846;
        double minX=pts.Min(p=>p.X),minY=pts.Min(p=>p.Y),maxX=pts.Max(p=>p.X),maxY=pts.Max(p=>p.Y),minZ=pts.Min(p=>p.Z),maxZ=pts.Max(p=>p.Z);
        int w=(int)Math.Round((maxX-minX)/cell)+3,h=(int)Math.Round((maxY-minY)/cell)+3;
        var top=new double[w,h];for(int x=0;x<w;x++)for(int y=0;y<h;y++)top[x,y]=double.NaN;
        foreach(var p in pts){int x=(int)Math.Round((p.X-minX)/cell)+1,y=(int)Math.Round((p.Y-minY)/cell)+1;if(double.IsNaN(top[x,y])||p.Z>top[x,y])top[x,y]=p.Z;}
        var bmp=new Bitmap(w,h);var low=Ink.C("6B5A3E");var high=Ink.C("D9C48F");var edge=Color.FromArgb(230,28,24,18);
        for(int x=0;x<w;x++)for(int y=0;y<h;y++){
            double z=top[x,y];Color c;
            if(!double.IsNaN(z)){double t=(z-minZ)/Math.Max(1e-6,maxZ-minZ);
                c=Color.FromArgb(235,(int)(low.R+(high.R-low.R)*t),(int)(low.G+(high.G-low.G)*t),(int)(low.B+(high.B-low.B)*t));}
            else{bool near=false;for(int dx=-1;dx<=1&&!near;dx++)for(int dy=-1;dy<=1;dy++){int nx=x+dx,ny=y+dy;if(nx>=0&&ny>=0&&nx<w&&ny<h&&!double.IsNaN(top[nx,ny])){near=true;break;}}
                c=near?edge:Color.Transparent;}
            bmp.SetPixel(x,h-1-y,c);
        }
        radarArt=bmp;radarWorld=new RectangleF((float)(minX-1.5*cell),(float)(minY-1.5*cell),(float)(w*cell),(float)(h*cell));
    }
    int DrawRadar(Graphics g,Sample s,int x0,int y0,int size){
        var r=s.Round;var map=s.Config.RoundMap;
        if(!radarTried&&s.Config.Map==ArenaMap.Dust2){try{BuildRadar();}catch(Exception){radarArt=null;}}
        RectangleF world;
        if(radarArt!=null&&s.Config.Map==ArenaMap.Dust2)world=radarWorld;
        else{var all=map.AttackerSpawns.Concat(map.DefenderSpawns).Concat(map.ObjectiveRegions).Concat(map.BuyRegions).ToArray();
            float ax=(float)all.Min(p=>p.X-p.Radius),ay=(float)all.Min(p=>p.Y-p.Radius),bx=(float)all.Max(p=>p.X+p.Radius),by=(float)all.Max(p=>p.Y+p.Radius);
            world=new RectangleF(ax-4,ay-4,bx-ax+8,by-ay+8);}
        Box(g,HudBack,x0,y0,size,size);
        float scale=Math.Min(size/world.Width,size/world.Height);
        float ox=x0+(size-world.Width*scale)/2,oy=y0+(size-world.Height*scale)/2;
        Func<double,double,PointF> at=(wx,wy)=>new PointF(ox+(float)(wx-world.X)*scale,oy+(float)(world.Bottom-wy)*scale);
        var keep=g.Save();g.SetClip(new Rectangle(x0,y0,size,size));
        if(radarArt!=null&&s.Config.Map==ArenaMap.Dust2){
            g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(radarArt,new RectangleF(ox,oy,world.Width*scale,world.Height*scale));
            g.InterpolationMode=InterpolationMode.Default;g.PixelOffsetMode=PixelOffsetMode.Default;
        }
        g.SmoothingMode=SmoothingMode.AntiAlias;
        for(int k=0;k<2;k++){var site=map.ObjectiveRegions[k];var c=at(site.X,site.Y);
            float hx=(float)((site.HalfX>0?site.HalfX:site.Radius)*scale),hy=(float)((site.HalfX>0?site.HalfY:site.Radius)*scale);
            using(var p=new Pen(Fade(HudRed,170),1.4f))g.DrawRectangle(p,c.X-hx,c.Y-hy,hx*2,hy*2);
            HudText(g,k==0?"A":"B",hudMid,Fade(HudRed,230),c.X,c.Y-hudMid.Height/2f,1);}
        bool blink=(Now/350)%2==0;
        for(int i=0;i<s.Bodies.Length&&i<10;i++){var b=s.Bodies[i];var c=at(b.X,b.Y);
            if(b.Out){if(s.Frame-b.DownAt<Steps(6)){using(var p=new Pen(HudOff,1.6f)){g.DrawLine(p,c.X-3,c.Y-3,c.X+3,c.Y+3);g.DrawLine(p,c.X-3,c.Y+3,c.X+3,c.Y-3);}}continue;}
            float rad=i==Selected?5f:3.6f;
            using(var brush=new SolidBrush(Team(b.Team)))g.FillEllipse(brush,c.X-rad,c.Y-rad,rad*2,rad*2);
            if(i==Selected){using(var p=new Pen(HudInk,1.5f)){g.DrawEllipse(p,c.X-rad-1.5f,c.Y-rad-1.5f,rad*2+3,rad*2+3);
                g.DrawLine(p,c.X,c.Y,c.X+(float)Math.Cos(b.Angle)*11,c.Y-(float)Math.Sin(b.Angle)*11);}}
            if(r.Token==BombState.Carried&&r.Carrier==i)Box(g,HudRed,c.X+rad-1,c.Y-rad-3,4,4);
        }
        if(r.Token==BombState.Dropped){var c=at(r.X,r.Y);BombIcon(g,HudGold,c.X-6,c.Y-6,12,blink);}
        if(r.Token==BombState.Planted&&blink){var c=at(r.X,r.Y);using(var brush=new SolidBrush(HudRed))g.FillEllipse(brush,c.X-5,c.Y-5,10,10);}
        g.SmoothingMode=SmoothingMode.Default;g.Restore(keep);
        using(var p=new Pen(Fade(HudInk,60),1))g.DrawRectangle(p,x0,y0,size,size);
        return y0+size;
    }
    static int Steps(double seconds){return (int)Math.Round(seconds/World.Dt);}

    // ---------- the HUD ----------
    void DrawCounterHud(Graphics g,Sample s){
        menuTargets.Clear();
        var cfg=s.Config;var r=s.Round;int me=Math.Min(Selected,9);var b=s.Bodies[me];var f=r.Flies[me];bool attacking=b.Team==r.Attack;
        var oldText=g.TextRenderingHint;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        int radarSize=(int)Math.Max(120,Math.Min(205,Height*.27));
        int y=DrawRadar(g,s,12,12,radarSize)+8;
        y=DrawMoney(g,s,me,12,y);
        DrawRoundClock(g,s);
        DrawKillFeed(g,s);
        DrawHealth(g,s,me);
        DrawAmmo(g,s,me);
        DrawDoomHud(g,s,me);
        bool board=Scoreboard||s.Result!="";
        if(!board)scoreTargets.Clear();
        if(!board)DrawBanner(g,s);
        if(!board&&(r.Phase==RoundPhase.Result||r.Phase==RoundPhase.Next||b.Out&&s.Frame-b.DownAt<300))DrawDamageReport(g,s,me);
        DrawWork(g,s,me);
        if(BuyMenu!=0)DrawBuyMenu(g,s,me,12,y+8);
        else if(Now<buyNoteUntil)HudText(g,buyNote,hudMid,buyNoteGood?HudMoney:HudRed,12,y+8);
        if(board)DrawScoreboard(g,s);
        string keys="B  buy     Tab  scores"+(s.Phones!=null?"     P  phone":"")+"     [ ]  fly     F  follow     V  first person     Space  pause";
        float kw=g.MeasureString(keys,hudTiny).Width+24;Box(g,HudBack,Width/2f-kw/2,Height-hudTiny.Height-9,kw,hudTiny.Height+6);
        HudText(g,keys,hudTiny,Fade(HudInk,210),Width/2f,Height-hudTiny.Height-6,1);
        g.TextRenderingHint=oldText;
    }
    int DrawMoney(Graphics g,Sample s,int me,int x,int y){
        var f=s.Round.Flies[me];
        if(moneyFly!=me){moneyFly=me;moneySeen=f.Credits;moneyUntil=0;}
        else if(f.Credits!=moneySeen){moneyDelta=f.Credits-moneySeen;moneySeen=f.Credits;moneyUntil=Now+2200;}
        int h=hudBig.Height+8;
        Box(g,HudBack,x,y,170,h);
        HudText(g,"$ "+f.Credits.ToString("N0"),hudBig,HudMoney,x+8,y+4);
        if(s.Round.Phase==RoundPhase.Buy&&InBuyZone(s,me)){CartIcon(g,HudMoney,x+142,y+h/2f-10,20);}
        y+=h+2;
        if(Now<moneyUntil&&moneyDelta!=0){HudText(g,(moneyDelta>0?"+ $ ":"− $ ")+Math.Abs(moneyDelta).ToString("N0"),hudMid,moneyDelta>0?HudMoney:HudRed,x+8,y);y+=hudMid.Height+2;}
        if(s.Round.Phase==RoundPhase.Buy&&InBuyZone(s,me)&&BuyMenu==0){HudText(g,"Buy zone · press B",hudSmall,HudGold,x+8,y);y+=hudSmall.Height+2;}
        return y;
    }
    void DrawRoundClock(Graphics g,Sample s){
        var r=s.Round;var cfg=s.Config;
        int scoreW=62,clockW=104,h=46,total=scoreW*2+clockW,x=Width/2-total/2,y=8;
        for(int team=0;team<2;team++){
            int bx=team==0?x:x+scoreW+clockW;
            Box(g,HudBackStrong,bx,y,scoreW,h);Box(g,Team(team),bx,y+h-3,scoreW,3);
            HudText(g,(team==0?"TEAL":"AMBER")+(r.Attack==team?" ▲":" ■"),hudTiny,Team(team),bx+scoreW/2f,y+2,1);
            HudText(g,r.Score[team].ToString(),hudBig,HudInk,bx+scoreW/2f,y+13,1);
            // five living-player pips beside each score, nearest the clock first
            for(int k=0;k<5;k++){int slot=team*5+k;var body=s.Bodies[slot];
                int px=team==0?x-10-(k+1)*16:x+total+10+k*16;
                Box(g,body.Out?HudOff:Fade(Team(team),235),px,y+6,13,h-16);
                if(body.Out)using(var p=new Pen(Fade(Color.Black,170),1.6f)){g.DrawLine(p,px+3,y+10,px+10,y+h-14);g.DrawLine(p,px+10,y+10,px+3,y+h-14);}
                else{int hp=(int)Math.Ceiling(Math.Max(0,cfg.DamageLimit-body.Damage));Box(g,Fade(Color.Black,120),px,y+6,13,(int)((h-16)*(1-hp/Math.Max(1.0,cfg.DamageLimit))));}
                if(slot==Selected)using(var p=new Pen(HudInk,1.6f))g.DrawRectangle(p,px-2,y+4,16,h-12);
                if(r.Token==BombState.Carried&&r.Carrier==slot)Box(g,HudRed,px+4,y+h-8,5,4);
            }
        }
        int cx=x+scoreW;Box(g,HudBackStrong,cx,y,clockW,h);
        int left=Math.Max(0,(int)Math.Ceiling((r.Deadline-s.Frame)*World.Dt));
        string clock=TimeSpan.FromSeconds(left).ToString(@"m\:ss");
        bool planted=r.Phase==RoundPhase.Planted;
        Color clockColor=planted?HudRed:r.Phase==RoundPhase.Buy?HudGold:left<=10&&r.Phase==RoundPhase.Live?HudRed:HudInk;
        if(planted){BombIcon(g,(Now/400)%2==0?HudRed:Fade(HudRed,130),cx+8,y+10,22,true);HudText(g,clock,hudBig,clockColor,cx+clockW/2f+12,y+8,1);}
        else HudText(g,clock,hudBig,clockColor,cx+clockW/2f,y+8,1);
        string phase=r.Phase==RoundPhase.Buy?"BUY TIME":r.Phase==RoundPhase.Live?"ROUND "+r.Number:planted?"BOMB PLANTED":r.Phase==RoundPhase.Result||r.Phase==RoundPhase.Next?"NEXT ROUND":r.Phase==RoundPhase.Finished?"MATCH OVER":"";
        HudText(g,phase,hudTiny,clockColor==HudInk?HudDim:clockColor,cx+clockW/2f,y+h-hudTiny.Height-3,1);
        string sub="Round "+r.Number+(r.OvertimeBlock>0?"  ·  Overtime "+r.OvertimeBlock:"  of "+(2*cfg.HalfRounds))+"  ·  first to "+cfg.WinRounds+"  ·  "+(r.Attack==0?"Teal":"Amber")+" attacks";
        float sw=g.MeasureString(sub,hudTiny).Width+20;Box(g,HudBack,Width/2f-sw/2,y+h+2,sw,hudTiny.Height+5);
        HudText(g,sub,hudTiny,Fade(HudInk,215),Width/2f,y+h+4,1);
    }
    void DrawKillFeed(Graphics g,Sample s){
        int y=10,right=Width-12,lineH=hudSmall.Height+10,shown=0;
        for(int e=s.Events.Length-1;e>=0&&shown<5;e--){
            var ev=s.Events[e];if(ev.Fly<0||ev.Fly>9||ev.Step>s.Frame||s.Frame-ev.Step>Steps(8))continue;
            bool ko=ev.Other>=0&&ev.Text.StartsWith("knocked out");bool alone=ev.Other<0&&ev.Text=="was knocked out";
            if(!ko&&!alone)continue;
            string tool=ev.Text.Contains(" · ")?ev.Text.Substring(ev.Text.LastIndexOf(" · ")+3):"";
            int gear=tool=="Rifle"?2:tool=="Upgraded pistol"?1:tool=="Pistol"?0:-1;
            float iconH=hudSmall.Height*.8f;
            string killer=ko?Vibes.Name(ev.Fly):"",victim=Vibes.Name(ko?ev.Other:ev.Fly);
            float kw=ko?g.MeasureString(killer,hudSmall).Width:0,vw=g.MeasureString(victim,hudSmall).Width,iw=ko?(gear==2?iconH*3.2f:gear<0?iconH*1.2f:iconH*2.1f):iconH*1.2f;
            float w=kw+iw+vw+(ko?28:20);float x=right-w;
            Box(g,HudBackStrong,x,y,w,lineH);
            bool mine=ev.Fly==Selected||ev.Other==Selected;
            if(mine)using(var p=new Pen(HudRed,1.5f))g.DrawRectangle(p,x,y,w,lineH);
            float tx=x+8;
            if(ko){HudText(g,killer,hudSmall,Team(s.Bodies[ev.Fly].Team),tx,y+5);tx+=kw+6;}
            if(ko)GunIcon(g,HudInk,tx,y+(lineH-iconH)/2f,iconH,gear);else{using(var p=new Pen(HudInk,1.8f)){g.DrawLine(p,tx,y+5,tx+iconH,y+lineH-5);g.DrawLine(p,tx+iconH,y+5,tx,y+lineH-5);}}
            tx+=iw+6;
            HudText(g,victim,hudSmall,Team(s.Bodies[ko?ev.Other:ev.Fly].Team),tx,y+5);
            y+=lineH+3;shown++;
        }
    }
    void DrawHealth(Graphics g,Sample s,int me){
        var b=s.Bodies[me];var f=s.Round.Flies[me];var cfg=s.Config;bool attacking=b.Team==s.Round.Attack;
        int hp=b.Out?0:(int)Math.Ceiling(Math.Max(0,cfg.DamageLimit-b.Damage));
        int h=hudHuge.Height+12,w=262,x=12,y=Height-h-30;
        // who we are watching and what the fly is doing
        string role=attacking?"Attacker":"Defender";
        HudText(g,Vibes.Name(me)+"  ·  "+(b.Team==0?"Teal":"Amber")+"  ·  "+role+(f.Kills>0||b.Knockouts>0?"  ·  "+f.Kills+" / "+b.Knockouts:""),hudMid,Team(b.Team),x,y-hudMid.Height-hudSmall.Height-8);
        HudText(g,Activity(s,me),hudSmall,HudDim,x,y-hudSmall.Height-5);
        Box(g,HudBack,x,y,w,h);
        Color hpColor=hp<=25?HudRed:HudInk;
        Cross(g,hpColor,x+10,y+h/2f-11,22);
        HudText(g,hp.ToString(),hudHuge,hpColor,x+40,y+4);
        Box(g,Fade(HudInk,40),x+10,y+h-6,110,3);Box(g,hpColor,x+10,y+h-6,110f*hp/(float)Math.Max(1,cfg.DamageLimit),3);
        Color armorColor=f.Armor>0?HudInk:HudOff;
        ShieldIcon(g,armorColor,x+136,y+h/2f-11,20);
        HudText(g,f.Armor.ToString(),hudHuge,armorColor,x+162,y+4);
        if(f.Boost)KitIcon(g,Team(b.Team),x+w-26,y+h/2f-10,18);
        if(b.Out){string spec=Vibes.Name(me)+" is out  ·  [ ] to watch another fly";
            float sw=g.MeasureString(spec,hudMid).Width+28;Box(g,HudBackStrong,Width/2f-sw/2,Height-hudTiny.Height-hudMid.Height-26,sw,hudMid.Height+10);
            HudText(g,spec,hudMid,HudInk,Width/2f,Height-hudTiny.Height-hudMid.Height-21,1);}
    }
    static string Activity(Sample s,int me){
        var r=s.Round;var b=s.Bodies[me];var f=r.Flies[me];
        if(r.Phase==RoundPhase.Result||r.Phase==RoundPhase.Next)return "Round over";
        if(r.Phase==RoundPhase.Buy)return f.LastPurchase!=""?f.LastPurchase:f.Decision;
        if(b.Out)return "Out until the next round";
        string scrolling=ScrollActivity(s,me);if(scrolling!=null)return scrolling;
        if(f.Working)return r.Phase==RoundPhase.Planted?"Defusing":"Planting";
        if(b.Handling==ToolState.Reloading)return "Reloading";
        if(b.Handling==ToolState.Switching)return "Switching weapon";
        string where=b.Flight==FlightState.Grounded?"":"  ·  flying";
        return (b.Action=="Replanning"?f.Route.Status:b.Action)+where;
    }
    void DrawAmmo(Graphics g,Sample s,int me){
        var b=s.Bodies[me];var f=s.Round.Flies[me];var r=s.Round;
        int h=hudHuge.Height+12,w=236,x=Width-w-12,y=Height-h-30;
        // inventory above the ammo box, current weapon highlighted
        var rows=new List<KeyValuePair<string,int>>();
        if(f.HasRifle)rows.Add(new KeyValuePair<string,int>("Rifle",2));
        if(f.Sidearm>=0)rows.Add(new KeyValuePair<string,int>(CounterRound.Names[f.Sidearm],f.Sidearm));
        rows.Add(new KeyValuePair<string,int>("Bite",-1));
        if(r.Token==BombState.Carried&&r.Carrier==me)rows.Add(new KeyValuePair<string,int>("Bomb",-2));
        if(f.Boost)rows.Add(new KeyValuePair<string,int>("Defuse kit",-3));
        int ry=y-6;float iconH=hudSmall.Height*.85f;
        if(!b.Out)for(int k=rows.Count-1;k>=0;k--){
            ry-=hudSmall.Height+8;var row=rows[k];bool current=row.Value>=0?row.Value==f.Gear&&!b.Spent:row.Value==-1&&(f.Gear<0||b.Spent);
            Color c=current?HudGold:Fade(HudInk,170);
            float tw=HudText(g,row.Key,hudSmall,c,Width-14,ry+2,2);
            float ix=Width-14-tw-10;
            if(row.Value==-2)BombIcon(g,HudRed,ix-iconH*1.2f,ry+1,iconH*1.2f,true);
            else if(row.Value==-3)KitIcon(g,c,ix-iconH,ry+1,iconH);
            else{float iw=row.Value==2?iconH*3.2f:row.Value<0?iconH*1.2f:iconH*2.1f;GunIcon(g,c,ix-iw,ry+2,iconH,row.Value);}
        }
        Box(g,HudBack,x,y,w,h);
        if(b.Out){HudText(g,"—",hudHuge,HudOff,x+w-14,y+4,2);return;}
        bool bite=f.Gear<0||b.Spent;
        float gunH=hudHuge.Height*.55f;
        GunIcon(g,HudInk,x+12,y+h/2f-gunH/2,gunH,bite?-1:f.Gear);
        if(bite){HudText(g,"Bite",hudBig,HudInk,x+w-14,y+8,2);return;}
        string reserve="/ "+b.Stock;float rw=HudText(g,reserve,hudMid,HudDim,x+w-12,y+h-hudMid.Height-8,2);
        Color loaded=b.Loaded==0?HudRed:HudInk;
        HudText(g,b.Loaded.ToString(),hudHuge,loaded,x+w-18-rw,y+4,2);
        if(b.Handling==ToolState.Reloading)HudText(g,"RELOADING",hudTiny,HudGold,x+w-12,y-hudTiny.Height-2,2);
    }
    void DrawBanner(Graphics g,Sample s){
        var r=s.Round;var cfg=s.Config;string big="",small="";Color c=HudInk;
        double since;
        if(s.Result!=""){big="MATCH OVER";small=s.Result;c=s.Result.StartsWith("Teal")?Team(0):s.Result.StartsWith("Amber")?Team(1):HudInk;}
        else if(r.Phase==RoundPhase.Result||r.Phase==RoundPhase.Next){
            if(r.Winner>=0){big=(r.Winner==0?"TEAL":"AMBER")+" WINS";c=Team(r.Winner);}
            small=r.Reason=="Attackers out"?"All attackers knocked out":r.Reason=="Defenders out"?"All defenders knocked out":
                r.Reason=="Live timer expired"?"Time ran out before the bomb was planted":r.Reason=="Bomb defused"?"The bomb has been defused":
                r.Reason=="Bomb expired"?"The bomb went off":r.Reason;
        }else if(r.Phase==RoundPhase.Planted&&(since=cfg.SignalTime-(r.Deadline-s.Frame)*World.Dt)<3.5){
            big="BOMB PLANTED";small="Site "+(r.Site==0?"A":"B")+"  ·  "+cfg.SignalTime.ToString("0")+" seconds to defuse";c=HudRed;
        }else if(r.Phase==RoundPhase.Buy&&(since=cfg.BuyTime-(r.Deadline-s.Frame)*World.Dt)<3){
            bool switched=r.Number==cfg.HalfRounds+1||r.OvertimeBlock>0&&(r.Number-2*cfg.HalfRounds-1)%3==0;
            big=r.Number==1?"MATCH START":switched?"SWITCHING SIDES":"ROUND "+r.Number;
            small=(r.Attack==0?"Teal":"Amber")+" attacks  ·  "+cfg.BuyTime.ToString("0")+" seconds to buy";c=HudGold;
        }else if(r.Phase==RoundPhase.Live&&(r.Deadline-s.Frame)*World.Dt>cfg.LiveTime-2){big="GO";small="Plant at A or B · defenders stop them";c=HudGold;}
        if(big=="")return;
        int bh=hudHuge.Height+hudMid.Height+22,by=(int)(Height*.24);
        using(var brush=new LinearGradientBrush(new Rectangle(0,by,Width,bh),Color.Transparent,Color.Transparent,LinearGradientMode.Horizontal)){
            var blend=new ColorBlend{Colors=new[]{Color.FromArgb(0,0,0,0),Color.FromArgb(185,8,10,9),Color.FromArgb(185,8,10,9),Color.FromArgb(0,0,0,0)},Positions=new[]{0f,.3f,.7f,1f}};
            brush.InterpolationColors=blend;g.FillRectangle(brush,0,by,Width,bh);}
        HudText(g,big,hudHuge,c,Width/2f,by+6,1);
        if(small!="")HudText(g,small,hudMid,HudInk,Width/2f,by+hudHuge.Height+10,1);
    }
    void DrawWork(Graphics g,Sample s,int me){
        var r=s.Round;var f=r.Flies[me];var cfg=s.Config;if(!f.Working||s.Bodies[me].Out)return;
        bool defuse=r.Phase==RoundPhase.Planted;double need=defuse?cfg.DefuseTime*(f.Boost?.5:1):cfg.PlantTime;
        double t=World.Clamp(f.Steps*World.Dt/Math.Max(.01,need));
        int w=Math.Min(360,Width-80),h=12,x=Width/2-w/2,y=(int)(Height*.66);
        HudText(g,defuse?(f.Boost?"Defusing with kit":"Defusing the bomb"):"Planting the bomb",hudMid,HudInk,Width/2f,y-hudMid.Height-6,1);
        Box(g,HudBackStrong,x-3,y-3,w+6,h+6);Box(g,defuse?Team(1-r.Attack):HudRed,x,y,(int)(w*t),h);
        HudText(g,(need*(1-t)).ToString("0.0")+" s",hudSmall,HudDim,Width/2f,y+h+6,1);
    }
    void DrawBuyMenu(Graphics g,Sample s,int me,int x,int y){
        var r=s.Round;var f=r.Flies[me];var cfg=s.Config;
        int w=290,line=hudMid.Height+8;
        var rows=new List<Tuple<int,string,string,bool>>(); // key, label, price/notes, enabled
        string title;
        if(BuyMenu==1){title="Buy";
            rows.Add(Tuple.Create(1,"Pistols","",true));rows.Add(Tuple.Create(2,"Rifles","",true));rows.Add(Tuple.Create(3,"Equipment","",true));
            rows.Add(Tuple.Create(0,"Close","",true));}
        else{
            title=BuyMenu==2?"Pistols":BuyMenu==3?"Rifles":"Equipment";
            for(int n=1;n<=2;n++){ShopItem item;if(!MenuItem(BuyMenu,n,out item))continue;string why=WhyNot(s,me,item);
                rows.Add(Tuple.Create(n,CounterRound.Names[(int)item],"$ "+cfg.Price(item).ToString("N0")+(why==""?"":"   "+why),why==""));}
            rows.Add(Tuple.Create(0,"Back","",true));
        }
        int h=line*(rows.Count+(BuyMenu==2?1:0))+hudBig.Height+hudSmall.Height+30;
        Box(g,HudBackStrong,x,y,w,h);Box(g,HudGold,x,y,3,h);
        HudText(g,title,hudBig,HudGold,x+14,y+6);
        HudText(g,Vibes.Name(me)+"  ·  $ "+f.Credits.ToString("N0"),hudSmall,HudMoney,x+w-12,y+12,2);
        int ry=y+hudBig.Height+14;
        if(BuyMenu==2){HudText(g,"   Pistol  ·  free, every fly gets one",hudSmall,HudDim,x+14,ry+3);ry+=line;}
        foreach(var row in rows){
            var rect=new Rectangle(x,ry-2,w,line);menuTargets.Add(new KeyValuePair<Rectangle,int>(rect,row.Item1));
            Color c=row.Item4?HudInk:HudOff;
            float kw=HudText(g,row.Item1+".",hudMid,row.Item4?HudGold:HudOff,x+14,ry);
            HudText(g,row.Item2,hudMid,c,x+18+Math.Max(kw,18),ry);
            if(row.Item3!="")HudText(g,row.Item3,hudSmall,row.Item4?HudMoney:Fade(HudRed,200),x+w-12,ry+3,2);
            ry+=line;
        }
        string foot=Now<buyNoteUntil?buyNote:r.Phase!=RoundPhase.Buy?"Buy time is over":!InBuyZone(s,me)?"Not in the buy zone":"Number keys or click  ·  B closes";
        HudText(g,foot,hudSmall,Now<buyNoteUntil?(buyNoteGood?HudMoney:HudRed):HudDim,x+14,ry+4);
    }
    readonly List<KeyValuePair<Rectangle,int>> scoreTargets=new List<KeyValuePair<Rectangle,int>>();
    /// <summary>Clicking a scoreboard row watches that fly.</summary>
    bool ScoreClick(Point p){
        foreach(var t in scoreTargets)if(t.Key.Contains(p)){var pick=Pick;if(pick!=null)pick(t.Value);return true;}
        return false;
    }
    static void ClockIcon(Graphics g,Color c,float x,float y,float s){
        using(var p=new Pen(c,Math.Max(1.2f,s*.12f))){g.DrawEllipse(p,x+s*.08f,y+s*.08f,s*.84f,s*.84f);g.DrawLines(p,new[]{P(x+s*.5f,y+s*.25f),P(x+s*.5f,y+s*.5f),P(x+s*.7f,y+s*.62f)});}
    }
    static void StarIcon(Graphics g,Color c,float x,float y,float s){
        var pts=new PointF[10];for(int k=0;k<10;k++){double a=-Math.PI/2+k*Math.PI/5;float rad=k%2==0?s/2:s*.21f;pts[k]=P(x+s/2+(float)Math.Cos(a)*rad,y+s/2+(float)Math.Sin(a)*rad);}
        Ink.Fill(g,c,pts);
    }
    /// <summary>One square per round: winner's colour and how the round ended. A gap marks half time.</summary>
    int DrawRoundHistory(Graphics g,Sample s,int x,int y,int w){
        var r=s.Round;var cfg=s.Config;string hist=r.History??"";
        int played=hist.Length/2,regulation=2*cfg.HalfRounds,slots=Math.Max(regulation,Math.Max(played,r.Number));
        HudText(g,"ROUNDS",hudTiny,HudDim,x,y+4);
        float left=x+60,room=w-70,gap=10,size=Math.Min(20,(room-gap*(1+(slots-1)/Math.Max(1,cfg.HalfRounds)))/Math.Max(1,slots)-3);
        float cx=left;
        for(int k=0;k<slots;k++){
            if(k==cfg.HalfRounds||k>=regulation&&(k-regulation)%3==0)cx+=gap;
            if(k<played){int team=hist[2*k]-'0';char how=hist[2*k+1];
                Box(g,Fade(Team(team),200),cx,y,size,size);float m=size*.2f,i=size-2*m;Color ic=Color.FromArgb(230,12,14,13);
                if(how=='E')using(var p=new Pen(ic,Math.Max(1.4f,size*.12f))){g.DrawLine(p,cx+m,y+m,cx+m+i,y+m+i);g.DrawLine(p,cx+m+i,y+m,cx+m,y+m+i);}
                else if(how=='T')ClockIcon(g,ic,cx+m,y+m,i);else if(how=='B')BombIcon(g,ic,cx+m,y+m,i,false);else KitIcon(g,ic,cx+m,y+m,i);
            }else{Box(g,Fade(HudInk,25),cx,y,size,size);
                if(k==played&&r.Phase!=RoundPhase.Finished)using(var p=new Pen(HudGold,1.4f))g.DrawRectangle(p,cx,y,size,size);}
            cx+=size+3;
        }
        return y+(int)size;
    }
    void DrawScoreboard(Graphics g,Sample s){
        scoreTargets.Clear();
        var r=s.Round;var cfg=s.Config;bool over=s.Result!="";
        int w=Math.Min(840,Width-30),rowH=hudMid.Height+7,band=rowH+8;
        int h=hudBig.Height+22+2*(band+5*rowH+6)+44+hudTiny.Height+16;
        int x=Width/2-w/2,y=Math.Max(62,(Height-h)/2);
        Box(g,Color.FromArgb(246,12,15,14),x,y,w,h);
        if(over){Color c=s.Result.StartsWith("Teal")?Team(0):s.Result.StartsWith("Amber")?Team(1):HudInk;HudText(g,"MATCH OVER  ·  "+s.Result,hudBig,c,x+16,y+8);}
        else HudText(g,MapCard.Name(cfg.Map)+"  ·  Bomb Defusal  ·  Round "+r.Number+(r.OvertimeBlock>0?"  ·  Overtime "+r.OvertimeBlock:""),hudMid,HudInk,x+16,y+12);
        HudText(g,"first to "+cfg.WinRounds+"  ·  click a row to watch that fly",hudTiny,HudDim,x+w-16,y+15,2);
        // columns: name, money, K, D, MVP, score, equipment, state
        int[] col={16,(int)(w*.24),(int)(w*.355),(int)(w*.405),(int)(w*.455),(int)(w*.53),(int)(w*.6),(int)(w*.68)};
        int ty=y+hudBig.Height+22;
        for(int pass=0;pass<2;pass++){
            int team=pass;
            Box(g,Fade(Team(team),70),x+8,ty,w-16,band-4);
            HudText(g,(team==0?"TEAL":"AMBER")+"  ·  "+(r.Attack==team?"Attackers":"Defenders"),hudMid,Team(team),x+col[0],ty+3);
            string[] heads={"","Money","K","D","MVP","Score","Shorts","Equipment"};
            for(int c=1;c<heads.Length;c++)HudText(g,heads[c],hudTiny,HudDim,x+col[c],ty+6);
            HudText(g,r.Score[team].ToString(),hudBig,HudInk,x+w-18,ty-2,2);
            ty+=band;
            var order=Enumerable.Range(team*5,5).OrderByDescending(i=>r.Flies[i].Score).ThenByDescending(i=>r.Flies[i].Kills).ThenBy(i=>s.Bodies[i].Knockouts).ThenBy(i=>i).ToArray();
            foreach(int slot in order){
                var b=s.Bodies[slot];var f=r.Flies[slot];
                var rowRect=new Rectangle(x+8,ty-2,w-16,rowH);scoreTargets.Add(new KeyValuePair<Rectangle,int>(rowRect,slot));
                if(slot==Selected)Box(g,Fade(HudInk,34),rowRect.X,rowRect.Y,rowRect.Width,rowRect.Height);
                Color c=b.Out?HudOff:HudInk;
                float nw=HudText(g,Vibes.Name(slot),hudMid,b.Out?HudOff:Team(team),x+col[0],ty);
                if(r.Token==BombState.Carried&&r.Carrier==slot)BombIcon(g,HudRed,x+col[0]+nw+6,ty+2,hudMid.Height*.85f,true);
                else if(f.Boost&&!b.Out)KitIcon(g,HudDim,x+col[0]+nw+6,ty+2,hudMid.Height*.8f);
                HudText(g,"$ "+f.Credits.ToString("N0"),hudMid,b.Out?HudOff:HudMoney,x+col[1],ty);
                HudText(g,f.Kills.ToString(),hudMid,c,x+col[2],ty);HudText(g,b.Knockouts.ToString(),hudMid,c,x+col[3],ty);
                if(f.Mvps>0){StarIcon(g,HudGold,x+col[4],ty+2,hudMid.Height*.8f);HudText(g,f.Mvps>1?f.Mvps.ToString():"",hudMid,HudGold,x+col[4]+hudMid.Height,ty);}
                HudText(g,f.Score.ToString(),hudMid,c,x+col[5],ty);
                HudText(g,s.Phones==null?"—":s.Phones[slot].MatchShorts.ToString(),hudMid,s.Phones!=null&&s.Frame<s.Phones[slot].LockUntil?HudGold:c,x+col[6],ty);
                var gear=new List<string>();if(f.HasRifle)gear.Add("Rifle");if(f.Sidearm>=0)gear.Add(CounterRound.Names[f.Sidearm]);
                if(f.Armor>0)gear.Add("Armor "+f.Armor);
                HudText(g,b.Out||gear.Count==0?"—":string.Join(", ",gear),hudSmall,c,x+col[7],ty+2);
                if(b.Out)HudText(g,"out",hudSmall,HudRed,x+w-16,ty+2,2);
                else{int hp=(int)Math.Ceiling(Math.Max(0,cfg.DamageLimit-b.Damage));HudText(g,hp+" HP",hudSmall,hp<=25?HudRed:HudDim,x+w-16,ty+2,2);}
                ty+=rowH;
            }
            ty+=6;
            if(pass==0){ty=DrawRoundHistory(g,s,x+16,ty+6,w-32)+16;}
        }
        string legend="Score: 2 per knockout, plant and defuse   ·   Shorts: watched this match   ·   MVP: defuser, planter of a bomb that went off, or the winner with most knockouts";
        HudText(g,legend,hudTiny,HudDim,x+w/2f,y+h-hudTiny.Height-8,1);
    }
}
}
