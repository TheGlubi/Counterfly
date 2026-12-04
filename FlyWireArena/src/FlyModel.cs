using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
namespace FlyWireArena {
internal static class FlyModel {
    static readonly Dictionary<string,Mesh> parts=Read();
    static V3 Point(BinaryReader r){return new V3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    static Dictionary<string,Mesh> Read(){return ReadParts(Files.PathOf("data/fly-model/fly.mesh"));}
    /// <summary>A CFF1 mesh file: named parts of coloured triangles (the fly model, imported weapons).</summary>
    internal static Dictionary<string,Mesh> ReadParts(string path){
        var parts=new Dictionary<string,Mesh>();
        using(var r=new BinaryReader(File.OpenRead(path))){
            if(Encoding.ASCII.GetString(r.ReadBytes(4))!="CFF1")throw new InvalidDataException("Invalid model file.");
            int count=r.ReadInt32();if(count<0||count>256)throw new InvalidDataException("Invalid model part count.");
            for(int i=0;i<count;i++){
                string name=Encoding.ASCII.GetString(r.ReadBytes(24)).TrimEnd('\0');
                int faces=r.ReadInt32();if(faces<0||faces>200000)throw new InvalidDataException("Invalid model face count.");var mesh=new Mesh();
                for(int j=0;j<faces;j++)mesh.Tri(Point(r),Point(r),Point(r),r.ReadInt32());
                parts.Add(name,mesh);
            }
        }return parts;
    }
    public static Mesh Body {get{return parts["body"];}}
    public static void Segment(Mesh target,string part,V3 from,V3 to,int side,double width){
        double x=to.X-from.X,y=to.Y-from.Y,z=to.Z-from.Z;
        double length=Math.Sqrt(x*x+y*y+z*z),xz=Math.Max(.0001,Math.Sqrt(x*x+z*z));
        double ax=-z/xz,az=x/xz;
        double bx=y*az/length,by=(z*ax-x*az)/length,bz=-y*ax/length;
        Func<V3,V3> move=p=>new V3(from.X+p.X*x+width*length*(p.Y*ax+p.Z*side*bx),
            from.Y+p.X*y+width*length*p.Z*side*by,from.Z+p.X*z+width*length*(p.Y*az+p.Z*side*bz));
        foreach(var f in parts[part])target.Tri(move(f.A),move(f.B),move(f.C),f.Color);
    }
    public static Mesh Wings(int phase){
        var mesh=new Mesh();
        double flap=phase==0?-.25:.25+.52*Math.Sin((phase-1)*Math.PI/8);
        for(int side=-1;side<=1;side+=2){
            Func<V3,V3> wing=p=>new V3(-.28-(phase==0?1.14:.75)*p.X+p.Y*1.7,
                side*(.29+(phase==0?.53:1.45)*p.X*Math.Cos(flap)),1.74+p.X*Math.Sin(flap)+p.Z*.9);
            foreach(var f in parts["l_wing"])mesh.Tri(wing(f.A),wing(f.B),wing(f.C),f.Color);
        }return mesh;
    }
}
}
