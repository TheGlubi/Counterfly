using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace FlyWireArena {
// Data-only brush-world adapter. Positions are expressed in arena units throughout.
internal sealed partial class DustMap {
    struct Plane{public float X,Y,Z,D;public double Side(V3 p){return X*p.X+Y*p.Y+Z*p.Z-D;}}
    struct Node{public int Plane,Front,Back;}
    internal sealed class Tile{public Mesh Art=new Mesh();public Lot Bounds;}
    readonly Plane[] planes;readonly Node[] nodes;readonly int[] leaves,roots;
    readonly V3[] points;readonly int[][] next;
    readonly Dictionary<long,List<int>> bins=new Dictionary<long,List<int>>();
    readonly List<Tile> tiles;readonly MapMaterials materials;
    static readonly Lazy<DustMap> shared=new Lazy<DustMap>(()=>new DustMap(Files.PathOf("maps/de_dust2_cs2.arena")));
    public static DustMap Data{get{return shared.Value;}}
    /// <summary>Walkable surface samples on a 1.385-unit grid; the HUD radar draws the map from them.</summary>
    internal V3[] Walkable{get{return points;}}
    internal static string Digest {get{return Data.hash;}}
    readonly string hash;
    static long Key(int x,int y){return ((long)x<<32)|(uint)y;}
    static int Count(BinaryReader r,int max){int n=r.ReadInt32();if(n<1||n>max)throw new InvalidDataException("Invalid map record count.");return n;}
    static V3 Vector(BinaryReader r){return new V3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    DustMap(string path){
        hash=Files.Hash(path);
        using(var r=new BinaryReader(File.OpenRead(path))){
            if(new string(r.ReadChars(4))!="CFA1")throw new InvalidDataException("Invalid map asset.");
            planes=new Plane[Count(r,100000)];for(int i=0;i<planes.Length;i++)planes[i]=new Plane{X=r.ReadSingle(),Y=r.ReadSingle(),Z=r.ReadSingle(),D=r.ReadSingle()};
            nodes=new Node[Count(r,100000)];for(int i=0;i<nodes.Length;i++)nodes[i]=new Node{Plane=r.ReadInt32(),Front=r.ReadInt32(),Back=r.ReadInt32()};
            leaves=new int[Count(r,100000)];for(int i=0;i<leaves.Length;i++)leaves[i]=r.ReadInt32();
            roots=new int[Count(r,500)];for(int i=0;i<roots.Length;i++)roots[i]=r.ReadInt32();
            var buckets=new Dictionary<long,Tile>();int faces=Count(r,1000000);
            string materialPath=Path.ChangeExtension(path,".materials");if(File.Exists(materialPath))materials=new MapMaterials(materialPath,faces);
            for(int i=0;i<faces;i++){
                var a=Vector(r);var b=Vector(r);var c=Vector(r);int color=r.ReadInt32();
                // Faces the original game never draws (invisible walls) keep their collision but get no art.
                if(materials!=null&&!materials.Add(a,b,c))continue;
                int x=(int)Math.Floor((a.X+b.X+c.X)/48),y=(int)Math.Floor((a.Y+b.Y+c.Y)/48);long key=Key(x,y);Tile tile;
                if(!buckets.TryGetValue(key,out tile)){tile=new Tile{Bounds=new Lot(a.X,a.Y,0,0,a.Z,0){Base=a.Z}};buckets.Add(key,tile);}
                var bounds=tile.Bounds;
                foreach(var v in new[]{a,b,c}){bounds.Left=Math.Min(bounds.Left,v.X);bounds.Right=Math.Max(bounds.Right,v.X);bounds.Top=Math.Max(bounds.Top,v.Y);bounds.Bottom=Math.Min(bounds.Bottom,v.Y);bounds.Height=Math.Max(bounds.Height,v.Z);bounds.Base=Math.Min(bounds.Base,v.Z);}
                tile.Bounds=bounds;tile.Art.Tri(a,b,c,color);
            }
            if(materials!=null)materials.Finish();
            tiles=buckets.Values.ToList();int count=Count(r,200000);points=new V3[count];next=new[]{new int[count],new int[count]};
            for(int i=0;i<count;i++){points[i]=Vector(r);next[0][i]=r.ReadInt32();next[1][i]=r.ReadInt32();
                long key=Key((int)Math.Floor(points[i].X/4),(int)Math.Floor(points[i].Y/4));List<int> set;
                if(!bins.TryGetValue(key,out set))bins[key]=set=new List<int>();set.Add(i);}
        }
        routes=new Lazy<GroundRoutes>(LoadGroundRoutes);
    }
    double Trace(int index,V3 start,V3 end,double lo,double hi,int depth){
        if(index<0){int material=leaves[-index-1];return material==-2||material==-6?lo:1;}
        if(depth>128)throw new InvalidDataException("Invalid map partition.");
        var n=nodes[index];var p=planes[n.Plane];double a=p.Side(start),b=p.Side(end);
        if(a>=0&&b>=0)return Trace(n.Front,start,end,lo,hi,depth+1);
        if(a<0&&b<0)return Trace(n.Back,start,end,lo,hi,depth+1);
        double t=World.Clamp(a/(a-b)),mid=lo+(hi-lo)*t;
        var v=new V3(start.X+(end.X-start.X)*t,start.Y+(end.Y-start.Y)*t,start.Z+(end.Z-start.Z)*t);
        int first=a>=0?n.Front:n.Back,second=a>=0?n.Back:n.Front;
        double h=Trace(first,start,v,lo,mid,depth+1);return h<1?h:Trace(second,v,end,mid,hi,depth+1);
    }
    public double Ray(V3 a,V3 b){double hit=1;foreach(int root in roots)hit=Math.Min(hit,Trace(root,a,b,0,1,0));return hit;}
    public double Floor(double x,double y,double reference){
        var a=new V3(x,y,reference+.20);var b=new V3(x,y,-10);double t=Ray(a,b);return a.Z+(b.Z-a.Z)*t;
    }
    public bool Fits(double x,double y,double z){
        foreach(var offset in Offsets){
            var a=new V3(x+offset.X,y+offset.Y,z+.21);var b=new V3(a.X,a.Y,z+1.68);
            if(Ray(a,b)<1)return false;
        }return true;
    }
    static readonly V3[] Offsets={new V3(),new V3(.55,0,0),new V3(-.55,0,0),new V3(0,.55,0),new V3(0,-.55,0)};
    public void Move(Body b,double dx,double dy){
        bool grounded=b.Flight==FlightState.Grounded;
        for(int axis=0;axis<2;axis++){
            double x=b.X+(axis==0?dx:0),y=b.Y+(axis==1?dy:0);
            double baseZ=b.Z;double floor=Floor(x,y,baseZ+(grounded?.48:0));
            if(floor>baseZ+(grounded?.62:.03))continue;
            // Body clearance is measured from the destination surface on upward steps.
            double z=grounded?Math.Max(floor,baseZ-.28):baseZ;if(!Fits(x,y,z))continue;
            b.X=x;b.Y=y;if(grounded){if(baseZ-floor>.28){b.Flight=FlightState.Landing;b.AltitudeGoal=floor;}else b.Z=floor;}
        }
    }
    public V3 Waypoint(Body b,int site,RoundRegion goal){
        var target=new V3(goal.X,goal.Y,goal.Z);var eye=new V3(b.X,b.Y,b.Z+.8);
        if(City.Distance(eye,target)<5&&Ray(eye,new V3(target.X,target.Y,target.Z+.6))>=1)return target;
        int bx=(int)Math.Floor(b.X/4),by=(int)Math.Floor(b.Y/4),best=-1;double distance=double.MaxValue;
        for(int x=bx-1;x<=bx+1;x++)for(int y=by-1;y<=by+1;y++){List<int> set;if(!bins.TryGetValue(Key(x,y),out set))continue;
            foreach(int i in set){if(next[site][i]<0)continue;var p=points[i];double dx=p.X-b.X,dy=p.Y-b.Y,dz=p.Z-b.Z,d=dx*dx+dy*dy+.7*dz*dz;
                if(d<distance&&Ray(eye,new V3(p.X,p.Y,p.Z+.8))>=1){distance=d;best=i;}}
        }
        if(best<0)return target;
        int n=next[site][best];for(int j=0;j<3;j++){int m=next[site][n];if(m==n)break;var p=points[m];
            if(Ray(eye,new V3(p.X,p.Y,p.Z+.9))<1)break;n=m;}
        return points[n];
    }
    internal V3 Recover(V3 drop){
        int nearest=-1;double best=double.MaxValue;
        for(int i=0;i<points.Length;i++){if(next[0][i]<0&&next[1][i]<0)continue;var p=points[i];
            double dx=p.X-drop.X,dy=p.Y-drop.Y,dz=p.Z-drop.Z,d=dx*dx+dy*dy+dz*dz;
            if(d<best){best=d;nearest=i;}
        }
        if(nearest<0)throw new InvalidDataException("No reachable objective recovery surface.");
        return best<2.25&&Fits(drop.X,drop.Y,drop.Z)?drop:points[nearest];
    }
    public void Draw(StreetView street){if(materials!=null&&street.DrawMap(materials))return;foreach(var tile in tiles)if(street.BlockVisible(tile.Bounds))street.Draw(tile.Art);}
}
}
