using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace FlyWireArena {
internal static class MapCard {
    public static string Name(ArenaMap map){return map==ArenaMap.Dust2?"Dust II":map==ArenaMap.Trenches?"Silt Crossing":map==ArenaMap.SmallCity?"Market Square":"Observation Chamber";}
    public static string Description(ArenaMap map){return map==ArenaMap.Trenches?"Recessed timber walks rise to one muddy crossing. Two outer lanes connect the team bases.":map==ArenaMap.SmallCity?"Shopfront alleys and open boulevards meet at the market square.":"A round observation floor for food competition and contact matches.";}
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
        if(s.Round!=null){
            var r=s.Round;var actor=r.Flies[Selected];bool attacking=b.Team==r.Attack;
            string team0=r.Attack==0?"Teal attacks":"Teal defends",team1=r.Attack==1?"Amber attacks":"Amber defends";
            FillRect(g,bg,mid,13,width,91);
            center(team0+"   "+r.Score[0]+"  –  "+r.Score[1]+"   "+team1,subtitle,Ink.Text,mid,17,width,24);
            int left=Math.Max(0,(int)Math.Ceiling((r.Deadline-s.Frame)*World.Dt));
            center("Round "+r.Number+"   ·   "+(r.Phase==RoundPhase.Buy?"Buy phase":r.Phase==RoundPhase.Live?"Round live":r.Phase==RoundPhase.Planted?"Bomb planted":r.Phase==RoundPhase.Result?"Round won":r.Phase==RoundPhase.Next?"Next round":r.Phase.ToString())+"   ·   "+TimeSpan.FromSeconds(left).ToString(@"mm\:ss"),subtitle,Ink.Amber,mid,41,width,22);
            string token=r.Token==BombState.Carried?"Fly "+(r.Carrier+1):r.Token==BombState.Planted?(r.Site==0?"Site A":"Site B"):r.Token.ToString();
            center("Alive "+s.Bodies.Count(x=>!x.Out&&x.Team==0)+" / "+s.Bodies.Count(x=>!x.Out&&x.Team==1)+"     ·     Bomb "+token,small,Ink.Muted,mid,68,width,25);
            for(int slot=0;slot<10;slot++){int x=mid+(slot<5?8:width-77)+(slot%5)*14;
                FillRect(g,s.Bodies[slot].Out?Ink.Muted:slot<5?Ink.Green:Ink.Amber,x,96,10,3);}
            int y=Height-96;FillRect(g,bg,16,y,Math.Min(Width-32,640),80);
            Ink.Label(g,Ink.FlyName(Selected,b.Team)+"   ·   "+(attacking?"Attacker":"Defender")+"   ·   "+actor.Credits+" credits",subtitle,Ink.Text,28,y+6);
            string state=b.Out?"Spectating":b.Flight==FlightState.Grounded?"Grounded":"Flying";
            Ink.Label(g,state+"   ·   "+(actor.Gear<0?"No equipment":CounterRound.Names[actor.Gear]+"   "+b.Loaded+" / "+b.Stock)+(actor.Shield?"   ·   Armor "+actor.Armor:"")+(actor.Boost?"   ·   Kit":"")+"   ·   "+Math.Max(0,(int)(cfg.DamageLimit-b.Damage))+" HP",small,Ink.Muted,28,y+34);
            string action=r.Phase==RoundPhase.Result?r.Reason:r.Phase==RoundPhase.Next?"Waiting for next round":r.Phase==RoundPhase.Buy?actor.Decision:
                b.Out?"Spectating":actor.Working?(r.Phase==RoundPhase.Planted?"Defusing":"Planting"):
                b.Handling==ToolState.Reloading?"Reloading":b.Handling==ToolState.Switching?"Switching equipment":
                b.Action=="Replanning"?actor.Route.Status:b.Action;
            if(r.OvertimeBlock>0)action+="   ·   OT "+r.OvertimeBlock;
            if(r.Phase==RoundPhase.Buy){string choices=string.Join(", ",Enumerable.Range(1,4).Where(k=>!actor.Owns((ShopItem)k)&&(!attacking||k!=4)&&actor.Credits>=cfg.Price((ShopItem)k)).Select(k=>CounterRound.Names[k]));
                action=(actor.LastPurchase==""?actor.Decision:actor.LastPurchase)+(choices==""?"":"   ·   Can buy "+choices);}
            if(actor.Working)action+="   "+Math.Min(100,(int)(100*actor.Steps*World.Dt/(r.Phase==RoundPhase.Live?cfg.PlantTime:cfg.DefuseTime*(actor.Boost?.5:1))))+"%";
            Ink.Label(g,action+(s.Result==""?"":"   ·   "+s.Result),small,Ink.Amber,28,y+54);return;
        }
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
        Ink.Label(g,(Follow?"Following":"Overview")+" · "+(b.Out?"Out":b.Flight==FlightState.Grounded?"Grounded":"Flying")+" · "+cond,small,Ink.Muted,33,sy+39);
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
