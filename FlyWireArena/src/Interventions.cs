using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FlyWireArena {
public enum InterventionMode { Natural, Temporary, Persistent }
public enum SignalTarget { Appetitive, Arousal }

// World-step countdowns make pulse duration independent of wall time and match epoch.
public sealed class Adjustment {
    public InterventionMode Mode;
    public double Value;
    public int Duration,Remaining;
    public Adjustment Copy(){return (Adjustment)MemberwiseClone();}
    public static Adjustment Make(InterventionMode mode,double value,double seconds){
        if(!Enum.IsDefined(typeof(InterventionMode),mode))throw new ArgumentException("Unknown mode.");
        if(mode==InterventionMode.Natural)return new Adjustment();
        double lo=mode==InterventionMode.Temporary?-1:0;
        if(!(value>=lo&&value<=1))throw new ArgumentException("Adjustment is outside its range.");
        int ticks=0;
        if(mode==InterventionMode.Temporary){
            if(!(seconds>=World.Dt&&seconds<=600))throw new ArgumentException("Choose 0.02 to 600 simulated seconds.");
            ticks=(int)Math.Ceiling(seconds/World.Dt-1e-10);
        }
        return new Adjustment{Mode=mode,Value=value,Duration=ticks,Remaining=ticks};
    }
    public void Check(){
        if(!Enum.IsDefined(typeof(InterventionMode),Mode)||!(Value>=(Mode==InterventionMode.Temporary?-1:0)&&Value<=1)||
           (Mode==InterventionMode.Temporary&&(Remaining<1||Duration<Remaining||Duration>30000))||
           (Mode!=InterventionMode.Temporary&&(Duration!=0||Remaining!=0)))throw new InvalidDataException("Invalid saved intervention.");
    }
    public double Raw(double natural){
        if(Mode==InterventionMode.Persistent)return Value;
        if(Mode==InterventionMode.Temporary)return natural+Value*Remaining/Duration;
        return natural;
    }
    public string Describe(){return Mode==InterventionMode.Natural?"Natural":Mode==InterventionMode.Persistent?
        "Persistent "+Value.ToString("0.###"):"Temporary "+Value.ToString("+0.###;-0.###;0")+" ("+(Remaining*World.Dt).ToString("0.00")+" s left)";}
}
public sealed class SignalControl {
    public Adjustment Active=new Adjustment(),Pending;
    public double Natural,Effective;public bool Clamped;
    public double Apply(double natural){
        Natural=World.Clamp(natural);double raw=Active.Raw(Natural);
        Effective=World.Clamp(raw);Clamped=raw!=Effective;return Effective;
    }
    public SignalControl Copy(){var c=(SignalControl)MemberwiseClone();c.Active=Active.Copy();c.Pending=Pending==null?null:Pending.Copy();return c;}
}
public sealed class Individual {
    public string Id,Name;
    public SignalControl Appetitive=new SignalControl(),Arousal=new SignalControl();
    public double Stress,Aversive;public bool Delivered;
    public Individual Copy(){var c=(Individual)MemberwiseClone();c.Appetitive=Appetitive.Copy();c.Arousal=Arousal.Copy();return c;}
    public SignalControl Channel(SignalTarget target){return target==SignalTarget.Appetitive?Appetitive:Arousal;}
    public void ClearReadings(){Stress=Aversive=0;Delivered=false;
        foreach(var c in new[]{Appetitive,Arousal}){c.Natural=c.Effective=0;c.Clamped=false;}}
    public static Individual New(int i){return new Individual{Id=Guid.NewGuid().ToString("N"),Name="F"+(i+1).ToString("00")};}
}
public sealed class InterventionEvent {
    public int Frame;public double Seconds;public string Id,Fly,Parameter,Reason;
    public Adjustment Previous,Current;
}
internal sealed partial class World {
    public Individual[] Roster;
    public string MatchResetPolicy="New individuals";
    public List<InterventionEvent> Changes=new List<InterventionEvent>();
    internal void QueueControl(string id,SignalTarget target,Adjustment setting){
        var f=Roster.SingleOrDefault(a=>a.Id==id);
        if(f==null)throw new InvalidOperationException("The selected individual has left the roster.");
        setting.Check();f.Channel(target).Pending=setting.Copy();
    }
    void Record(Individual f,SignalTarget target,Adjustment old,Adjustment next,string reason){
        Changes.Add(new InterventionEvent{Frame=Frame,Seconds=Sim,Id=f.Id,Fly=f.Name,Parameter=target.ToString(),Reason=reason,Previous=old.Copy(),Current=next.Copy()});
    }
    void Boundary(Individual f,SignalTarget target,bool finish){
        var c=f.Channel(target);
        if(!finish){
            if(c.Pending!=null){Record(f,target,c.Active,c.Pending,"applied");c.Active=c.Pending;c.Pending=null;}
        }else if(c.Active.Mode==InterventionMode.Temporary){
            if(c.Active.Remaining==1){var next=new Adjustment();Record(f,target,c.Active,next,"expired");c.Active=next;}
            else c.Active.Remaining--;
        }
    }
    void BeginControls(){
        for(int i=0;i<Roster.Length;i++){var f=Roster[i];Boundary(f,SignalTarget.Appetitive,false);Boundary(f,SignalTarget.Arousal,false);
            f.Delivered=!Bodies[i].Out;
            if(!f.Delivered){f.Stress*=Math.Exp(-Dt/1.2);f.Arousal.Apply(f.Stress);f.Appetitive.Apply(0);f.Aversive=0;}
        }
    }
    void EndControls(){foreach(var f in Roster){Boundary(f,SignalTarget.Appetitive,true);Boundary(f,SignalTarget.Arousal,true);}}
    internal void SensoryArousal(int i,double proximity){
        var b=Bodies[i];var f=Roster[i];double drive=Clamp(.55*proximity+.35*b.Noci+.10*b.Fatigue);
        drive=Math.Max(drive,b.HidingAlarm);
        f.Stress+= (1-Math.Exp(-Dt/1.2))*(drive-f.Stress);
        double scale=1+.35*f.Arousal.Apply(f.Stress);
        b.Cue[2]=Clamp(b.Cue[2]*scale);b.Cue[3]=Clamp(b.Cue[3]*scale);
    }
    internal void Reinforce(int i,double gain,double loss){
        var b=Bodies[i];var f=Roster[i];double natural=Clamp(gain);
        double positive=f.Appetitive.Apply(natural);f.Aversive=Clamp(loss);
        b.Positive=Clamp(b.Positive*Math.Exp(-Dt/Config.AppetitiveTau)+positive);
        b.Negative=Clamp(b.Negative*Math.Exp(-Dt/Config.AversiveTau)+f.Aversive);
        Brains[i].Learn(positive,f.Aversive,Config.Learning,Config.LearningRate*(IsControl?Config.LocalPlasticityScale:1));
    }
    internal void Inherit(World old,bool learning,bool reset,bool newRoster){
        MatchResetPolicy=newRoster?"New individuals":reset?"Reset interventions":"Retain interventions";
        if(newRoster)return;
        var retained=old.Roster.Select((f,i)=>new{Fly=f,Brain=old.Brains[i]}).ToDictionary(a=>a.Fly.Name);
        for(int i=0;i<Roster.Length;i++){
            var birth=Roster[i];
            if(!retained.ContainsKey(birth.Name))continue; // joining slot has a new identity
            var previous=retained[birth.Name];birth.Id=previous.Fly.Id;
            if(learning&&IsCounter&&old.IsCounter){
                Round.Flies[i].Weights=(double[])old.Round.Flies[i].Weights.Clone();
                Round.Flies[i].Intent=(double[])old.Round.Flies[i].Intent.Clone();Round.Flies[i].IntentUpdates=old.Round.Flies[i].IntentUpdates;
            }
            if(learning){previous.Brain.Gain.CopyTo(Brains[i].Gain,0);Book.Flies[i].Policy=old.Book.Flies[Array.IndexOf(old.Brains,previous.Brain)].Policy.Copy();}
            if(!reset){
                birth.Appetitive=previous.Fly.Appetitive.Copy();birth.Arousal=previous.Fly.Arousal.Copy();birth.ClearReadings();
            }
            foreach(SignalTarget t in new[]{SignalTarget.Appetitive,SignalTarget.Arousal}){
                var oldControl=previous.Fly.Channel(t);
                if(oldControl.Active.Mode!=InterventionMode.Natural||oldControl.Pending!=null)
                    Record(birth,t,oldControl.Active,birth.Channel(t).Active,reset?"match reset":"retained");
            }
        }
    }
    internal void ValidateRoster(){
        if(Roster==null||Roster.Length!=Bodies.Length||Roster.Any(f=>f==null)||Roster.Select(f=>f.Id).Distinct().Count()!=Roster.Length)
            throw new InvalidDataException("Invalid individual roster.");
        for(int i=0;i<Roster.Length;i++){
            var f=Roster[i];Guid id;if(!Guid.TryParse(f.Id,out id)||f.Name!="F"+(i+1).ToString("00"))throw new InvalidDataException("Invalid individual identity.");
            foreach(var c in new[]{f.Appetitive,f.Arousal}){c.Active.Check();if(c.Pending!=null)c.Pending.Check();}
        }
    }
}
}
