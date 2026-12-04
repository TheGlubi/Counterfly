using System;
namespace FlyWireArena {
internal static class KitArt {
    static readonly Mesh[,] held=new Mesh[3,13];
    static readonly Mesh[] stowed={Mount(true,true),Mount(false,true)};
    static readonly Mesh[] pickups={GroundTool(false),GroundTool(true)};
    static Mesh GroundTool(bool heavy){
        var m=new Mesh();int tint=heavy?0xffc15e:0x83dac9;
        m.Ring(0,0,1.5,.14,.09,tint,true);Add(m,heavy,0,.05,1,false);return m;
    }
    static readonly Body itemPose=new Body();
    public static void DrawPickups(StreetView street,Sample s){
        foreach(var p in s.Sites)if(p.State==PickupState.Available){
            itemPose.X=p.X;itemPose.Y=p.Y;itemPose.Z=p.Z+.035;itemPose.Angle=.25;
            street.Fly(pickups[(int)p.Kind],itemPose,0,0,1,0);
        }
    }
    static Mesh Mount(bool heavy,bool packed){var m=new Mesh();if(packed)Add(m,heavy,-.54,.59,.68,true);else Add(m,heavy,.73,.40,1,false);return m;}
    public static void Equipment(StreetView street,Body toolPose,Body[] positions,Sample sample,int i,double lean,double squash,double lift,double handle){
        var b=sample.Bodies[i];if(b.Out||b.Spent||(sample.Round!=null&&sample.Round.Flies[i].Working))return;
        var p=positions[i];var origin=World.MountPoint(p);
        if(!b.Has(b.Weapon)){street.Fly(stowed[(int)b.Weapon],p,i,lean,squash,lift+.74);return;}
        double yaw=p.Angle,pitch=0;
        if(!b.Out&&b.Target>=0&&!sample.Bodies[b.Target].Out){
            var t=positions[b.Target];double x=t.X-origin.X,y=t.Y-origin.Y;
            yaw=Math.Atan2(y,x);pitch=Math.Atan2(t.Z+.72-origin.Z,Math.Sqrt(x*x+y*y));
        }
        int k=Math.Max(0,Math.Min(12,6+(int)Math.Round(pitch*12/Math.PI)));
        int model=sample.Round!=null&&sample.Round.Flies[i].Gear!=2?2:(int)b.Weapon;
        // Bomb Defusal with imported models: attackers carry the AKM, defenders the M4A1; the starter pistol
        // is the Glock-17 and the upgraded one the USP. Without data/weapons/weapons.mesh the built-in shapes stay.
        int kind=-1;
        if(sample.Round!=null){var gear=sample.Round.Flies[i].Gear;kind=gear==2?(b.Team==sample.Round.Attack?1:0):gear==1?3:gear==0?2:-1;}
        Mesh shape=null;
        if(kind>=0&&Part(Imported[kind])!=null){
            if(imported[kind,k]==null){var m=new Mesh();foreach(var tri in Part(Imported[kind]))
                m.Add(new Triangle(new V3(.27+tri.A.X,.73+tri.A.Y,.40+tri.A.Z),new V3(.27+tri.B.X,.73+tri.B.Y,.40+tri.B.Z),new V3(.27+tri.C.X,.73+tri.C.Y,.40+tri.C.Z),tri.Color));
                imported[kind,k]=Turn(m,k,kind>=2?.59:1);}
            shape=imported[kind,k];
        }else{
            if(held[model,k]==null)held[model,k]=Turn(Mount(b.Weapon==ToolKind.RPG,false),k,model==2?.59:1);
            shape=held[model,k];
        }
        if(b.Has(b.Weapon==ToolKind.RPG?ToolKind.Rifle:ToolKind.RPG))street.Fly(stowed[(int)b.Weapon],p,i,lean,squash,lift+.74);
        toolPose.X=origin.X;toolPose.Y=origin.Y;toolPose.Z=origin.Z*squash+p.Z*(1-squash)+lift;toolPose.Angle=yaw;
        street.Fly(shape,toolPose,i,handle,1,0);
    }
    // A weapon in mount coordinates, pitched to aim step k (6 = level) about its bore and scaled.
    static Mesh Turn(Mesh m,int k,double size){
        double angle=(k-6)*Math.PI/12;
        Func<V3,V3> rotate=v=>{double x=v.X-.27,z=v.Z-.75;return new V3(size*(x*Math.Cos(angle)-z*Math.Sin(angle)),size*(v.Y-.73),size*(x*Math.Sin(angle)+z*Math.Cos(angle)));};
        for(int j=0;j<m.Count;j++){var tri=m[j];tri.A=rotate(tri.A);tri.B=rotate(tri.B);tri.C=rotate(tri.C);m[j]=tri;}
        return m;
    }
    // First-person view model, as in a tactical shooter: the watched fly's own weapon at the lower right of
    // the view, pitched with the camera, swaying while the fly walks and kicking back while it fires.
    static readonly Mesh[,] viewModels=new Mesh[4,25];
    static readonly Body viewPose=new Body();
    internal static void ViewModel(StreetView street,Sample s,int i,V3 eye,V3 look,double time){
        if(s.Round==null||i<0||i>=s.Bodies.Length)return;
        var b=s.Bodies[i];var fly=s.Round.Flies[i];if(b.Out||b.Spent||fly.Working)return;
        int kind=fly.Gear==2?(b.Team==s.Round.Attack?1:0):fly.Gear==1?3:fly.Gear==0?2:-1;
        var part=kind>=0?Part(Imported[kind]):null;if(part==null)return;
        double dx=look.X-eye.X,dy=look.Y-eye.Y,dz=look.Z-eye.Z,yaw=Math.Atan2(dy,dx),pitch=Math.Atan2(dz,Math.Sqrt(dx*dx+dy*dy));
        int k=Math.Max(0,Math.Min(24,(int)Math.Round((pitch+1.3)/2.6*24)));
        if(viewModels[kind,k]==null){
            double e=k*2.6/24-1.3,size=kind>=2?.11:.14,ce=Math.Cos(e),se=Math.Sin(e);
            Func<V3,V3> place=v=>{double f=.40+size*v.X,l=-.15+size*v.Y,u=-.15+size*(v.Z-.35);return new V3(f*ce-u*se,l,f*se+u*ce);};
            var m=new Mesh();foreach(var tri in part)m.Add(new Triangle(place(tri.A),place(tri.B),place(tri.C),tri.Color));
            viewModels[kind,k]=m;
        }
        bool walking=fly.Moving&&b.Flight==FlightState.Grounded;
        double kick=b.Handling==ToolState.Firing?.035:0,bob=walking?.012*Math.Sin(time*9):0,sway=walking?.008*Math.Sin(time*4.5):0;
        viewPose.X=eye.X-kick*Math.Cos(yaw)-sway*Math.Sin(yaw);viewPose.Y=eye.Y-kick*Math.Sin(yaw)+sway*Math.Cos(yaw);
        viewPose.Z=eye.Z+bob-.75;viewPose.Angle=yaw;
        street.Fly(viewModels[kind,k],viewPose,i,0,1,.75);
    }
    static readonly string[] Imported={"m4a1","akm","glock17","usp"};
    static readonly Mesh[,] imported=new Mesh[4,13];
    static System.Collections.Generic.Dictionary<string,Mesh> weaponParts;static bool weaponsRead;
    // Imported weapon models (src/import_weapons.py), or null when they are missing or unreadable.
    internal static Mesh Part(string name){
        if(!weaponsRead){
            weaponsRead=true;
            try{string path=Files.PathOf("data/weapons/weapons.mesh");if(System.IO.File.Exists(path))weaponParts=FlyModel.ReadParts(path);}
            catch(Exception){weaponParts=null;}
        }
        Mesh mesh;return weaponParts!=null&&weaponParts.TryGetValue(name,out mesh)?mesh:null;
    }
    static void Add(Mesh mesh,bool heavy,double y,double z,double scale,bool stowed){
        Func<double,double,double,V3> p=(x,dy,dz)=>new V3((stowed?-.47:.27)+x*scale,y+dy*scale,z+(dz+(stowed?-.19*x:0))*scale);
        Action<double,double,double,double,double,int> barrel=(a,b,h,ra,rb,color)=>{
            for(int k=0;k<8;k++){
                double u=k*Math.PI/4,v=(k+1)*Math.PI/4;
                var fa=p(a,ra*Math.Cos(u),h+ra*Math.Sin(u));var fb=p(a,ra*Math.Cos(v),h+ra*Math.Sin(v));
                var ea=p(b,rb*Math.Cos(u),h+rb*Math.Sin(u));var eb=p(b,rb*Math.Cos(v),h+rb*Math.Sin(v));
                mesh.Quad(fa,fb,eb,ea,Mesh.Shade(color,.82+.16*Math.Sin(u)));
                mesh.Tri(ea,eb,p(b,0,h),0x4b514c);mesh.Tri(fa,fb,p(a,0,h),color);
            }
        };
        Action<double,double,double,double,double,int> block=(x1,x2,h1,h2,depth,color)=>{
            var a=p(x1,-depth,h1);var b=p(x2,-depth,h1);var c=p(x2,depth,h1);var d=p(x1,depth,h1);
            var e=p(x1,-depth,h2);var f=p(x2,-depth,h2);var g=p(x2,depth,h2);var h=p(x1,depth,h2);
            mesh.Quad(a,b,f,e,color);mesh.Quad(c,d,h,g,color);mesh.Quad(b,c,g,f,Mesh.Shade(color,.8));mesh.Quad(d,a,e,h,color);
            mesh.Quad(e,f,g,h,Mesh.Shade(color,1.08));mesh.Quad(a,b,c,d,color);
        };
        if(heavy){
            barrel(-.89,1.13,.35,.22,.22,0x4f7868);barrel(-1.02,-.81,.35,.30,.22,0xc8ae75);
            barrel(.67,.76,.35,.24,.24,0xdec391);barrel(1.02,1.27,.35,.21,.31,0x839477);
            block(-.11,.09,-.04,.24,.085,0x8e6846);
        }else{
            block(-.96,-.39,.10,.36,.095,0xad7754);block(-.47,.45,.18,.40,.11,0x4d5757);
            barrel(.36,1.29,.34,.081,.078,0x66747a);barrel(1.16,1.32,.34,.10,.10,0xe1ba75);
            block(-.01,.15,-.06,.25,.075,0x89674a);block(.24,.44,.09,.20,.09,0xb3966e);
        }
        if(stowed)mesh.Strut(new V3(.32,.32,.42),new V3(.27,.73,.61),.05,0x4c4036);
    }
    public static void Effects(StreetView street,Sample s,double lag){
        Mesh mesh=null;
        foreach(var b in s.Bodies){
            int age=s.Frame-b.BurstAt;if(age<0||age>=30)continue;
            if(mesh==null)mesh=new Mesh();
            double t=age/30.0,r=.35+2.4*t;
            mesh.Ring(b.BurstX,b.BurstY,r,.12*(1-t),b.BurstZ,0xffca70,true);
            for(int k=0;k<8;k++){
                double a=Math.PI*k/4,dx=Math.Cos(a),dy=Math.Sin(a),z=b.BurstZ+t*(k%2==0?1.4:.6);
                mesh.Strut(new V3(b.BurstX+r*dx,b.BurstY+r*dy,z),
                    new V3(b.BurstX+(r+.4)*dx,b.BurstY+(r+.4)*dy,z+.17),.09*(1-t),0xffe8af);
            }
        }
        if(mesh==null){if(s.Shots.Length==0)return;mesh=new Mesh();}
        foreach(var shot in s.Shots){
            var p=new V3(shot.X,shot.Y,shot.Z);
            if(shot.Kind==ToolKind.Rifle){mesh.Strut(new V3(shot.FromX,shot.FromY,shot.FromZ),p,.032,0xf1c77d);continue;}
            if(shot.Impact){
                double progress=World.Clamp(1-(shot.Expires-s.Frame)/(double)World.BubbleRingTicks);
                double radius=.22+(s.Config.SplashRadius-.22)*Math.Sqrt(progress);
                mesh.Ring(p.X,p.Y,radius,.12-.07*progress,p.Z+.04,0xffcb7d,true);continue;
            }
            double age=s.Frame>shot.Born?lag:0;p.X-=age*shot.DX;p.Y-=age*shot.DY;p.Z-=age*shot.DZ;
            mesh.Strut(new V3(p.X-shot.DX*.085,p.Y-shot.DY*.085,p.Z-shot.DZ*.085),p,.09,0xe8af68);
            mesh.Strut(p,new V3(p.X+shot.DX*.030,p.Y+shot.DY*.030,p.Z+shot.DZ*.030),.13,0x625e50);
        }
        street.Draw(mesh);
    }
}
}
