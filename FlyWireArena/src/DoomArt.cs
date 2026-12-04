using System;
using System.Collections.Generic;

namespace FlyWireArena {
// 3D art for doomscrolling: the big phone a fly holds up to its face, the gold lock-in ring and the
// Scroll Lab room. Meshes are in the fly's frame (x forward, y left, z up) like Biped's.
internal static class DoomArt {
    static readonly Dictionary<int,Mesh> phones=new Dictionary<int,Mesh>();
    const double Tilt=.3,HalfW=.4,HalfH=.64,Depth=.04;
    static readonly V3 C=new V3(.8,0,1.95);
    static V3 At(double u,double v,double n){
        double st=Math.Sin(Tilt),ct=Math.Cos(Tilt);
        return new V3(C.X+v*st+n*ct,C.Y+u,C.Z+v*ct-n*st);
    }
    static void Face(Mesh m,double u1,double v1,double u2,double v2,double n,int col){m.Quad(At(u1,v1,n),At(u2,v1,n),At(u2,v2,n),At(u1,v2,n),col);}
    /// <summary>The phone with what is on screen: category, the previous one while swiping, and an animation step.</summary>
    static Mesh Build(int cat,int prev,int swipe,int step){
        var m=new Mesh();
        // body: a thin box, screen side towards the fly
        int shell=0x1B1D22,rim=0x34373E;
        Face(m,-HalfW,-HalfH,HalfW,HalfH,-Depth,shell);Face(m,-HalfW,-HalfH,HalfW,HalfH,Depth,shell);
        m.Quad(At(-HalfW,-HalfH,-Depth),At(HalfW,-HalfH,-Depth),At(HalfW,-HalfH,Depth),At(-HalfW,-HalfH,Depth),rim);
        m.Quad(At(-HalfW,HalfH,-Depth),At(HalfW,HalfH,-Depth),At(HalfW,HalfH,Depth),At(-HalfW,HalfH,Depth),rim);
        m.Quad(At(-HalfW,-HalfH,-Depth),At(-HalfW,HalfH,-Depth),At(-HalfW,HalfH,Depth),At(-HalfW,-HalfH,Depth),rim);
        m.Quad(At(HalfW,-HalfH,-Depth),At(HalfW,HalfH,-Depth),At(HalfW,HalfH,Depth),At(HalfW,-HalfH,Depth),rim);
        // back: camera bump and a logo stripe, seen from the front of the fly
        Face(m,-HalfW+.06,HalfH-.2,-HalfW+.18,HalfH-.06,Depth+.012,0x0E0F12);Face(m,-.12,-.05,.12,.0,Depth+.006,0xD9412F);
        double top=HalfH-.05,bottom=-HalfH+.06,w=HalfW-.03,n=-Depth-.004;
        if(cat<0){Face(m,-w,bottom,w,top,n,0x101216);return m;}
        double split=prev>=0&&swipe>0?bottom+(top-bottom)*(1-swipe/3.0):top;
        if(split<top)Face(m,-w,split,w,top,n,Mesh.Shade(Feed.Tint[prev],.8));
        Face(m,-w,bottom,w,split,n,Feed.Tint[cat]);
        double n2=n-.004,bob=.025*Math.Sin(step*Math.PI/2);
        // the video's subject, a caption, the like / comment / share column and the progress bar
        double cy=Math.Min(split-.12,.08+bob);
        if(cy-.13>bottom+.18)Face(m,-.14,cy-.13,.12,cy+.11,n2,Feed.Accent[cat]);
        Face(m,-w+.04,bottom+.11,.08,bottom+.14,n2,0xF4F1E6);Face(m,-w+.04,bottom+.06,-.05,bottom+.09,n2,0xBFBCB2);
        for(int k=0;k<3;k++){double y=-.02-k*.1;if(y+.05<split)Face(m,w-.09,y,w-.03,y+.05,n2,k==0?0xFF4D6D:0xF4F1E6);}
        Face(m,-w,bottom,-w+2*w*(.25+.25*step),bottom+.018,n2,0xFF2E4D);
        Face(m,-.05,top-.035,.05,top-.012,n2,0x0B0C0F); // camera notch
        return m;
    }
    public static Mesh Phone(Scroller p,int frame,double time){
        int cat=p.Cat,prev=p.Prev,age=frame-p.ClipFrame,swipe=prev>=0&&age>=0&&age<9?3-age/3:0;
        int step=(int)(time*3)&3;
        int key=((cat+1)*9+(swipe>0?prev+1:0))*16+swipe*4+step;
        Mesh m;if(!phones.TryGetValue(key,out m)){m=Build(cat,swipe>0?prev:-1,swipe,step);phones[key]=m;}
        return m;
    }
    static readonly Mesh[] lockRings=new Mesh[8];
    /// <summary>The pulsing gold ring under a fly that is locked in.</summary>
    public static Mesh LockRing(double time){
        int k=(int)(time*8)&7;
        if(lockRings[k]==null){var m=new Mesh();double r=1.25+.18*Math.Sin(k*Math.PI/4);m.Ring(0,0,r,.1,.06,0xF2C14E);m.Ring(0,0,r+.28,.04,.065,0xFFE9A8,true);lockRings[k]=m;}
        return lockRings[k];
    }

