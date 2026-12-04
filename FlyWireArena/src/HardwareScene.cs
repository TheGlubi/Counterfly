using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace FlyWireArena {
// Native Direct3D 9 fixed-function geometry; no additional runtime or shader compiler.
// The resolved surface is composited into the same WinForms buffer as the native HUD.
internal sealed partial class HardwareScene : IDisposable {
    [DllImport("d3d9.dll")] static extern IntPtr Direct3DCreate9(uint sdk);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst,int x,int y,int width,int height,IntPtr src,int sx,int sy,uint op);
    [StructLayout(LayoutKind.Sequential)] struct PresentParams{
        public int Width,Height,Format,Count,Samples,Quality,Swap;public IntPtr Window;
        public int Windowed,AutoDepth,DepthFormat,Flags,Refresh,Interval;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct PointColor{
        public float X,Y,Z;public int Color;
        public PointColor(V3 p,int color){X=(float)p.X;Y=(float)p.Y;Z=(float)p.Z;Color=color;}
    }
    delegate int CreateDevice(IntPtr d,int adapter,int type,IntPtr window,int flags,ref PresentParams p,out IntPtr dev);
    delegate int Target(IntPtr d,int w,int h,int format,int samples,int quality,int flag,out IntPtr surf,IntPtr shared);
    delegate int Plain(IntPtr d,int w,int h,int format,int pool,out IntPtr surf,IntPtr shared);
    delegate int SetTarget(IntPtr d,int index,IntPtr surface);
    delegate int SetDepth(IntPtr d,IntPtr depth);
    delegate int State(IntPtr d,int key,int value);
    delegate int One(IntPtr d,int value);
    delegate int NoArgs(IntPtr d);
    delegate int Clear(IntPtr d,int count,IntPtr rect,int flags,int color,float z,int stencil);
    delegate int Transform(IntPtr d,int which,[In]float[] matrix);
    delegate int Primitive(IntPtr d,int type,int count,[In]PointColor[] data,int stride);
    delegate int Resolve(IntPtr d,IntPtr source,IntPtr sr,IntPtr target,IntPtr dr,int filter);
    delegate int Copy(IntPtr d,IntPtr from,IntPtr to);
    delegate int GetDC(IntPtr surface,out IntPtr dc);
    delegate int ReleaseDC(IntPtr surface,IntPtr dc);
    static T Method<T>(IntPtr obj,int slot) where T:class{
        return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size),typeof(T));
    }
    static void Check(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
    static void Release(ref IntPtr obj){if(obj!=IntPtr.Zero){Marshal.Release(obj);obj=IntPtr.Zero;}}
    IntPtr api,dev,render,depth,resolved,system;
    readonly IntPtr zero=IntPtr.Zero;
    NoArgs begin,end;Clear clear;Transform transform;Primitive primitive;Resolve resolve;Copy copy;
    GetDC surfaceDC;ReleaseDC releaseDC;int width,height,requested;
    public int Samples{get;private set;}
    public HardwareScene(IntPtr hwnd){
        try{
            api=Direct3DCreate9(32);if(api==IntPtr.Zero)throw new InvalidOperationException("Direct3D unavailable");
            var p=new PresentParams{Width=1,Height=1,Count=1,Swap=1,Window=hwnd,Windowed=1,Interval=unchecked((int)0x80000000)};
            var create=Method<CreateDevice>(api,16);
            if(create(api,0,1,hwnd,0x40|2,ref p,out dev)<0)Check(create(api,0,1,hwnd,0x20|2,ref p,out dev));
            begin=Method<NoArgs>(dev,41);end=Method<NoArgs>(dev,42);clear=Method<Clear>(dev,43);
            transform=Method<Transform>(dev,44);primitive=Method<Primitive>(dev,83);resolve=Method<Resolve>(dev,34);copy=Method<Copy>(dev,32);
            var state=Method<State>(dev,57);
            Check(state(dev,137,0));Check(state(dev,22,1));Check(state(dev,7,1));Check(state(dev,161,1));
            Check(Method<One>(dev,89)(dev,0x42)); // XYZ and packed diffuse color
        }catch{Dispose();throw;}
    }
    void Resize(int w,int h,int quality){
        if(w==width&&h==height&&requested==quality)return;
        DropTargets();
        var target=Method<Target>(dev,28);var zbuffer=Method<Target>(dev,29);
        foreach(int n in quality==4?new[]{4,2,0}:new[]{0}){
            if(target(dev,w,h,22,n,0,0,out render,zero)<0)continue;
            if(zbuffer(dev,w,h,75,n,0,1,out depth,zero)>=0){Samples=n;break;}
            Release(ref render);
        }
        if(render==zero||depth==zero)throw new COMException("Unavailable display format");
        Check(Method<SetTarget>(dev,37)(dev,0,render));Check(Method<SetDepth>(dev,39)(dev,depth));
        if(Samples!=0)Check(target(dev,w,h,22,0,0,0,out resolved,zero));
        Check(Method<Plain>(dev,36)(dev,w,h,22,2,out system,zero));
        surfaceDC=Method<GetDC>(system,15);releaseDC=Method<ReleaseDC>(system,16);
        width=w;height=h;requested=quality;
    }
    readonly float[] world=new float[16],view=new float[16],projection=new float[16];
    static void Identity(float[] a){Array.Clear(a,0,a.Length);a[0]=a[5]=a[10]=a[15]=1;}
    static double Dot(V3 a,V3 b){return a.X*b.X+a.Y*b.Y+a.Z*b.Z;}
    public void Begin(int w,int h,int quality,V3 eye,V3 right,V3 up,V3 fwd,double lens,double cx,double cy){
        Resize(w,h,quality);Identity(view);Identity(world);Array.Clear(projection,0,16);
        view[0]=(float)right.X;view[4]=(float)right.Y;view[8]=(float)right.Z;view[12]=(float)-Dot(eye,right);
        view[1]=(float)up.X;view[5]=(float)up.Y;view[9]=(float)up.Z;view[13]=(float)-Dot(eye,up);
        view[2]=(float)fwd.X;view[6]=(float)fwd.Y;view[10]=(float)fwd.Z;view[14]=(float)-Dot(eye,fwd);
        projection[0]=(float)(2*lens/w);projection[5]=(float)(2*lens/h);projection[8]=(float)(2*cx/w-1);projection[9]=(float)(1-2*cy/h);
        projection[10]=650f/(650f-.22f);projection[11]=1;projection[14]=-.22f*projection[10];
        Check(transform(dev,2,view));Check(transform(dev,3,projection));Check(transform(dev,256,world));
        Check(clear(dev,0,zero,3,unchecked((int)0xffa9ad9f),1,0));Check(begin(dev));
    }
    public void Pose(Body b,double lean,double squash,double lift){
        Identity(world);
        if(b!=null){float c=(float)Math.Cos(b.Angle),s=(float)Math.Sin(b.Angle);
            world[0]=c;world[1]=s;world[4]=-s;world[5]=c;world[8]=(float)lean*c;world[9]=(float)lean*s;
            world[10]=(float)squash;world[12]=(float)b.X;world[13]=(float)b.Y;world[14]=(float)(b.Z+lift);}
        Check(transform(dev,256,world));
    }
    public void Draw(Mesh mesh){
        if(mesh.Count==0)return;
        if(mesh.Stream==null){
            var vertices=new PointColor[mesh.Count*3];int i=0;
            foreach(var f in mesh){vertices[i++]=new PointColor(f.A,f.ColorA);vertices[i++]=new PointColor(f.B,f.ColorB);vertices[i++]=new PointColor(f.C,f.ColorC);}
            mesh.Stream=vertices;
        }
        Check(primitive(dev,4,mesh.Count,mesh.Stream,16));
    }
    public void Present(Graphics g){
        Check(end(dev));if(Samples!=0)Check(resolve(dev,render,zero,resolved,zero,0));
        Check(copy(dev,Samples==0?render:resolved,system));
        IntPtr source;Check(surfaceDC(system,out source));
        try{IntPtr destination=g.GetHdc();try{if(!BitBlt(destination,0,0,width,height,source,0,0,0x00cc0020))throw new COMException("Display copy failed");}
            finally{g.ReleaseHdc(destination);}}
        finally{Check(releaseDC(system,source));}
    }
    void DropTargets(){Release(ref system);Release(ref resolved);Release(ref depth);Release(ref render);width=height=0;}
    public void Dispose(){DropImages();DropTargets();Release(ref dev);Release(ref api);}
}
}
