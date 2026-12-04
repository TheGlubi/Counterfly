using System;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
namespace FlyWireArena {
internal sealed partial class World {
    internal double Accuracy(int i){double a=GroundedAt(i)&&!Round.Flies[i].Moving?Config.StillAccuracy:Config.MovingAccuracy;return Scrolls?Math.Min(1,a*ScrollAim(i)):a;}
    RoundRegion Destination(int i){
        var r=Round;var f=r.Flies[i];var b=Bodies[i];
        if(r.Phase==RoundPhase.Planted)return Attacks(i)?Config.RoundMap.ObjectiveRegions[r.Site]:new RoundRegion{X=r.X,Y=r.Y,Z=r.Z,Radius=1.73}; // Public site signal.
        if(Attacks(i)&&r.Token==BombState.Dropped&&Accessible(i,r.X,r.Y,r.Z,7))return new RoundRegion{X=r.X,Y=r.Y,Z=r.Z,Radius=1};
        return Config.RoundMap.ObjectiveRegions[f.ChoiceSite];
    }
    void ObserveRound(int i){
        Sense(i);var b=Bodies[i];var f=Round.Flies[i];var goal=Destination(i);
        double side=Math.Sin(Math.Atan2(goal.Y-b.Y,goal.X-b.X)-b.Angle);
        b.Cue[0]=Clamp(b.Cue[0]+.18*(1+side));b.Cue[1]=Clamp(b.Cue[1]+.18*(1-side));
        if(Round.Phase==RoundPhase.Buy){
            int options=0;for(int k=1;k<5;k++)if(CanBuy(i,(ShopItem)k))options++;
            b.Cue[2]=Clamp(b.Cue[2]+.12*options/4);b.Cue[3]=Clamp(b.Cue[3]+.1*f.Credits/16000);
        }
        b.Cue[4]=Clamp(b.Cue[4]+(Attacks(i)?.035:.015)+(Round.Carrier==i?.06:0)+(Round.Phase==RoundPhase.Planted?.05:0));
        double remaining=Clamp((Round.Deadline-Frame)*Dt/Math.Max(1,Round.Phase==RoundPhase.Planted?Config.SignalTime:Config.LiveTime));
        b.Cue[3]=Clamp(b.Cue[3]+.04*(1-remaining)+.025*(f.Shield?1:0)+.02*(f.Boost?1:0));
        if(Round.Token==BombState.Dropped&&Accessible(i,Round.X,Round.Y,Round.Z,7))b.Cue[2]=Clamp(b.Cue[2]+.1);
        if(Round.Drops.Any(p=>Accessible(i,p.X,p.Y,p.Z,4)))b.Cue[2]=Clamp(b.Cue[2]+.035);
        if(MayWork(i,0)||MayWork(i,1))b.Cue[0]=Clamp(b.Cue[0]+.08);
        ScreenGlow(i);
    }
    internal Action<int,int,double[],bool> AcceptedExample;
    internal double NeuralMilliseconds, PhysicsMilliseconds;
    internal int NeuralJobsQueued, NeuralJobsCompleted;

