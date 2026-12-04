using System;
using System.Linq;

namespace FlyWireArena {
internal static class RouteChecks {
    internal static void Run(){
        string reason;var config=CounterMap.Inspect(out reason);
        if(config==null)throw new InvalidOperationException(reason);
        var map=DustMap.Data;map.ValidateRoutes();
        var spawns=config.AttackerSpawns.Concat(config.DefenderSpawns).ToArray();
        var bodies=spawns.Select(p=>new Body{X=p.X,Y=p.Y,Z=map.Floor(p.X,p.Y,p.Z)}).ToArray();
        int tested=0;
        foreach(var body in bodies)for(int site=0;site<2;site++){
            int next=map.ConnectRoute(body,site,-1,bodies);
            if(next<0)throw new InvalidOperationException("A valid spawn has no connector for site "+site+".");
            int count=0;while(true){
                if(++count>2000)throw new InvalidOperationException("Route contains a cycle.");
                int following=map.FollowingPoint(site,next);
                if(following==next){
                    var p=map.RoutePoint(next);var region=config.ObjectiveRegions[site];
                    if(!region.Inside(new Body{X=p.X,Y=p.Y})||p.Z<region.Low-.25||p.Z>region.High+.25)
                        throw new InvalidOperationException("Route ended outside the objective surface.");
                    break;
                }
                next=following;
            }
            tested++;
        }
        Files.JsonFile(Files.PathOf("validation/counter-route-checks.json"),new{routes=tested,spawns=bodies.Length,sites=2,passed=true});
    }
}
}
