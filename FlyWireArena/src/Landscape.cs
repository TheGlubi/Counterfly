using System;
namespace FlyWireArena {
internal static class Landscape {
    const int Radius=38;
    const double Step=2;
    static readonly double[,] elevations=Build();
    static double[,] Build(){
        var grid=new double[2*Radius+1,2*Radius+1];
        for(int i=-Radius;i<=Radius;i++)for(int j=-Radius;j<=Radius;j++){
            double x=i*Step,y=j*Step,ax=Math.Abs(x),ay=Math.Abs(y);
            double floor=-.55-2.65*World.Clamp((ax-7)/11);
            // Three excavated lanes, side depots and connecting cuts in the earth.
            double distance=Math.Min(ay,Math.Abs(ay-12.5));
            distance=Math.Min(distance,Math.Abs(ax-7.5)+1.8);
            distance=Math.Min(distance,Math.Abs(ax-25)+1.6);
            if(ax>23&&ax<30&&ay<7)distance=0;
            double rim=World.Clamp((distance-2)/3.8);
            if(ay>16)rim=Math.Max(rim,World.Clamp((ay-16)/4));
            rim*=World.Clamp((Math.Sqrt(x*x+y*y)-5.5)/3);
            if(ax>34||ay>23)rim=Math.Max(rim,World.Clamp(Math.Max(ax-34,ay-23)/4));
            double upland=1.85+.78*Math.Sin(.27*x+.13*y)+.65*Math.Cos(.51*y-.11*x);
            foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1}){
                double dx=(x-sx*20)/3.5,dy=(y-sy*19)/2.8;
                upland-=2.1*Math.Exp(-dx*dx-dy*dy);
            }
            grid[i+Radius,j+Radius]=ax<=6&&ay<=6?-.55:floor+(upland-floor)*rim;
        }
        return grid;
    }
    internal static double Height(double x,double y){
        double gx=World.Clamp(x/Step+Radius,0,Radius*2-.000001),gy=World.Clamp(y/Step+Radius,0,Radius*2-.000001);
        int i=(int)gx,j=(int)gy;double u=gx-i,v=gy-j;
        double a=elevations[i,j],c=elevations[i+1,j+1];
        return u>=v?a+(elevations[i+1,j]-a)*(u-v)+(c-a)*v:a+(elevations[i,j+1]-a)*(v-u)+(c-a)*u;
    }
    internal static void MeshInto(Mesh mesh){
        for(int i=-32;i<32;i++)for(int j=-26;j<26;j++){
            double x=Step*i,y=Step*j;
            var a=new V3(x,y,Height(x,y));var b=new V3(x+Step,y,Height(x+Step,y));
            var c=new V3(x+Step,y+Step,Height(x+Step,y+Step));var d=new V3(x,y+Step,Height(x,y+Step));
            int baseColor=a.Z<-.45?0x806b58:0x90876c;
            mesh.Tri(a,b,c,Mesh.Shade(baseColor,.96+.09*World.Clamp((a.Z-b.Z)*.5,-1,1)));
            mesh.Tri(a,c,d,Mesh.Shade(baseColor,.96+.09*World.Clamp((d.Z-c.Z)*.5,-1,1)));
        }
    }
    // Every face boundary is on an x, y or x-y grid line. Clearance is linear between crossings.
    static double Crossing(double start,double delta){
        if(Math.Abs(delta)<1e-12)return double.PositiveInfinity;
        double edge=delta>0?Math.Floor(start/Step)+1:Math.Ceiling(start/Step)-1;
        return (edge*Step-start)/delta;
    }
    internal static double Ray(V3 a,V3 b,double pad){
        if(Math.Min(a.Z,b.Z)>3.5+pad)return 1;
        double dx=b.X-a.X,dy=b.Y-a.Y,dz=b.Z-a.Z;
        double tx=Crossing(a.X,dx),ty=Crossing(a.Y,dy),td=Crossing(a.X-a.Y,dx-dy);
        double ix=Step/Math.Abs(dx),iy=Step/Math.Abs(dy),id=Step/Math.Abs(dx-dy);
        double t=0,gap=a.Z-pad-Height(a.X,a.Y);
        if(gap<-.000001)return 0;
        while(t<1){
            double next=Math.Min(1,Math.Min(tx,Math.Min(ty,td)));
            double g=a.Z+dz*next-pad-Height(a.X+dx*next,a.Y+dy*next);
            if(g<-.000001)return t+(next-t)*World.Clamp(gap/(gap-g));
            if(next==tx)tx+=ix;if(next==ty)ty+=iy;if(next==td)td+=id;
            t=next;gap=g;
        }
        return 1;
    }
}
}