    // ---------- the Scroll Lab room ----------
    public const double HalfX=15,HalfY=12;
    public static readonly Mesh Room=BuildRoom();
    static Mesh BuildRoom(){
        var m=new Mesh();
        // carpet with a checker, a round rug in the middle and a charging pillar
        for(int x=-6;x<6;x++)for(int y=-5;y<5;y++)m.Flat(x*2.5,y*2.4,2.5,2.4,0,(x+y)%2==0?0x3A3354:0x41395E);
        m.Ring(0,0,4.6,4.6,.01,0x5B4B8A);m.Ring(0,0,4.6,.12,.02,0xF2C14E,true);m.Ring(0,0,3.2,.05,.02,0x8D7BC4);
        m.Box(-.55,-.55,.55,.55,0,1.25,0x2B2F3A,0x50F0FF);
        for(int k=0;k<10;k++){double a=Math.PI*2*(k+.5)/10;V3 p=new V3(.6*Math.Cos(a),.6*Math.Sin(a),1.0);
            m.Strut(p,new V3(5.4*Math.Cos(a),5.4*Math.Sin(a),.03),.025,0x1B1D22);} // charging cables to every spot
        // low walls on three sides, a tall back wall with a giant phone screen
        int wall=0x6D5F8F,cap=0x8F80B5;
        m.Box(-HalfX-.4,-HalfY,-HalfX,HalfY,0,2.3,wall,cap);m.Box(HalfX,-HalfY,HalfX+.4,HalfY,0,2.3,wall,cap);
        m.Box(-HalfX-.4,HalfY,HalfX+.4,HalfY+.4,0,1.6,wall,cap);
        m.Box(-HalfX-.4,-HalfY-.4,HalfX+.4,-HalfY,0,6.5,0x584B78,0x7A6BA3);
        m.Box(-5,-HalfY+.02,5,-HalfY+.3,.8,6.1,0x15161A,0x15161A);
        foreach(var neon in new[]{new[]{-HalfX+.02,0x50F0FF},new[]{HalfX-.04,0xE040C8}}){
            double x=neon[0];m.Box(x,-HalfY+.5,x+.02,HalfY-.5,2.0,2.12,(int)neon[1],(int)neon[1]);}
        // posters: one per category, on the side walls
        for(int k=0;k<Feed.Count;k++){
            double y=-9+k%4*5.2,x=k<4?-HalfX+.02:HalfX-.02;int tint=Feed.Tint[k];
            m.Quad(new V3(x,y-1.1,.5),new V3(x,y+1.1,.5),new V3(x,y+1.1,2.0),new V3(x,y-1.1,2.0),tint);
            double inner=k<4?x+.01:x-.01;
            m.Quad(new V3(inner,y-.45,.95),new V3(inner,y+.45,.95),new V3(inner,y+.45,1.55),new V3(inner,y-.45,1.55),Feed.Accent[k]);
        }
        // a patch of grass to touch, and beanbags in the corners
        m.Flat(9,6.5,4.5,4,.015,0x4F9A3A);
        for(int k=0;k<40;k++){double gx=9.2+(k*37%43)/10.0,gy=6.7+(k*53%37)/10.0;m.Strut(new V3(gx,gy,.02),new V3(gx+.05,gy+.03,.35+(k%5)*.06),.035,k%2==0?0x6DBB4F:0x3E8030);}
        m.Ellipsoid(-12,-9,.55,1.5,1.3,.6,0xD9412F);m.Ellipsoid(12,-9,.55,1.5,1.3,.6,0x387A8A);
        m.Ellipsoid(-12,9,.55,1.4,1.4,.6,0xDDA950);m.Ellipsoid(-9.6,9.6,.5,1.2,1.1,.5,0x69B9AF);
        return m;
    }
    static readonly Dictionary<int,Mesh> wallScreens=new Dictionary<int,Mesh>();
    /// <summary>The back wall mirrors the watched fly's phone.</summary>
    public static Mesh WallScreen(int cat,int step){
        int key=(cat+1)*4+step;Mesh m;if(wallScreens.TryGetValue(key,out m))return m;
        m=new Mesh();double y=-HalfY+.32;int tint=cat<0?0x202228:Feed.Tint[cat],accent=cat<0?0x2B2F3A:Feed.Accent[cat];
        m.Quad(new V3(-4.7,y,1.1),new V3(4.7,y,1.1),new V3(4.7,y,5.8),new V3(-4.7,y,5.8),tint);
        double bob=.25*Math.Sin(step*Math.PI/2);
        m.Quad(new V3(-1.4,y+.01,2.6+bob),new V3(1.4,y+.01,2.6+bob),new V3(1.4,y+.01,4.6+bob),new V3(-1.4,y+.01,4.6+bob),accent);
        m.Quad(new V3(-4.2,y+.01,1.5),new V3(1,y+.01,1.5),new V3(1,y+.01,1.75),new V3(-4.2,y+.01,1.75),0xF4F1E6);
        m.Quad(new V3(-4.7,y+.01,1.1),new V3(-4.7+9.4*(.25+.25*step),y+.01,1.1),new V3(-4.7+9.4*(.25+.25*step),y+.01,1.22),new V3(-4.7,y+.01,1.22),0xFF2E4D);
        wallScreens[key]=m;return m;
    }
}
}
