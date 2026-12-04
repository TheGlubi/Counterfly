using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace FlyWireArena {
internal struct Triangle {
    public V3 A,B,C;public int Color,ColorA,ColorB,ColorC;
    public Triangle(V3 a,V3 b,V3 c,int col){A=a;B=b;C=c;Color=ColorA=ColorB=ColorC=col;}
}
internal sealed class Mesh : List<Triangle> {
    internal HardwareScene.PointColor[] Stream;
    internal V3[] Points;internal int[] Indices;
    public void Index(){
        if(Points!=null)return;
        var points=new List<V3>();var table=new Dictionary<V3,int>();Indices=new int[Count*3];
        for(int i=0;i<Count;i++){var tri=this[i];for(int k=0;k<3;k++){
            var p=k==0?tri.A:k==1?tri.B:tri.C;int index;
            if(!table.TryGetValue(p,out index)){index=points.Count;points.Add(p);table.Add(p,index);}
            Indices[3*i+k]=index;
        }}Points=points.ToArray();
    }
    public static int RGB(int rgb){return unchecked((int)0xff000000)|rgb;}
    public static int Shade(int color,double light){
        return RGB(((int)(((color>>16)&255)*light)<<16)|((int)(((color>>8)&255)*light)<<8)|(int)((color&255)*light));
    }
    public void Tri(V3 a,V3 b,V3 c,int col){Add(new Triangle(a,b,c,RGB(col)));}
    public void Quad(V3 a,V3 b,V3 c,V3 d,int col){Tri(a,b,c,col);Tri(a,c,d,col);}
    public void Flat(double x,double y,double w,double d,double z,int col){
        Quad(new V3(x,y,z),new V3(x+w,y,z),new V3(x+w,y+d,z),new V3(x,y+d,z),col);
    }
    public void Box(double l,double b,double r,double t,double z,double h,int col,int roof) {
        var a=new V3(l,b,z);var c=new V3(r,b,z);var d=new V3(r,t,z);var e=new V3(l,t,z);
        var A=new V3(l,b,h);var C=new V3(r,b,h);var D=new V3(r,t,h);var E=new V3(l,t,h);
        Quad(a,c,C,A,col);Quad(c,d,D,C,Shade(col,.83));Quad(d,e,E,D,Shade(col,.93));Quad(e,a,A,E,Shade(col,.75));
        Quad(A,C,D,E,roof);
    }
    public void Ring(double x,double y,double radius,double width,double z,int col,bool dashed=false){
        for(int i=0;i<72;i++){if(dashed&&i%4>=2)continue;
            double a=i*Math.PI/36,b=(i+1)*Math.PI/36;
            Quad(new V3(x+radius*Math.Cos(a),y+radius*Math.Sin(a),z),new V3(x+radius*Math.Cos(b),y+radius*Math.Sin(b),z),
                new V3(x+(radius-width)*Math.Cos(b),y+(radius-width)*Math.Sin(b),z),new V3(x+(radius-width)*Math.Cos(a),y+(radius-width)*Math.Sin(a),z),col);}
    }
    public void Ellipsoid(double x,double y,double z,double rx,double ry,double rz,int color,bool stripe=false){
        const int rows=16,cols=28;
        Func<int,int,V3> point=(i,j)=>{double a=-Math.PI/2+i*Math.PI/rows,t=j*2*Math.PI/cols;
            return new V3(x+rx*Math.Sin(a),y+ry*Math.Cos(a)*Math.Cos(t),z+rz*Math.Cos(a)*Math.Sin(t));};
        Func<V3,int,int> light=(p,band)=>{
            double nx=(p.X-x)/(rx*rx),ny=(p.Y-y)/(ry*ry),nz=(p.Z-z)/(rz*rz);
            double k=(.26*nx-.42*ny+.85*nz)/Math.Sqrt(nx*nx+ny*ny+nz*nz);
            double v=.69+.28*World.Clamp((k+.38)/1.15)+(k>.91?.025:0)-(stripe&&band%4==1?.12:0);
            return Shade(color,v);};
        for(int i=0;i<rows;i++)for(int j=0;j<cols;j++){
            V3 a=point(i,j),b=point(i+1,j),c=point(i+1,j+1),d=point(i,j+1);
            int ca=light(a,i),cb=light(b,i),cc=light(c,i),cd=light(d,i);
            Add(new Triangle(a,b,c,cb){ColorA=ca,ColorB=cb,ColorC=cc});
            Add(new Triangle(a,c,d,cd){ColorA=ca,ColorB=cc,ColorC=cd});
        }
    }
    // Narrow triangular struts give legs and veins visible thickness from any direction.
    public void Strut(V3 a,V3 b,double r,int col){
        double x=b.X-a.X,y=b.Y-a.Y,z=b.Z-a.Z,len=Math.Sqrt(x*x+y*y+z*z);if(len<.0001)return;
        x/=len;y/=len;z/=len;
        double flat=Math.Sqrt(x*x+y*y);double ux=flat<.0001?1:-y/flat,uy=flat<.0001?0:x/flat;
        double vx=-z*uy,vy=z*ux,vz=x*uy-y*ux;
        var delta=new V3[3];
        for(int k=0;k<3;k++){double c=r*Math.Cos(k*2*Math.PI/3),s=r*Math.Sin(k*2*Math.PI/3);
            delta[k]=new V3(c*ux+s*vx,c*uy+s*vy,s*vz);}
        for(int k=0;k<3;k++){V3 p=delta[k],q=delta[(k+1)%3];
            Quad(new V3(a.X+p.X,a.Y+p.Y,a.Z+p.Z),new V3(a.X+q.X,a.Y+q.Y,a.Z+q.Z),
                new V3(b.X+q.X,b.Y+q.Y,b.Z+q.Z),new V3(b.X+p.X,b.Y+p.Y,b.Z+p.Z),col);}

    }
}
internal sealed class ChaseRig {
    public double Offset,Pitch=.48,Distance=9,Arm,Heading;public V3 Focus,Eye;int watched=-1;double liftedPitch;
    public void Recenter(){Offset=0;Pitch=.48;Distance=9;watched=-1;}
    public void Orbit(double horizontal,double vertical){Offset+=horizontal;Pitch=World.Clamp(Pitch+vertical,.18,1.35);}
    public void Zoom(double factor){Distance=World.Clamp(Distance*factor,4,27);}
    public void Update(Body target,int id,bool city,double elapsed,bool trench=false,bool dust=false){
        var anchor=new V3(target.X,target.Y,target.Z+1.34);bool reset=id!=watched||City.Distance(Focus,anchor)>5;
        double blend=1-Math.Exp(-Math.Min(elapsed,.15)*12);
        if(reset){Focus=anchor;Heading=target.Angle;Arm=Distance;watched=id;}
        else {
            Focus.X+=(anchor.X-Focus.X)*blend;Focus.Y+=(anchor.Y-Focus.Y)*blend;Focus.Z+=(anchor.Z-Focus.Z)*blend;
            if(trench&&(Trench.Ray(anchor,Focus,.12)<1||Focus.Z<Landscape.Height(Focus.X,Focus.Y)+.4))Focus=anchor;
            if(city && !City.Clear(anchor,Focus,.1))Focus=anchor;
            Heading+=City.Wrap(target.Angle-Heading)*blend;
        }
        double angle=Heading+Offset, pitch=Pitch;
        Func<double,V3> desired=h=>new V3(Focus.X-Distance*Math.Cos(angle)*Math.Cos(h),Focus.Y-Distance*Math.Sin(angle)*Math.Cos(h),Focus.Z+Distance*Math.Sin(h));
        Func<V3,double> clearance=p=>{
            if(dust)return DustMap.Data.Ray(Focus,p);
            if(trench)return Trench.Ray(Focus,p,.22);
            double value=1;if(city)foreach(var lot in City.Lots)value=Math.Min(value,lot.Ray(Focus,p,.22));return value;};
        double low=clearance(desired(pitch))*Distance;
        double lift=World.Clamp((3.9-low)/1.7);
        double targetPitch=pitch+(Math.Max(pitch,trench?1.15:1.25)-pitch)*lift;
        liftedPitch=reset?targetPitch:liftedPitch+(targetPitch-liftedPitch)*(1-Math.Exp(-elapsed*9));
        V3 end=desired(liftedPitch);double fraction=clearance(end);
        double limit=Distance*fraction*(fraction<1?.94:1);
        Arm=limit<Arm?limit:Arm+(limit-Arm)*(1-Math.Exp(-elapsed*5));
        Eye=new V3(Focus.X+(end.X-Focus.X)*Arm/Distance,Focus.Y+(end.Y-Focus.Y)*Arm/Distance,Focus.Z+(end.Z-Focus.Z)*Arm/Distance);
        if(trench||dust){double t=dust?DustMap.Data.Ray(anchor,Eye):Trench.Ray(anchor,Eye,.15);if(t<1){t*=.96;Eye=new V3(anchor.X+(Eye.X-anchor.X)*t,anchor.Y+(Eye.Y-anchor.Y)*t,anchor.Z+(Eye.Z-anchor.Z)*t);Focus=anchor;}}
        if(trench){
            var bodyCenter=new V3(target.X,target.Y,target.Z+.85);
            double visible=Trench.Ray(bodyCenter,Eye,.15);
            if(visible<1){visible*=.95;Eye=new V3(bodyCenter.X+(Eye.X-bodyCenter.X)*visible,bodyCenter.Y+(Eye.Y-bodyCenter.Y)*visible,bodyCenter.Z+(Eye.Z-bodyCenter.Z)*visible);}
        }
        if(city && !City.Clear(anchor,Eye,.12)){
            double safe=1;foreach(var lot in City.Lots)safe=Math.Min(safe,lot.Ray(anchor,Eye,.16));
            safe*=.94;
            Eye=new V3(anchor.X+(Eye.X-anchor.X)*safe,anchor.Y+(Eye.Y-anchor.Y)*safe,anchor.Z+(Eye.Z-anchor.Z)*safe);
            Focus=anchor;
        }
    }
}
// Small z-buffer renderer for streets and close cameras. Triangles crossing the near plane are clipped before projection.
internal sealed class StreetView : IDisposable {
    HardwareScene hardware;long retryGraphicsAt;public IntPtr Window;public int Quality=4;public string FallbackReason="";
    ArenaMap activeMap;
    public string Description {get{return hardware==null?"CPU · native "+w+" × "+h+" · single sample":"Direct3D · native "+w+" × "+h+" · "+(hardware.Samples==0?"single sample":hardware.Samples+"× edge smoothing");}}
    public void Fallback(Exception e){FallbackReason=e.Message;if(hardware!=null)hardware.Dispose();long seconds=hardware!=null?2:30;
        hardware=null;retryGraphicsAt=System.Diagnostics.Stopwatch.GetTimestamp()+seconds*System.Diagnostics.Stopwatch.Frequency;
        cached=false;w=h=0;}
    struct Vertex {public double X,Y,Z;public Vertex(double x,double y,double z){X=x;Y=y;Z=z;}}
    const double Near=.22;
    int w,h;int[] pixels;float[] depth;GCHandle pin;Bitmap bitmap;
    V3 eye,right,up,forward;double lens,cx,cy;
    int[] background;float[] backgroundDepth;
    V3 fixedEye,fixedLook;int fixedW,fixedH;double fixedDx,fixedDy,fixedFov;
    bool cached;ArenaMap fixedMap;
    public void StaticScenery(ArenaMap map,bool overview,V3 camera,V3 look,double fov,double dx,double dy){
        activeMap=map;if(map==ArenaMap.Dust2){DustMap.Data.Draw(this);return;}
        if(map==ArenaMap.ScrollRoom){Draw(DoomArt.Room);return;}
        if(hardware!=null){Draw(map==ArenaMap.SmallCity?CityArt.Streets:map==ArenaMap.Trenches?Trench.Ground:CityArt.Disk);
            if(map!=ArenaMap.Chamber){var blocks=map==ArenaMap.Trenches?Trench.Solids:City.Lots;var art=map==ArenaMap.Trenches?Trench.Banks:CityArt.Blocks;
                for(int i=0;i<blocks.Length;i++)if(BlockVisible(blocks[i]))Draw(art[i]);}return;}
        if(overview&&cached&&fixedW==w&&fixedH==h&&fixedMap==map&&fixedFov==fov&&fixedDx==dx&&fixedDy==dy&&
            camera.X==fixedEye.X&&camera.Y==fixedEye.Y&&camera.Z==fixedEye.Z&&look.X==fixedLook.X&&look.Y==fixedLook.Y&&look.Z==fixedLook.Z){
            Array.Copy(background,pixels,pixels.Length);Array.Copy(backgroundDepth,depth,depth.Length);return;
        }
        bool city=map==ArenaMap.SmallCity;
        Draw(city?CityArt.Streets:map==ArenaMap.Trenches?Trench.Ground:CityArt.Disk);
        if(map==ArenaMap.Trenches)for(int i=0;i<Trench.Solids.Length;i++)if(BlockVisible(Trench.Solids[i]))Draw(Trench.Banks[i]);
        if(city)for(int i=0;i<City.Lots.Length;i++)if(BlockVisible(City.Lots[i]))Draw(CityArt.Blocks[i]);
        if(!overview)return;
        if(background==null||background.Length!=pixels.Length){background=new int[pixels.Length];backgroundDepth=new float[depth.Length];}
        Array.Copy(pixels,background,pixels.Length);Array.Copy(depth,backgroundDepth,depth.Length);
        fixedW=w;fixedH=h;fixedEye=camera;fixedLook=look;fixedDx=dx;fixedDy=dy;fixedFov=fov;fixedMap=map;cached=true;
    }
    readonly Vertex[] clip=new Vertex[4],input=new Vertex[3];
    public void Begin(int width,int height,V3 camera,V3 look,double fov,double dx=0,double dy=0){
        int nw=Math.Max(8,width),nh=Math.Max(8,height);
        if(hardware==null&&Window!=IntPtr.Zero&&!Platform.Mono&&System.Diagnostics.Stopwatch.GetTimestamp()>=retryGraphicsAt){
            try{hardware=new HardwareScene(Window);FreeBitmap();pixels=null;depth=null;background=null;backgroundDepth=null;cached=false;FallbackReason="";}
            catch(Exception e){Fallback(e);}
        }
        if(hardware==null){
            if(nw!=w||nh!=h||bitmap==null){FreeBitmap();w=nw;h=nh;pixels=new int[w*h];depth=new float[w*h];pin=GCHandle.Alloc(pixels,GCHandleType.Pinned);
                bitmap=new Bitmap(w,h,w*4,PixelFormat.Format32bppRgb,pin.AddrOfPinnedObject());}
            Array.Clear(depth,0,depth.Length);
            for(int y=0;y<h;y++){int col=Mesh.Shade(0xb5b9a9,.81+.16*y/h);int stop=(y+1)*w;for(int i=y*w;i<stop;i++)pixels[i]=col;}
        }else{w=nw;h=nh;}
        eye=camera;double x=look.X-eye.X,yv=look.Y-eye.Y,z=look.Z-eye.Z;
        double d=Math.Sqrt(x*x+yv*yv+z*z),flat=Math.Sqrt(x*x+yv*yv);
        forward=new V3(x/d,yv/d,z/d);right=new V3(yv/flat,-x/flat,0);up=new V3(-x*z/(d*flat),-yv*z/(d*flat),flat/d);
        lens=h*.5/Math.Tan(fov*.5);cx=w*(.5+dx/width);cy=h*(.5+dy/height);
        if(hardware!=null)hardware.Begin(w,h,Quality,eye,right,up,forward,lens,cx,cy);
    }
    Vertex View(V3 p){double x=p.X-eye.X,y=p.Y-eye.Y,z=p.Z-eye.Z;
        return new Vertex(x*right.X+y*right.Y,x*up.X+y*up.Y+z*up.Z,x*forward.X+y*forward.Y+z*forward.Z);}
    Vertex Project(Vertex p){double q=1/p.Z;return new Vertex(cx+lens*p.X*q,cy-lens*p.Y*q,q);}
    public bool Marker(V3 p,Size client,out PointF screen,bool occlusion=true){
        var v=View(p);screen=new PointF(-300,-300);if(v.Z<Near)return false;var q=Project(v);int x=(int)q.X,y=(int)q.Y;
        if(x<0||y<0||x>=w||y>=h||(occlusion&&(hardware==null?depth[y*w+x]>q.Z*1.05:activeMap==ArenaMap.Dust2?DustMap.Data.Ray(eye,p)<.995:activeMap==ArenaMap.Trenches?Trench.Ray(eye,p,0)<.995:activeMap==ArenaMap.SmallCity&&!City.Clear(eye,p,0))))return false;
        screen=new PointF((float)(q.X*client.Width/w),(float)(q.Y*client.Height/h));return true;
    }
    internal bool BodyMarker(V3 point,Size client,out PointF center,out double pixelsPerUnit){
        pixelsPerUnit=0;
        if(!Marker(point,client,out center,false))return false;
        if(activeMap==ArenaMap.Dust2&&DustMap.Data.Ray(eye,point)<.995)return false;
        if(activeMap==ArenaMap.Trenches && Trench.Ray(eye,point,0)<.995)return false;
        if(activeMap==ArenaMap.SmallCity && !City.Clear(eye,point,0))return false;
        pixelsPerUnit=lens*client.Height/(h*View(point).Z);
        return true;
    }
    void Raster(Vertex a,Vertex b,Vertex c,int col){
        a=Project(a);b=Project(b);c=Project(c);
        if((a.X<0&&b.X<0&&c.X<0)||(a.Y<0&&b.Y<0&&c.Y<0)||(a.X>=w&&b.X>=w&&c.X>=w)||(a.Y>=h&&b.Y>=h&&c.Y>=h))return;
        Vertex swap;
        if(a.Y>b.Y){swap=a;a=b;b=swap;}if(b.Y>c.Y){swap=b;b=c;c=swap;}if(a.Y>b.Y){swap=a;a=b;b=swap;}
        double dy=c.Y-a.Y;if(dy<.001)return;
        double ax=(c.X-a.X)/dy,az=(c.Z-a.Z)/dy;
        double middleX=a.X+(b.Y-a.Y)*ax,span=b.X-middleX;
        if(Math.Abs(span)*dy<.12)return;
        double slopeZ=(b.Z-(a.Z+(b.Y-a.Y)*az))/span;
        // Scan covered spans; depth is affine in reciprocal distance after projection.
        for(int half=0;half<2;half++){
            Vertex lo=half==0?a:b,hi=half==0?b:c;
            int top=Math.Max(0,(int)Math.Ceiling(lo.Y-.5)),bottom=Math.Min(h,(int)Math.Ceiling(hi.Y-.5));
            if(top>=bottom)continue;
            double side=(hi.X-lo.X)/(hi.Y-lo.Y);
            double x1=a.X+(top+.5-a.Y)*ax,x2=lo.X+(top+.5-lo.Y)*side;
            double z1=a.Z+(top+.5-a.Y)*az;
            for(int y=top;y<bottom;y++,x1+=ax,x2+=side,z1+=az){
                int left=Math.Max(0,(int)Math.Ceiling(Math.Min(x1,x2)-.5)),end=Math.Min(w,(int)Math.Ceiling(Math.Max(x1,x2)-.5));
                double z=z1+(left+.5-x1)*slopeZ;int row=y*w;
                for(int at=row+left;at<row+end;at++,z+=slopeZ)if(z>depth[at]){depth[at]=(float)z;pixels[at]=col;}
            }
        }
    }
    void Draw(V3 a,V3 b,V3 c,int col){
        DrawView(View(a),View(b),View(c),col);
    }
    void DrawView(Vertex va,Vertex vb,Vertex vc,int col){
        if(va.Z>=Near&&vb.Z>=Near&&vc.Z>=Near){Raster(va,vb,vc,col);return;}
        if(va.Z<Near&&vb.Z<Near&&vc.Z<Near)return;
        input[0]=va;input[1]=vb;input[2]=vc;int n=0;
        for(int i=0;i<3;i++){Vertex p=input[(i+2)%3],q=input[i];if((p.Z>=Near)!=(q.Z>=Near)){
            double f=(Near-p.Z)/(q.Z-p.Z);clip[n++]=new Vertex(p.X+f*(q.X-p.X),p.Y+f*(q.Y-p.Y),Near);}
            if(q.Z>=Near)clip[n++]=q;}
        for(int i=1;i+1<n;i++)Raster(clip[0],clip[i],clip[i+1],col);
    }
    internal bool DrawMap(MapMaterials materials){if(hardware==null)return false;hardware.DrawMap(materials.Items);return true;}
    public void Draw(Mesh m){if(hardware!=null){hardware.Draw(m);return;}foreach(var f in m)Draw(f.A,f.B,f.C,f.Color);}
    public bool BlockVisible(Lot lot){
        var c=View(new V3((lot.Left+lot.Right)/2,(lot.Top+lot.Bottom)/2,(lot.Height+lot.Base)/2));
        double radius=.55*Math.Sqrt(Math.Pow(lot.Right-lot.Left+1,2)+Math.Pow(lot.Top-lot.Bottom+1,2)+Math.Pow(lot.Height-lot.Base+(lot.Base<0?6:0),2));
        if(c.Z+radius<Near)return false;if(c.Z<=radius)return true;
        var p=Project(c);double e=(lens+Math.Max(Math.Abs(p.X-cx),Math.Abs(p.Y-cy)))*radius/(c.Z-radius);
        return p.X+e>=0&&p.X-e<w&&p.Y+e>=0&&p.Y-e<h;
    }
    Vertex[] flyPoints=new Vertex[0];
    public void Fly(Mesh m,Body b,int id,double lean,double squash,double lift){
        var center=View(new V3(b.X,b.Y,b.Z+.75));const double radius=2.6;
        if(center.Z+radius<Near)return;
        if(center.Z>radius){
            var screen=Project(center);double extent=(lens+Math.Max(Math.Abs(screen.X-cx),Math.Abs(screen.Y-cy)))*radius/(center.Z-radius);
            if(screen.X+extent<0||screen.Y+extent<0||screen.X-extent>w||screen.Y-extent>h)return;
        }
        if(hardware!=null){hardware.Pose(b,lean,squash,lift);hardware.Draw(m);return;}
        double co=Math.Cos(b.Angle),si=Math.Sin(b.Angle);
        m.Index();if(flyPoints.Length<m.Points.Length)flyPoints=new Vertex[m.Points.Length];
        for(int k=0;k<m.Points.Length;k++){
            V3 p=m.Points[k];double x=p.X+lean*p.Z;
            flyPoints[k]=View(new V3(b.X+x*co-p.Y*si,b.Y+x*si+p.Y*co,b.Z+p.Z*squash+lift));
        }
        for(int k=0;k<m.Count;k++){int at=3*k;
            DrawView(flyPoints[m.Indices[at]],flyPoints[m.Indices[at+1]],flyPoints[m.Indices[at+2]],(m[k].Color&0xffffff)|((id+1)<<24));}
    }
    public void Present(Graphics g,Size size){
        if(hardware!=null){hardware.Present(g);return;}
        // The spare byte in the RGB surface identifies visible fly pixels. A one-pixel
        // silhouette survives occlusion and zoom without inflating physical bodies.
        for(int y=1;y<h-1;y++)for(int i=y*w+1,end=i+w-2;i<end;i++){
            int id=pixels[i]>>24;if(id<0)continue;
            if((pixels[i-1]>>24)!=id||(pixels[i+1]>>24)!=id||(pixels[i-w]>>24)!=id||(pixels[i+w]>>24)!=id)
                pixels[i]=(id<<24)|0x30312b;
        }
        // Mono's GDI+ (Linux) reads the spare byte as alpha, which turns fly pixels white.
        // Fill it in after the silhouette pass; Begin repaints every pixel next frame.
        if(Platform.Mono)for(int i=0;i<pixels.Length;i++)pixels[i]|=unchecked((int)0xff000000);
        g.DrawImageUnscaled(bitmap,0,0);}
    public void Dispose(){if(hardware!=null)hardware.Dispose();FreeBitmap();}
    void FreeBitmap(){if(bitmap!=null){bitmap.Dispose();bitmap=null;}if(pin.IsAllocated)pin.Free();}
}
}