    bool Choose(int i,double bias,int head=-1){
        var brain=Brains[i];var f=Round.Flies[i];double total=0,logit=bias;
        var features=new double[7];features[6]=1;
        for(int k=0;k<6;k++){
            double v=features[k]=Clamp(brain.Signal[k]*3);total+=v;logit+=v*f.Weights[k];
        }
        if(total<.035)return false;
        if(head>=0)for(int k=0;k<7;k++)logit+=features[k]*f.Intent[head*7+k];
        double p=1/(1+Math.Exp(-logit));bool yes=brain.Random01()<p;
        if(head>=0&&AcceptedExample!=null){
            // Curriculum examples exist only in isolated training worlds with already legal actions.
            AcceptedExample(i,head,features,yes);yes=true;
        }
        if(head>=0)f.Decisions++;
        if(Config.Learning){
            for(int k=0;k<6;k++)f.Trace[k]=Clamp(.94*f.Trace[k]+((yes?1:0)-p)*features[k],-3,3);
            if(head>=0)for(int k=0;k<7;k++){int slot=head*7+k;f.IntentTrace[slot]=Clamp(f.IntentTrace[slot]+((yes?1:0)-p)*features[k],-5,5);}
        }
        return yes;
    }
    void ShopStep(int i){
        var f=Round.Flies[i];if(Frame<f.NextChoice)return;f.NextChoice=Frame+35;
        var options=Enumerable.Range(1,4).Where(k=>CanBuy(i,(ShopItem)k)).ToArray();
        if(options.Length==0){f.Decision="No legal purchase";return;}
        if(!Choose(i,.4,0)){f.Decision="Skip purchase";return;}
        double[] drive=options.Select(k=>.02+Brains[i].Signal[k]+.12*(1+Math.Tanh(f.Weights[k]))).ToArray();
        double sample=Brains[i].Random01()*drive.Sum();int index=0;
        while(index<drive.Length-1&&sample>=drive[index])sample-=drive[index++];
        if(Buy(i,(ShopItem)options[index]))f.Accepted++;else f.Rejected++;
    }
    void CollectOrdinary(int i){
        var r=Round;var b=Bodies[i];var f=r.Flies[i];
        for(int j=0;j<r.Drops.Count;j++){
            var p=r.Drops[j];if((p.Item==ShopItem.Boost&&Attacks(i))||f.Owns(p.Item)||!Accessible(i,p.X,p.Y,p.Z,1.6))continue;
            if(p.Item==ShopItem.Boost)f.Boost=true;
            else TakeRoundWeapon(i,p.Item,p.Loaded,p.Reserve);
            r.Drops.RemoveAt(j);return;
        }
    }
    void PlayFly(int i){
        var b=Bodies[i];var f=Round.Flies[i];var brain=Brains[i];var s=brain.Signal;
        FinishAction(b);Decode(b,brain,Config,Frame);
        if(!f.SiteChosen&&s.Sum()>.035){
            f.ChoiceSite=Choose(i,2*(s[0]-s[1]))?0:1;
            if(IsDust)f.ChoiceSite=DustMap.Data.ReachableSite(b,f.ChoiceSite,Bodies);
            f.SiteChosen=true;
        }
        if(Frame>=f.NextChoice){
            f.NextChoice=Frame+20;
            int site=MayWork(i,0)?0:MayWork(i,1)?1:-1;
            if(!f.Working&&site>=0&&!Scrolling(i)&&Choose(i,1.25,1)){f.Site=site;f.Working=true;f.Accepted++;}
            bool nearby=Round.Token==BombState.Dropped&&Attacks(i)&&Accessible(i,Round.X,Round.Y,Round.Z,1.6);
            if(!f.Working&&(nearby||Round.Drops.Any(p=>!f.Owns(p.Item)&&Accessible(i,p.X,p.Y,p.Z,1.6)))&&Choose(i,1.1)){
                CollectBomb(i);CollectOrdinary(i);
            }
        }
        if(f.Working&&MayWork(i,f.Site)){f.Route.Status="Interacting";f.Route.Reason="";f.Route.Command=f.Route.Delta=0;b.Speed=0;f.Moving=false;b.Action=Round.Phase==RoundPhase.Planted?"Defusing":"Activating";return;}
        CancelWork(i);
        if(IsDust&&RetakeFlight(i))return;
        var goal=Destination(i);double beforeX=b.X,beforeY=b.Y;
        bool arrived=ReachedGround(b,goal),hold=false;
        var waypoint=new V3(b.X,b.Y,b.Z);
        // On Dust II a fly that has reached its goal keeps moving: it walks between nearby points, stops
        // briefly to hold an angle or to shoot, and rotates to the other site after a quiet spell.
        bool patrol=IsDust&&Patrols(i)&&(arrived||f.Patrol>0)&&PatrolStep(i,goal,out waypoint,out hold);
        if(!patrol){goal=Destination(i);arrived=ReachedGround(b,goal);waypoint=TargetFor(i,goal,arrived);}
        bool hasRoute=patrol||arrived||City.Distance(new V3(b.X,b.Y,b.Z),waypoint)>.07;
        double angle=Math.Atan2(waypoint.Y-b.Y,waypoint.X-b.X);
        // A defender retaking a planted site fights an attacker it sees before going for the bomb, while time allows.
        // Only at the site itself (within 6 units of the bomb): on the way there the defender keeps running.
        bool clearing=Round.Phase==RoundPhase.Planted&&!Attacks(i)&&b.Target>=0&&b.Loaded>0&&b.Flight==FlightState.Grounded&&
            Round.Deadline-Frame>WorkTicks(i)+Steps(4)&&Math.Abs(b.X-Round.X)+Math.Abs(b.Y-Round.Y)<6&&Math.Abs(b.Z-Round.Z)<2;
        if(clearing)hold=true;
        if(hold&&b.Target>=0){var t=Bodies[b.Target];angle=Math.Atan2(t.Y-b.Y,t.X-b.X);}
        bool active=s.Sum()>.025;
        if(active&&(b.Action!="Withdraw"||b.Target<0||arrived)){
            if(!hold||b.Target>=0)b.Angle+=Clamp(City.Wrap(angle-b.Angle),-.20,.20);
            // Retake sprint: after a plant, defenders run to the bomb at full walking speed. At the usual pace a
            // rotation between the Dust II sites took longer than the 40-second bomb timer.
            bool retake=Round.Phase==RoundPhase.Planted&&!Attacks(i);
            double pace=retake?1/Math.Max(.1,Config.MovementScale):.56+.44*Clamp(s.Sum()*1.9);
            b.Speed=Config.WalkSpeed*Config.MovementScale*pace*Math.Max(0,Math.Cos(angle-b.Angle));
            b.Action=patrol?"Patrolling":"Moving";
            if(!hasRoute){b.Speed=0;b.Action="Replanning";}
            if(clearing){b.Speed=0;b.Action="Clearing the site";}
            else if(patrol&&hold){b.Speed=0;b.Action=b.Target>=0?"Aiming":"Holding an angle";}
            else if(arrived&&!patrol){b.Speed=0;b.Action=b.Flight==FlightState.Grounded?"At site":"Landing";
                if(b.Flight!=FlightState.Grounded)b.Flight=FlightState.Landing;b.NextFlight=Frame+15;}

        }
        if(!hasRoute)b.Speed=0;
        if(Scrolls){b.Speed*=ScrollPace(i);if(Scrolling(i))b.Action="Scrolling";else if(LockedIn(i)&&b.Action=="Moving")b.Action="Locked in";}
        f.Route.Command=b.Speed;
        FlyStep(i);Move3D(b,Math.Cos(b.Angle)*b.Speed*Dt,Math.Sin(b.Angle)*b.Speed*Dt);
        double travel=Math.Sqrt((b.X-beforeX)*(b.X-beforeX)+(b.Y-beforeY)*(b.Y-beforeY));b.Distance+=travel;f.Route.Delta=travel;if(Math.Abs(b.Speed)>.3&&travel<.005)f.Route.BlockedTicks++;f.Moving=travel>.00001;
    }
    // Retake flight: after a plant, a defender far from the bomb flies there instead of walking the ground routes.
    // It climbs straight up, flies level over the roofs at 1.5 times walking speed and drops down beside the bomb.
    // False when the fly walks this tick (close to the bomb, no clear flight path, or the flight is over).
    const double RetakeFlightRange=9,RetakeFlightPace=1.5;
    bool RetakeFlight(int i){
        var r=Round;var b=Bodies[i];var f=r.Flies[i];
        if(r.Phase!=RoundPhase.Planted||Attacks(i)||f.Air>=4)return false;
        var map=DustMap.Data;double dx=f.AirX-b.X,dy=f.AirY-b.Y,flat=Math.Sqrt(dx*dx+dy*dy);
        if(f.Air==0){
            double bomb=Math.Sqrt((r.X-b.X)*(r.X-b.X)+(r.Y-b.Y)*(r.Y-b.Y));
            if(bomb<RetakeFlightRange||Frame<f.AirRetry||b.Flight==FlightState.TakingOff)return false;
            f.AirRetry=Frame+Steps(1.5);
            // Landing points on a ring around the bomb, a different start per fly so they do not land on each other.
            for(int k=0;k<9;k++){
                double a=(i+k)*Math.PI/4,radius=k==8?0:.85;
                double x=r.X+radius*Math.Cos(a),y=r.Y+radius*Math.Sin(a),z=map.Floor(x,y,r.Z+.5);
                if(Math.Abs(z-r.Z)>.5)continue;
                double level=map.FlightLevel(new V3(b.X,b.Y,b.Z),new V3(x,y,z),Ceiling);
                if(level<=0)continue;
                f.Air=1;f.AirZ=level;f.AirX=x;f.AirY=y;f.AirStalled=0;break;
            }
            if(f.Air==0)return false;
            dx=f.AirX-b.X;dy=f.AirY-b.Y;flat=Math.Sqrt(dx*dx+dy*dy);
        }
        double beforeX=b.X,beforeY=b.Y;
        // The flight is steered here, not by the brain's random takeoffs and landings.
        b.NextFlight=Frame+25;f.Route.Crossing=0;f.Route.Status="Flying to the bomb";f.Route.Reason="";
        f.Patrol=0;b.Speed=0;
        if(f.Air==1){
            if(b.Flight==FlightState.Grounded||b.Flight==FlightState.Landing){if(b.Flight==FlightState.Grounded)b.Takeoffs++;b.Flight=FlightState.TakingOff;}
            b.AltitudeGoal=f.AirZ;b.Action="Taking off for the bomb";
            if(b.Z>=f.AirZ-.2&&b.Flight!=FlightState.TakingOff)f.Air=2;
        }
        if(f.Air==2){
            b.AltitudeGoal=f.AirZ;b.Action="Flying to the bomb";
            double angle=Math.Atan2(dy,dx);b.Angle+=Clamp(City.Wrap(angle-b.Angle),-.20,.20);
            double speed=Config.WalkSpeed*RetakeFlightPace;
            b.Speed=Math.Min(speed,flat/Dt)*Math.Max(0,Math.Cos(angle-b.Angle));
            if(flat<.15)f.Air=3;
        }
        if(f.Air==3){
            b.Speed=0;b.Action="Landing at the bomb";
            if(b.Flight==FlightState.Grounded)f.Air=4;else b.Flight=FlightState.Landing;
        }
        f.Route.Command=b.Speed;
        FlyStep(i);Move3D(b,Math.Cos(b.Angle)*b.Speed*Dt,Math.Sin(b.Angle)*b.Speed*Dt);
        double travel=Math.Sqrt((b.X-beforeX)*(b.X-beforeX)+(b.Y-beforeY)*(b.Y-beforeY));b.Distance+=travel;f.Route.Delta=travel;f.Moving=travel>.00001;
        // Something in the way (a fly, an unexpected edge): give up the flight and walk, or plan a new one later.
        if(f.Air==2&&b.Speed>.3&&travel<.005){if(++f.AirStalled>Steps(1)){f.Air=0;b.AltitudeGoal=b.Z;}}else f.AirStalled=0;
        if((f.Air==1||f.Air==2)&&b.Flight==FlightState.Landing)f.Air=0;
        if(f.Air==4){b.Action="At site";}
        return f.Air!=4;
    }
    // Who patrols its goal instead of standing on it: everyone in the live round except an attacker that
    // carries or fetches the bomb, and after the plant the attackers guarding it (defenders must defuse).
    bool Patrols(int i){
        var r=Round;
        if(r.Phase==RoundPhase.Planted)return Attacks(i);
        if(r.Phase!=RoundPhase.Live)return false;
        return !(Attacks(i)&&(r.Carrier==i||r.Token==BombState.Dropped));
    }
    // One patrol tick. False when the fly rotated to another site this tick (its goal changed).
    bool PatrolStep(int i,RoundRegion goal,out V3 waypoint,out bool hold){
        var b=Bodies[i];var f=Round.Flies[i];var map=DustMap.Data;var brain=Brains[i];
        waypoint=new V3(b.X,b.Y,b.Z);hold=false;
        if(Math.Abs(goal.X-f.PatrolX)+Math.Abs(goal.Y-f.PatrolY)>.5){f.Patrol=f.HoldUntil=f.Idle=0;f.PatrolX=goal.X;f.PatrolY=goal.Y;}
        if(b.Target<0)f.Idle++;else f.Idle=0;
        if(Rotate(i)){f.Patrol=0;return false;}
        if(b.Target>=0&&b.Loaded>0){hold=true;return true;} // Stop to shoot: still flies are more accurate.
        if(f.Patrol>0){
            var p=map.RoutePoint(f.Patrol-1);
            if(City.Distance(new V3(b.X,b.Y,0),new V3(p.X,p.Y,0))>=.35&&Frame<f.PatrolUntil){waypoint=p;return true;}
            f.Patrol=0;f.HoldUntil=Frame+Steps(.6+1.6*brain.Random01());hold=true;return true;
        }
        if(Frame<f.HoldUntil){hold=true;return true;}
        if(b.Flight!=FlightState.Grounded)return false;
        int id=map.PatrolPoint(b,goal,3,brain.Random01);
        if(id<0){f.HoldUntil=Frame+Steps(1);hold=true;return true;}
        f.Patrol=id+1;f.PatrolUntil=Frame+Steps(6);waypoint=map.RoutePoint(id);return true;
    }
    // After 12 to 21 quiet seconds at its site an attacker joins the bomb carrier's site. Defenders hold their
    // sites until the plant, so both stay covered.
    bool Rotate(int i){
        var r=Round;var f=r.Flies[i];
        if(r.Phase!=RoundPhase.Live||!Attacks(i)||f.Idle<Steps(12+(i*7+r.Number*3)%10))return false;
        f.Idle=0;if(r.Carrier<0||Bodies[r.Carrier].Out)return false;
        int site=r.Flies[r.Carrier].ChoiceSite;
        if(site==f.ChoiceSite)return false;
        int reachable=DustMap.Data.ReachableSite(Bodies[i],site,Bodies);if(reachable!=site)return false;
        f.ChoiceSite=site;f.Decision="Rotating to "+(site==0?"A":"B");return true;
    }
    void RoundEmptyAction(int i,double[] damage,int[] hits){
        var b=Bodies[i];var f=Round.Flies[i];
        bool alternate=f.Gear==2?f.Sidearm>=0&&f.SideLoaded+f.SideReserve>0:f.HasRifle&&f.PrimaryLoaded+f.PrimaryReserve>0;
        if(alternate){StoreRoundAmmo(i);f.Gear=f.Gear==2?f.Sidearm:2;EquipRound(i);b.Handling=ToolState.Switching;b.FinishAt=Frame+Steps(.3);return;}
        int j=b.Target;if(j<0||Frame<b.NextHit||Dist(b,Bodies[j])>Config.Reach||!Visible(b,Bodies[j]))return;
        double dealt=Math.Min(Config.HitDamage,Math.Max(0,Config.DamageLimit-Bodies[j].Damage-damage[j]));f.Contribution+=dealt;f.Dealt(j,dealt);damage[j]+=Config.HitDamage;hits[j]++;b.Hits++;b.EmptyContacts++;b.BiteAt=b.AcceptedAt=Frame;b.LastAcceptance="Bite";
        b.NextHit=Frame+Steps(Config.HitInterval);Round.Flies[j].LastEnemy=i;
    }
    void SeparateRoundBodies(){
        for(int i=0;i<10;i++)for(int j=i+1;j<10;j++){
            var a=Bodies[i];var b=Bodies[j];if(a.Out||b.Out||Math.Abs(a.Z-b.Z)>=1.6)continue;
            double x=a.X-b.X,y=a.Y-b.Y,d=Math.Sqrt(x*x+y*y),span=Math.Sqrt(2.56-(a.Z-b.Z)*(a.Z-b.Z));if(d>=span)continue;
            double k=(span-d)/2;if(d<.00001){x=1;y=0;}else{x/=d;y/=d;}
            // A valid interaction owns its stationary position. Only the other participant yields.
            bool first=Round.Flies[i].Working,second=Round.Flies[j].Working;
            if(!first)Move3D(a,x*k*(second?2:1),y*k*(second?2:1));
            if(!second)Move3D(b,-x*k*(first?2:1),-y*k*(first?2:1));
        }
    }
    void CounterStep(){
        var r=Round;BeginControls();
        NeuralJobsQueued=NeuralJobsCompleted=0;
        NeuralMilliseconds=PhysicsMilliseconds=0;
        foreach(var f in r.Flies)for(int k=0;k<14;k++)f.IntentTrace[k]*=IntentDecay;
        bool shop=r.Phase==RoundPhase.Buy,play=r.Phase==RoundPhase.Live||r.Phase==RoundPhase.Planted;
        if(shop||play){
            RememberCenters();
            for(int i=0;i<10;i++)if(!Bodies[i].Out)ObserveRound(i);
            long neuralStart=Stopwatch.GetTimestamp();
            NeuralJobsQueued=Bodies.Count(body=>!body.Out);
            Parallel.For(0,Bodies.Length,i=>{if(Bodies[i].Out)return;var brain=Brains[i];brain.WindowSpikes=0;brain.Steps(Bodies[i].Cue,20);});
            NeuralJobsCompleted=NeuralJobsQueued;
            NeuralMilliseconds=(Stopwatch.GetTimestamp()-neuralStart)*1000.0/Stopwatch.Frequency;
            ScrollAll();
            if(shop)for(int i=0;i<10;i++){if(Bodies[i].Out)continue;Bodies[i].Angle+=Dt*Clamp(Brains[i].Signal[0]-Brains[i].Signal[1],-1,1);
                if(Scrolling(i)){Bodies[i].Action="Scrolling";r.Flies[i].Decision="Scrolling instead of buying";continue;}if(Bodies[i].Action=="Scrolling")Bodies[i].Action="Shopping";ShopStep(i);}
            if(play){
                long physicsStart=Stopwatch.GetTimestamp();
                var damage=new double[10];var hits=new int[10];var gains=new double[10];
                for(int i=0;i<10;i++)if(!Bodies[i].Out)PlayFly(i);
                SeparateRoundBodies();AdvanceShots(damage,hits,gains);
                for(int i=0;i<10;i++){
                    var b=Bodies[i];if(b.Out)continue;
                    var previous=previousCenters[i];r.Flies[i].Moving=Math.Abs(previous.X-b.X)+Math.Abs(previous.Y-b.Y)>.00001;
                    if(r.Flies[i].Working||Scrolling(i)||Brains[i].Signal.Sum()<.035)continue;
                    if(b.Loaded>0){if(b.Target>=0)FireTool(i,b.Target,damage,hits,gains);}
                    else if(b.Stock>0)RequestReload(b);
                    else RoundEmptyAction(i,damage,hits);
                }
                for(int i=0;i<10;i++){
                    var b=Bodies[i];if(b.Out)continue;var f=r.Flies[i];
                    if(damage[i]>0&&f.Shield){double absorbed=Math.Min(f.Armor,damage[i]*.5);f.Armor-=(int)Math.Ceiling(absorbed);damage[i]-=absorbed;}
                    b.Damage=Clamp(b.Damage+damage[i],0,100);b.Received+=hits[i];if(hits[i]>0)b.StruckAt=Frame;
                    b.Noci=Clamp(b.Noci*Math.Exp(-Dt/Config.NociTau)+damage[i]/Config.NociScale);
                    Reinforce(i,ScrollImpulse(i),Clamp(damage[i]/Config.NociScale));
                    if(b.Damage>=Config.DamageLimit)RoundKO(i);
                }
                PhysicsMilliseconds=(Stopwatch.GetTimestamp()-physicsStart)*1000.0/Stopwatch.Frequency;
            }else for(int i=0;i<10;i++)Reinforce(i,ScrollImpulse(i),0);
        }else ScrollAll();
        Frame++;ResolveRound();EndControls();
    }
    static readonly double IntentDecay=Math.Exp(-Dt/105);
}
}
