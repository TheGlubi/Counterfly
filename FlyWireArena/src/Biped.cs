using System;
using System.Collections.Generic;
namespace FlyWireArena {
internal static class Biped {
    internal static Mesh BodyMesh(){return FlyModel.Body;}
    static readonly Dictionary<int,Mesh> legs=new Dictionary<int,Mesh>(),arms=new Dictionary<int,Mesh>();
    static Mesh Leg(int side,int frame,int floorStep,int air){
        int key=(((side+1)*24+frame)*31+floorStep+15)*4+air;Mesh m;if(legs.TryGetValue(key,out m))return m;
        m=new Mesh();double wave=frame==0?0:Math.Sin((frame-1)*Math.PI/10+(side>0?0:Math.PI));
        double rise=frame==0?0:Math.Max(0,Math.Cos((frame-1)*Math.PI/10+(side>0?0:Math.PI)))*.18;
        double z=.035+floorStep*.04+rise+air*.09,x=.02+wave*.36-air*.09;
        var hip=new V3(-.12,side*.23,1.06);var knee=new V3(.09+.12*wave+air*.05,side*.31,.57+air*.07);
        var heel=new V3(x-.10,side*.34,z+.075);FlyModel.Segment(m,"lh_trochanterfemur",hip,knee,side,2.05);
        FlyModel.Segment(m,"lh_tibia",knee,heel,side,1.8);
        var toe=new V3(x+.11,side*.34,z);
        FlyModel.Segment(m,"lh_tarsus1",heel,toe,side,1.5);
        FlyModel.Segment(m,"lh_tarsus5",toe,new V3(x+.21,side*.35,z-.022),side,1.4);
        legs.Add(key,m);return m;
    }
    static Mesh Arms(int mode,int phase){
        int key=mode*20+phase;Mesh m;if(arms.TryGetValue(key,out m))return m;
        m=new Mesh();double t=Math.Sin(phase*Math.PI/10);
        for(int side=-1;side<=1;side+=2){
            double swing=t*side;var shoulder=new V3(.05,side*.34,1.75);
            var elbow=new V3(.03+(.12*swing),side*.55,1.37);
            var hand=new V3(.19+.30*swing,side*.51,1.12);
            if(mode==1){elbow=new V3(.03,side*.55,1.44);hand=new V3(side>0?.42:.67,.51,1.52);}
            if(mode==2||mode==3){elbow=new V3(.08,side*.54,1.41);hand=new V3(.49+.08*swing,side*.21,1.51+(mode==2?.14:.07)*swing);}
            if(mode==3){elbow=new V3(.21,side*.39,1.29);hand=new V3(.59+.065*swing,side*.22,1.07+.075*swing);}
            if(mode==5){elbow=new V3(.02,side*.45,1.46);hand=new V3(.32+.12*swing,.35+side*.10,1.51+.14*swing);}
            if(mode==4){elbow=new V3(-.18,side*.59,1.50);hand=new V3(-.32,side*.69,1.33);}
            if(mode==6){elbow=new V3(.32,side*.5,1.4);hand=new V3(.7,side*.38,1.76+(side>0?.03*t:0));} // both hands on the phone, one thumb scrolling
            FlyModel.Segment(m,"lf_trochanterfemur",shoulder,elbow,side,1.8);
            FlyModel.Segment(m,"lf_tibia",elbow,hand,side,1.6);
            FlyModel.Segment(m,"lf_tarsus5",hand,new V3(hand.X+.12,hand.Y,hand.Z-.025),side,1.5);
            var middle=new V3(-.17,side*.37,1.45);var bend=new V3(-.29,side*.47,1.23);
            FlyModel.Segment(m,"lm_trochanterfemur",middle,bend,side,1.5);
            FlyModel.Segment(m,"lm_tibia",bend,new V3(-.13,side*.52,1.16),side,1.3);
        }
        arms.Add(key,m);return m;
    }
    static double Floor(ArenaMap map,double x,double y,double z){
        if(map==ArenaMap.Dust2)return DustMap.Data.Floor(x,y,z+.4);
        double floor=map==ArenaMap.Trenches?Landscape.Height(x,y):0;
        if(map==ArenaMap.Chamber||map==ArenaMap.ScrollRoom)return floor;
        foreach(var l in map==ArenaMap.Trenches?Trench.Solids:City.Lots)if(l.Contains(x,y,0))floor=Math.Max(floor,l.Height);
        if(map==ArenaMap.Trenches)foreach(var l in Trench.Details)if(l.Contains(x,y,0))floor=Math.Max(floor,l.Height);
        return floor;
    }
    internal static void Draw(StreetView street,Body pose,Sample s,int i,double lean,double squash,double lift,double lag){
        var b=s.Bodies[i];Body prev=s.Previous==null?null:s.Previous[i];
        double speed=prev==null?Math.Abs(b.Speed):Math.Abs(b.Distance-prev.Distance)/World.Dt;
        bool turning=prev!=null&&Math.Abs(City.Wrap(b.Angle-prev.Angle))>.014;
        bool air=b.Flight!=FlightState.Grounded&&!b.Out;
        int airPose=air?(b.Flight==FlightState.Airborne?2:1):0;
        double time=s.Time-lag;int gait=speed>.08?1+(int)(Math.Max(0,b.Distance-lag*speed)*14.0)%20:turning?1+(int)(time*12)%20:0;
        int phase=(int)(Math.Max(0,time)*(air?13:5)+i)%20;
        double bob=(b.Out?0:.022*Math.Sin(time*3+i))+(gait!=0?.035*Math.Abs(Math.Sin(gait*Math.PI/10)):0);
        for(int side=-1;side<=1;side+=2){
            double stride=gait==0?0:Math.Sin((gait-1)*Math.PI/10+(side>0?0:Math.PI))*.36;
            double fx=pose.X+stride*Math.Cos(pose.Angle)-side*.34*Math.Sin(pose.Angle);
            double fy=pose.Y+stride*Math.Sin(pose.Angle)+side*.34*Math.Cos(pose.Angle);
            int floor=air||b.Out?0:(int)Math.Round(World.Clamp(Floor(s.Config.Map,fx,fy,pose.Z)-pose.Z,-.56,.56)/.04);
            street.Fly(Leg(side,gait,floor,airPose),pose,i,0,squash,0);
        }
        bool phone=s.Phones!=null&&i<s.Phones.Length&&s.Phones[i].Phone&&!b.Out;
        int mode=phone?6:b.Handling==ToolState.Reloading||b.Handling==ToolState.Switching?5:b.Action=="Shopping"?2:b.Action=="Activating"||b.Action=="Defusing"?3:!b.Spent?1:air?4:0;
        street.Fly(CityArt.FlyBody,pose,i,lean,squash,lift+bob);
        street.Fly(Arms(mode,mode==0&&gait>0?gait%20:phase),pose,i,lean,squash,lift+bob);
        if(phone)street.Fly(DoomArt.Phone(s.Phones[i],s.Frame,time),pose,i,lean,squash,lift+bob);
    }
}
}
