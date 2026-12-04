using System;
using System.Drawing;

namespace FlyWireArena {
// Round damage report for the watched fly, shown under the result banner and for a few seconds after the fly is
// knocked out: per opponent, the damage it dealt and took this round, in how many hits, and who knocked out whom.
// Written for C# 5: Build.cmd uses the .NET Framework compiler.
internal sealed partial class ArenaView {
    void DrawDamageReport(Graphics g,Sample s,int me){
        var r=s.Round;var f=r.Flies[me];if(f.DamageTo==null||f.HitsTo==null)return;
        int foe=1-s.Bodies[me].Team;if(foe<0||foe>1)return;
        int row=hudSmall.Height+6,w=Math.Min(460,Width-40),x=Width/2-w/2;
        int y=(int)(Height*.24)+hudHuge.Height+hudMid.Height+34;
        int h=hudMid.Height+16+row*6;
        Box(g,HudBackStrong,x,y,w,h);
        HudText(g,"DAMAGE REPORT  ·  FLY "+(me+1),hudMid,HudInk,x+12,y+6);
        y+=hudMid.Height+12;
        float given=x+w*.34f,taken=x+w*.67f;
        HudText(g,"Opponent",hudTiny,HudDim,x+12,y);HudText(g,"Damage given",hudTiny,HudDim,given,y);HudText(g,"Damage taken",hudTiny,HudDim,taken,y);
        y+=row;
        for(int j=foe*5;j<foe*5+5;j++){
            var o=r.Flies[j];
            int hitsGiven=f.HitsTo[j],hitsTaken=o.HitsTo==null?0:o.HitsTo[me];
            double dealt=f.DamageTo[j],received=o.DamageTo==null?0:o.DamageTo[me];
            bool knocked=o.KnockedBy==me,knockedMe=f.KnockedBy==j,quiet=hitsGiven==0&&hitsTaken==0&&!knocked&&!knockedMe;
            HudText(g,"Fly "+(j+1),hudSmall,quiet?Fade(Team(foe),110):Team(foe),x+12,y);
            HudText(g,Hits(dealt,hitsGiven)+(knocked?"   KO":""),hudSmall,hitsGiven>0||knocked?HudInk:HudDim,given,y);
            HudText(g,Hits(received,hitsTaken)+(knockedMe?"   KO":""),hudSmall,hitsTaken>0||knockedMe?HudRed:HudDim,taken,y);
            y+=row;
        }
    }
    static string Hits(double damage,int hits){return hits==0?"–":(int)Math.Round(damage)+" in "+hits+(hits==1?" hit":" hits");}
}
}
