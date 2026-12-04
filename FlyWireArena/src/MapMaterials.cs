using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace FlyWireArena {
internal sealed class MapMaterials : IDisposable {
    internal sealed class Material {
        public int Width,Height;public int[] Pixels;
        /// <summary>Flag 2 in the file: faces of entities the original game renders fully transparent, such as invisible walls.</summary>
        public bool Hidden;
        public List<Vertex> Pending=new List<Vertex>();
        public Vertex[] Batch;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct Vertex {
        public float X,Y,Z;public int Color;public float U,V;
        public Vertex(BinaryReader r,V3 position){X=(float)position.X;Y=(float)position.Y;Z=(float)position.Z;U=r.ReadSingle();V=r.ReadSingle();Color=r.ReadInt32();}
    }
    internal Material[] Items;
    readonly BinaryReader reader;
    public MapMaterials(string path,int faces){
        reader=new BinaryReader(File.OpenRead(path));
        try{
            if(new string(reader.ReadChars(4))!="CFM1")throw new InvalidDataException("Invalid map materials.");
            int total=reader.ReadInt32();if(total<1||total>4096)throw new InvalidDataException("Invalid material count.");
            Items=new Material[total];
            for(int i=0;i<total;i++){
                var m=Items[i]=new Material{Width=reader.ReadInt32(),Height=reader.ReadInt32()};
                int flag=reader.ReadInt32();bool masked=flag==1;m.Hidden=flag==2;
                if(m.Width<1||m.Height<1||m.Width>4096||m.Height>4096)throw new InvalidDataException("Invalid texture size.");
                var indices=reader.ReadBytes(m.Width*m.Height);var palette=reader.ReadBytes(768);
                m.Pixels=new int[indices.Length];
                for(int j=0;j<indices.Length;j++){int k=indices[j]*3;m.Pixels[j]=(masked&&indices[j]==255?0:unchecked((int)0xff000000))|(palette[k]<<16)|(palette[k+1]<<8)|palette[k+2];}
            }if(reader.ReadInt32()!=faces)throw new InvalidDataException("Mismatched map materials.");
        }catch{Dispose();throw;}
    }
    /// <summary>Reads the next face's material. False when the face is hidden and must not be drawn.</summary>
    public bool Add(V3 a,V3 b,V3 c){
        int index=reader.ReadInt32();if(index<0||index>=Items.Length)throw new InvalidDataException("Invalid material index.");
        var m=Items[index];var va=new Vertex(reader,a);var vb=new Vertex(reader,b);var vc=new Vertex(reader,c);
        if(m.Hidden)return false;
        m.Pending.Add(va);m.Pending.Add(vb);m.Pending.Add(vc);return true;
    }
    public void Finish(){foreach(var m in Items){m.Batch=m.Pending.ToArray();m.Pending=null;}Dispose();}
    public void Dispose(){reader.Dispose();}
}
internal sealed partial class HardwareScene {
    [StructLayout(LayoutKind.Sequential)] struct LockedRect{public int Pitch;public IntPtr Bits;}
    delegate int CreateImage(IntPtr device,int w,int h,int levels,int usage,int format,int pool,out IntPtr tex,IntPtr shared);
    delegate int LockImage(IntPtr tex,int level,out LockedRect data,IntPtr area,int flags);
    delegate int UnlockImage(IntPtr tex,int level);
    delegate int BindImage(IntPtr device,int stage,IntPtr tex);
    delegate int StageState(IntPtr device,int stage,int type,int value);
    delegate int TexturedPrimitive(IntPtr device,int type,int count,IntPtr data,int stride);
    IntPtr[] mapImages;
    void DropImages(){if(mapImages!=null)for(int i=0;i<mapImages.Length;i++)Release(ref mapImages[i]);mapImages=null;}
    void LoadImages(MapMaterials.Material[] items){
        mapImages=new IntPtr[items.Length];var create=Method<CreateImage>(dev,23);
        for(int i=0;i<items.Length;i++){
            var m=items[i];if(m.Batch.Length==0)continue;
            Check(create(dev,m.Width,m.Height,1,0,21,1,out mapImages[i],zero));
            var img=mapImages[i];LockedRect area;Check(Method<LockImage>(img,19)(img,0,out area,zero,0));
            try{for(int y=0;y<m.Height;y++)Marshal.Copy(m.Pixels,y*m.Width,IntPtr.Add(area.Bits,y*area.Pitch),m.Width);}
            finally{Check(Method<UnlockImage>(img,20)(img,0));}
        }
    }
    internal void DrawMap(MapMaterials.Material[] items){
        if(mapImages==null)LoadImages(items);
        var bind=Method<BindImage>(dev,65);var format=Method<One>(dev,89);var state=Method<State>(dev,57);
        var sampler=Method<StageState>(dev,69);var draw=Method<TexturedPrimitive>(dev,83);
        Check(format(dev,0x142));Check(state(dev,15,1));Check(state(dev,24,127));Check(state(dev,25,5));
        Check(sampler(dev,0,5,2));Check(sampler(dev,0,6,2));
        try{
            for(int i=0;i<items.Length;i++){var verts=items[i].Batch;if(verts.Length==0)continue;
                Check(bind(dev,0,mapImages[i]));var pin=GCHandle.Alloc(verts,GCHandleType.Pinned);
                try{Check(draw(dev,4,verts.Length/3,pin.AddrOfPinnedObject(),24));}finally{pin.Free();}
            }
        }finally{Check(bind(dev,0,zero));Check(state(dev,15,0));Check(format(dev,0x42));}
    }
}
}
