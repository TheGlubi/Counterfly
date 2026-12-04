using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;

namespace FlyWireArena {
internal sealed class StallProbe {
    readonly Session session;
    readonly string name;
    readonly int rounds;
    readonly double limit;
    readonly Stopwatch wall=Stopwatch.StartNew();
    readonly List<object> trace=new List<object>();
    double next, previousWall;
    long frames;
    int lastRound, lastPhase=-1;
    Body[] previous;
    bool screenshot, pausedCheck;
    public StallProbe(Session s,string name,int rounds,double limit){session=s;this.name=name;this.rounds=rounds;this.limit=limit;}
    public static Settings Config(string[] args){
        var c=Files.Read<Settings>(Files.PathOf("settings.json"));string reason;
        c.RoundMap=CounterMap.Inspect(out reason);if(c.RoundMap==null)throw new InvalidDataException(reason);
        c.Mode=ArenaMode.Counterfly;c.Map=c.RoundMap.Arena;c.Flies=10;
        c.Learning=Array.IndexOf(args,"off")<0;c.Seed=int.Parse(args[2]);c.SwapBases=Array.IndexOf(args,"swap")>=0;
        return c;
    }
    public void Record(Desk d){
        try{
            var s=session.Latest;var r=s.Round;double now=wall.Elapsed.TotalSeconds;
            if(name.StartsWith("fixed-on")&&!pausedCheck&&r.Phase==RoundPhase.Buy&&r.Deadline-s.Frame<12){
                pausedCheck=true;session.PauseAtBoundary();int frame=session.Latest.Frame;
                string file=Files.PathOf("validation/stall-boundary.fwa");session.Checkpoint(file,false);
                System.Threading.Thread.Sleep(100);if(session.Latest.Frame!=frame)throw new Exception("Pause advanced buy phase.");
                session.Checkpoint(file,true);if(session.Latest.Frame!=frame)throw new Exception("Reload changed buy deadline.");
                session.Paused=false;
            }
            if(now>=next||r.Number!=lastRound||(int)r.Phase!=lastPhase){
                next=now+1;lastRound=r.Number;lastPhase=(int)r.Phase;
                trace.Add(new{wall=now,sim=s.Time,tick=s.Frame,phase=r.Phase.ToString(),round=r.Number,r.Deadline,
                    paints=d.Arena.Paints-frames,interval=now-previousWall,stepMedianMs=session.NeuralWorkerMs.Median(),workerError=session.Error,session.WorkerStarted,session.WorkerFinished,session.PendingSeconds,
                    r.Purchases,r.Activations,r.Defuses,r.Score,s.NeuralMilliseconds,s.PhysicsMilliseconds,s.NeuralJobsQueued,s.NeuralJobsCompleted,
                    fly=s.Bodies.Select((b,i)=>new{id=s.Roster[i].Id,b.Action,b.Speed,b.X,b.Y,b.Z,air=b.Flight.ToString(),b.Out,
                        site=r.Flies[i].ChoiceSite,route=r.Flies[i].Route,working=r.Flies[i].Working,spikes=s.Spikes[i],travel=previous==null?0:b.Distance-previous[i].Distance,
                        drift=previous==null?0:City.Distance(new V3(b.X,b.Y,b.Z),new V3(previous[i].X,previous[i].Y,previous[i].Z)),
                        weapon=b.Handling.ToString(),ammo=b.RifleLoaded,shots=b.RifleShots}).ToArray()});
                previous=s.Bodies;frames=d.Arena.Paints;previousWall=now;
                if(trace.Count%5==0)Write(s);
            }
            if(!screenshot&&s.Time>=35){
                screenshot=true;d.SelectFly(0);d.Arena.Recenter();d.Arena.Orbit(2.2,-.22);
                using(var bitmap=new Bitmap(d.ClientSize.Width,d.ClientSize.Height)){
                    d.RefreshChrome();d.Refresh();d.Controls[0].DrawToBitmap(bitmap,new Rectangle(Point.Empty,d.ClientSize));
                    bitmap.Save(Files.PathOf("validation/stall-"+name+".png"));
                }
            }
            if(s.Time>=limit||r.Number>rounds||s.Result!=""||session.Error!=null||now>1100){Write(s);d.Close();}
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/stall-"+name+"-error.txt"),e.ToString());Environment.ExitCode=1;d.Close();}
    }
    void Write(Sample s){
        Files.JsonFile(Files.PathOf("validation/stall-"+name+".json"),new{stage=name,s.Config.Seed,s.Config.SwapBases,s.Config.Learning,
            s.Config.BuyTime,s.Config.LiveTime,s.Config.ResultTime,s.Config.SignalTime,version=PolicyFile.CounterVersion,graph=session.Graph.Hash,
            identities=s.Roster,parameters=s.Weights,readouts=s.Round.Flies.Select(f=>f.Weights),trace,pausedCheck});
    }
}
}
