using System;

namespace FlyWireArena {
public sealed class MovementTask {
    public int Site=-1, Node=-1, RetryAt, ProgressAt, CrossingStarted, Failures, BlockedTicks, Unresolved;
    public double Best, Command, Delta, Crossing;
    public double GoalX, GoalY, GoalZ;
    public string Status="Waiting", Reason="";
    internal MovementTask Copy(){return (MovementTask)MemberwiseClone();}
}

internal sealed partial class World {
    bool ReachedGround(Body body,RoundRegion goal){
        if(!goal.Inside(body))return false;
        if(!IsDust)return true;
        var map=DustMap.Data;double floor=map.Floor(body.X,body.Y,body.Z);
        return map.CanLandHere(body)&&(goal.HalfX>0?floor>=goal.Low-.25&&floor<=goal.High+.25:Math.Abs(floor-goal.Z)<.85);
    }

    V3 TargetFor(int i,RoundRegion goal,bool atGoal){
        var body=Bodies[i];var fly=Round.Flies[i];var task=fly.Route;
        task.GoalX=goal.X;task.GoalY=goal.Y;task.GoalZ=goal.Z;
        var destination=new V3(goal.X,goal.Y,goal.Z);
        if(atGoal||!IsDust){task.Status=atGoal?"At goal":"Direct";task.Reason="";return destination;}

        var map=DustMap.Data;int site=Round.Phase==RoundPhase.Planted?Round.Site:fly.ChoiceSite;
        if(task.Site!=site){task.Site=site;task.Node=-1;task.Crossing=0;task.Failures=0;task.RetryAt=Frame;}
        if(task.Node>=0)task.Status="Following route";
        double distance=City.Distance(new V3(body.X,body.Y,body.Z),destination);
        if(distance<5){
            var target=destination;target.Z=map.Floor(target.X,target.Y,body.Z+.48);
            if((goal.HalfX>0||Math.Abs(target.Z-goal.Z)<.9)&&map.DirectRoute(body,target)){
                task.Status="Direct";task.Reason="";return target;
            }
        }
        int blocked=-1;
        if(task.Node>=0){
            var p=map.RoutePoint(task.Node);
            double remaining=City.Distance(new V3(body.X,body.Y,body.Z),p);
            if(remaining<.31){
                int next=map.FollowingPoint(site,task.Node);
                double altitude=map.CrossingAltitude(site,task.Node);
                if(next!=task.Node&&altitude>0&&(body.Flight==FlightState.Grounded||body.Z<altitude-.07)){
                    task.Status="Waiting for takeoff";task.Reason="Route crosses a ledge or step";
                    if(task.Crossing!=altitude)task.CrossingStarted=Frame;
                    task.Crossing=altitude;
                    if(Frame-task.CrossingStarted<Steps(4))return new V3(body.X,body.Y,body.Z);
                    blocked=task.Node;
                }
                if(blocked<0&&next!=task.Node&&next>=0&&map.DirectRoute(body,map.RoutePoint(next))){
                    SetRoutePoint(task,next,body);task.Crossing=altitude;task.CrossingStarted=Frame;
                }
                else if(blocked<0&&next==task.Node&&body.Flight!=FlightState.Grounded&&map.CanLandHere(body)){
                    body.Flight=FlightState.Landing;task.Status="Landing";task.Reason="Descending to the route destination";return p;
                }else blocked=task.Node;
            }else if(remaining<task.Best-.19){
                task.Best=remaining;task.ProgressAt=Frame;task.Failures=0;
            }else if(Frame-task.ProgressAt>=Steps(2.4))blocked=task.Node;
        }
        if(blocked>=0){
            task.Node=-1;task.Crossing=0;task.RetryAt=Frame;task.Failures++;
            task.Reason="Route point stopped making progress";
        }
        if(task.Node<0&&Frame>=task.RetryAt){
            int connected=map.ConnectRoute(body,site,blocked,Bodies);
            if(connected>=0){task.Crossing=0;SetRoutePoint(task,connected,body);task.Status=blocked<0?"Following route":"Replanning";}
            else{
                task.Failures++;task.RetryAt=Frame+Steps(task.Failures>=4?2:.42);
                if(task.Failures==4)task.Unresolved++;
                task.Status="Waiting for route";task.Reason=body.Flight==FlightState.Grounded?"No reachable ground connector":"No clear connector at current altitude";
                if(body.Flight==FlightState.Airborne&&map.CanLandHere(body))body.Flight=FlightState.Landing;
            }
        }
        if(task.Node>=0)return map.RoutePoint(task.Node);
        return new V3(body.X,body.Y,body.Z);
    }

    void SetRoutePoint(MovementTask task,int point,Body body){
        task.Node=point;task.ProgressAt=Frame;
        task.Best=City.Distance(new V3(body.X,body.Y,body.Z),DustMap.Data.RoutePoint(point));
    }
}
}
