using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;

namespace FlyWireArena {
internal sealed partial class DustMap {
    const string RouteFile="maps/de_dust2_cs2.routes";
    readonly Lazy<GroundRoutes> routes;
    sealed class GroundRoutes {
        public int[][] Next;
        public double[][] Cost,Altitude;
    }

    // These tests call the same axis sweeps and body-clearance rules as gameplay.
    bool WalkableLink(V3 a,V3 end){
        var body=new Body{X=a.X,Y=a.Y,Z=a.Z};
        int steps=Math.Max(1,(int)Math.Ceiling(City.Distance(a,end)/.35));
        for(int step=1;step<=steps;step++){
            double x=a.X+(end.X-a.X)*step/steps,y=a.Y+(end.Y-a.Y)*step/steps;
            Move(body,x-body.X,y-body.Y);
            if(Math.Abs(body.X-x)+Math.Abs(body.Y-y)>.035)return false;
            if(body.Flight==FlightState.Landing){
                double floor=Floor(body.X,body.Y,body.Z);
                if(body.Z-floor>.62||!Fits(body.X,body.Y,floor))return false;
                body.Z=floor;body.Flight=FlightState.Grounded;
            }
        }
        return Math.Abs(body.Z-end.Z)<.23;
    }

    internal void SaveGroundRoutes(CounterMap map){
        var incoming=Enumerable.Range(0,points.Length).Select(i=>new List<Tuple<int,double>>()).ToArray();
        for(int i=0;i<points.Length;i++){
            var p=points[i];if(!Fits(p.X,p.Y,p.Z))continue;
            foreach(int j in Nearby(p.X,p.Y,1)){
                if(j==i)continue;
                var q=points[j];double distance=City.Distance(p,q);
                if(distance<=.1||distance>3.96||Math.Abs(q.Z-p.Z)>6)continue;
                if(Math.Abs(q.Z-p.Z)<=1.4&&WalkableLink(p,q)){incoming[j].Add(Tuple.Create(i,0.0));continue;}
                double altitude=Overflight(p,q,6.9);
                if(altitude>0)incoming[j].Add(Tuple.Create(i,altitude));
            }
        }
        Files.Atomic(Files.PathOf(RouteFile),stream=>{
            var writer=new BinaryWriter(stream);writer.Write("flight-routes-1");writer.Write(hash);writer.Write(points.Length);
            for(int site=0;site<2;site++){
                var steps=Enumerable.Repeat(-1,points.Length).ToArray();
                var cost=Enumerable.Repeat(double.PositiveInfinity,points.Length).ToArray();
                var altitudes=new double[points.Length];
                var queue=new SortedSet<Tuple<double,int>>();
                var region=map.ObjectiveRegions[site];
                for(int i=0;i<points.Length;i++){
                    var p=points[i];
                    if(incoming[i].Count>0&&p.Z>=region.Low-.25&&p.Z<=region.High+.25&&region.Inside(new Body{X=p.X,Y=p.Y})){
                        cost[i]=0;steps[i]=i;queue.Add(Tuple.Create(0.0,i));
                    }
                }
                if(queue.Count==0)throw new InvalidDataException("No usable objective surface.");
                while(queue.Count>0){
                    var item=queue.Min;queue.Remove(item);int v=item.Item2;
                    if(item.Item1!=cost[v])continue;
                    foreach(var edge in incoming[v]){
                        int u=edge.Item1;
                        double distance=cost[v]+City.Distance(points[u],points[v])+Math.Abs(points[u].Z-points[v].Z)*.7+(edge.Item2>0?2:0);
                        if(distance>=cost[u])continue;
                        cost[u]=distance;steps[u]=v;altitudes[u]=edge.Item2;queue.Add(Tuple.Create(distance,u));
                    }
                }
                for(int i=0;i<points.Length;i++){writer.Write(steps[i]);writer.Write(cost[i]);writer.Write(altitudes[i]);}
            }
            writer.Flush();
        });
    }
    GroundRoutes LoadGroundRoutes(){
        using(var reader=new BinaryReader(File.OpenRead(Files.PathOf(RouteFile)))){
            if(reader.ReadString()!="flight-routes-1"||reader.ReadString()!=hash||reader.ReadInt32()!=points.Length)throw new InvalidDataException("Route data does not match this arena.");
            var table=new GroundRoutes{Next=new int[2][],Cost=new double[2][],Altitude=new double[2][]};
            for(int site=0;site<2;site++){
                table.Next[site]=new int[points.Length];table.Cost[site]=new double[points.Length];table.Altitude[site]=new double[points.Length];
                for(int i=0;i<points.Length;i++){table.Next[site][i]=reader.ReadInt32();table.Cost[site][i]=reader.ReadDouble();table.Altitude[site][i]=reader.ReadDouble();}
            }
            return table;
        }
    }
    IEnumerable<int> Nearby(double x,double y,int range){
        int bx=(int)Math.Floor(x/4),by=(int)Math.Floor(y/4);
        for(int i=bx-range;i<=bx+range;i++)for(int j=by-range;j<=by+range;j++){
            List<int> list;if(bins.TryGetValue(Key(i,j),out list))foreach(int id in list)yield return id;
        }
    }
    internal V3 RoutePoint(int id){return points[id];}
    internal void ValidateRoutes(){var table=routes.Value;if(table.Next.Any(site=>!site.Any(node=>node>=0)))throw new InvalidDataException("A site has no usable routes.");}
    internal int FollowingPoint(int site,int id){return routes.Value.Next[site][id];}
    internal bool CanLandHere(Body body){
        double floor=Floor(body.X,body.Y,body.Z);
        return body.Z-floor<.12||Fits(body.X,body.Y,floor);
    }
    const double FlightClearance=1.68;
    double Overflight(V3 a,V3 b,double limit){
        if(!Fits(b.X,b.Y,b.Z))return 0;
        for(double z=Math.Max(a.Z,b.Z)+.45;z-Math.Min(a.Z,b.Z)<=limit;z+=.65){
            bool clear=true;
            foreach(var offset in Offsets){
                var start=new V3(a.X+offset.X,a.Y+offset.Y,a.Z+.21);
                var end=new V3(b.X+offset.X,b.Y+offset.Y,b.Z+.21);
                if(Ray(start,new V3(start.X,start.Y,z+FlightClearance))<1||Ray(end,new V3(end.X,end.Y,z+FlightClearance))<1){clear=false;break;}
            }
            if(clear&&DirectRoute(new Body{X=a.X,Y=a.Y,Z=z,Flight=FlightState.Airborne},b))return z;
        }
        return 0;
    }
    // Lowest altitude for a straight flight from a to b: climb straight up at a, fly level, drop straight down at b.
    // 0 when there is none below the ceiling, for example when a roof or arch is above either point.
    internal double FlightLevel(V3 a,V3 b,double ceiling){
        if(!Fits(b.X,b.Y,b.Z))return 0;
        for(double z=Math.Max(a.Z,b.Z)+1;z+FlightClearance<=ceiling;z+=1.3){
            foreach(var offset in Offsets){
                var start=new V3(a.X+offset.X,a.Y+offset.Y,a.Z+.21);
                var end=new V3(b.X+offset.X,b.Y+offset.Y,b.Z+.21);
                // A blocked column stays blocked higher up.
                if(Ray(start,new V3(start.X,start.Y,z+FlightClearance))<1||Ray(end,new V3(end.X,end.Y,z+FlightClearance))<1)return 0;
            }
            if(DirectRoute(new Body{X=a.X,Y=a.Y,Z=z,Flight=FlightState.Airborne},new V3(b.X,b.Y,z)))return z;
        }
        return 0;
    }
    internal double CrossingAltitude(int site,int node){return routes.Value.Altitude[site][node];}
    internal bool DirectRoute(Body body,V3 end){
        var start=new V3(body.X,body.Y,body.Z);
        if(body.Flight==FlightState.Grounded)return WalkableLink(start,end);
        double distance=City.Distance(start,end);
        int samples=Math.Max(1,(int)Math.Ceiling(distance/.35));
        for(int step=1;step<=samples;step++){
            double x=start.X+(end.X-start.X)*step/samples,y=start.Y+(end.Y-start.Y)*step/samples;
            if(!Fits(x,y,start.Z)||Floor(x,y,start.Z)>start.Z+.03)return false;
        }
        return true;
    }
    internal int ConnectRoute(Body body,int site,int blocked,Body[] others){
        var table=routes.Value;var area=Nearby(body.X,body.Y,1);
        var candidates=area.Where(id=>id!=blocked&&table.Next[site][id]>=0)
            .Select(id=>new{Id=id,Flat=City.Distance(new V3(body.X,body.Y,0),points[id]),Height=Math.Abs(points[id].Z-body.Z)})
            .Where(p=>p.Flat<4.7&&(body.Flight!=FlightState.Grounded||p.Height<1.5))
            .OrderBy(p=>p.Flat*1.35+p.Height*.8+table.Cost[site][p.Id]+(blocked>=0?Crowding(points[p.Id],body,others):0));
        foreach(var option in candidates.Take(20))if(DirectRoute(body,points[option.Id]))return option.Id;
        return -1;
    }
    // A walkable route point near a goal for a fly that has reached it: inside the goal or up to `spread`
    // beyond its edge, on about the same level, a few steps away and reachable in a straight line.
    internal int PatrolPoint(Body body,RoundRegion goal,double spread,Func<double> random){
        double reach=(goal.HalfX>0?Math.Max(goal.HalfX,goal.HalfY):goal.Radius)+spread;
        var options=Nearby(goal.X,goal.Y,2).Where(id=>{
            var p=points[id];double fromGoal=City.Distance(new V3(goal.X,goal.Y,0),new V3(p.X,p.Y,0));
            double step=City.Distance(new V3(body.X,body.Y,0),new V3(p.X,p.Y,0));
            return fromGoal<=reach&&step>=1.2&&step<=7&&Math.Abs(p.Z-body.Z)<1.2&&Fits(p.X,p.Y,p.Z);
        }).ToList();
        for(int tries=0;tries<8&&options.Count>0;tries++){
            int k=(int)(random()*options.Count);if(k>=options.Count)k=options.Count-1;
            int id=options[k];options.RemoveAt(k);
            if(DirectRoute(body,points[id]))return id;
        }
        return -1;
    }
    internal int ReachableSite(Body body,int preferred,Body[] others){
        if(ConnectRoute(body,preferred,-1,others)>=0)return preferred;
        return ConnectRoute(body,1-preferred,-1,others)>=0?1-preferred:preferred;
    }
    static double Crowding(V3 point,Body body,Body[] others){
        double cost=0;
        foreach(var other in others)if(other!=body&&!other.Out&&Math.Abs(other.Z-body.Z)<1.6)
            cost+=Math.Max(0,1.6-City.Distance(point,new V3(other.X,other.Y,other.Z)))*6;
        return cost;
    }
}
}
