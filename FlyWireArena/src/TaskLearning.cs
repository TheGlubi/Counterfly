using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace FlyWireArena {
public sealed partial class Settings {
    [Category("Learning rewards")] public double LocalPlasticityScale {get;set;}
    [Category("Learning rewards")] public double KnockoutCredit {get;set;}
    [Category("Learning rewards")] public double KnockoutCost {get;set;}
    [Category("Learning rewards")] public double ScoreRewardScale {get;set;}
    [Category("Learning rewards")] public double MatchReward {get;set;}
    [Category("Learning rewards")] public double PositiveBudget {get;set;}
    [Category("Learning rewards")] public double PenaltyBudget {get;set;}
}
public sealed class ObjectivePolicy {
    public double[] Weights=new double[12];
    public uint RandomState=1;
    public int Episodes;
    public long Updates;
    public double LastChange;
    internal ObjectivePolicy Copy(){var p=(ObjectivePolicy)MemberwiseClone();p.Weights=(double[])Weights.Clone();return p;}
    internal double Draw(){uint x=RandomState;x^=x<<13;x^=x>>17;x^=x<<5;RandomState=x;return (x+.5)/4294967296.0;}
    internal double Probability(double[] signal,int offset){
        double logit=offset==0?1.1:-.25;
        for(int j=0;j<6;j++)logit+=Weights[offset+j]*World.Clamp(signal[j]*3);
        return 1/(1+Math.Exp(-logit));
    }
    internal void Check(){
        if(Weights==null||Weights.Length!=12||Weights.Any(v=>!(v>=-2&&v<=2))||RandomState==0||Episodes<0||Updates<0||!(LastChange>=0&&LastChange<=1))throw new InvalidDataException("Invalid objective readout");
    }
}
public sealed class LearnerEpisode {
    public ObjectivePolicy Policy=new ObjectivePolicy();
    public double[] Trace=new double[12],Gradient=new double[12];
    public double Combat,Penalty,Objective,Terminal,RawCombat,RawPenalty;
    public int NextDecision=20,Action,Generation,DecisionCount,Advance,Wait,Descend,Continue,Occupied;
    public int LastKnockoutLife=-1;
    public bool Waiting;
    // Pairs contain the stable decision number and a packed frame/choice.
    public List<int> Decisions=new List<int>();
    internal void Discard(){
        Array.Clear(Trace,0,12);Array.Clear(Gradient,0,12);Generation++;Waiting=false;
    }
    internal void Add(double r,double[] trace){
        if(trace==null||r==0)return;
        for(int j=0;j<12;j++)Gradient[j]+=r*trace[j];
    }
    internal void Commit(){
        double change=0;
        for(int j=0;j<12;j++){
            double old=Policy.Weights[j];
            Policy.Weights[j]=World.Clamp(old+World.Clamp(.025*Gradient[j],-.18,.18),-2,2);
            change=Math.Max(change,Math.Abs(Policy.Weights[j]-old));
        }
        Policy.LastChange=change;if(change>0)Policy.Updates++;Policy.Episodes++;Discard();
    }
}
public sealed class ActionCredit {
    public int Fly,Life,Action,Generation,Shot;
    public double Effective;
    public double[] Trace;
}
public sealed class RewardRecord {
    public int Holders;
    public double RewardPerHolder;
    public string Kind;
    public int Frame,Last,Fly,Life,Source,SourceLife,Action,Shot;
    public double Raw,Applied,EffectiveDamage,Remaining;
}
public sealed class EpisodeBook {
    public LearnerEpisode[] Flies;
    public List<ActionCredit>[] Contributions;
    public List<RewardRecord> Events=new List<RewardRecord>();
    public int LastScoreFrame=-1,ResolvedFrame=-1;
    public bool Settled,Manual;
    public string Version;
}
internal sealed partial class World {
    internal const string PriorPolicy="objective-bernoulli-v1 / control-point-v1 / flight-v1";
    internal const string PolicyVersion=PriorPolicy+" / pickups-v1";
    internal static bool CompatiblePolicy(string version){return version==PolicyVersion||version==PriorPolicy;}
    public EpisodeBook Book;
    static readonly double Discount=Math.Exp(-Dt/12);
    void InitBook(){
        Book=new EpisodeBook{Version=PolicyVersion,Flies=new LearnerEpisode[Bodies.Length],Contributions=new List<ActionCredit>[Bodies.Length]};
        for(int i=0;i<Bodies.Length;i++){
            var f=Book.Flies[i]=new LearnerEpisode();
            f.Policy.RandomState=unchecked((uint)Config.Seed*2654435761u+1+(uint)i*2246822519u)|1u;
            Book.Contributions[i]=new List<ActionCredit>();
        }
    }
    internal void ObjectiveDecision(int i){
        var b=Bodies[i];var f=Book.Flies[i];var s=Brains[i].Signal;
        bool ground=b.Flight==FlightState.Grounded&&b.Action=="Take point"&&b.Speed>0&&!InCapture(b);
        bool air=b.Flight==FlightState.Airborne&&b.X*b.X+b.Y*b.Y<City.PointRadius*City.PointRadius;
        if(!ground)f.Waiting=false;
        if(Frame>=f.NextDecision&&(ground||air)&&s.Sum()>.04){
            int offset=ground?0:6;double p=f.Policy.Probability(s,offset);bool yes=f.Policy.Draw()<p;
            f.Action++;f.DecisionCount++;if(Config.Learning){f.Decisions.Add(f.Action);f.Decisions.Add(Frame*4+(ground?(yes?0:1):(yes?2:3)));}f.Waiting=ground&&!yes;f.NextDecision=Frame+25;
            if(ground){if(yes)f.Advance++;else f.Wait++;}
            else if(yes){b.Flight=FlightState.Landing;f.Descend++;}else f.Continue++;
            if(Config.Learning)for(int j=0;j<6;j++)f.Trace[offset+j]+=((yes?1:0)-p)*Clamp(s[j]*3);
        }
        if(ground&&f.Waiting)b.Speed=0;
    }
    internal void LearningEnabled(bool enabled){
        if(Config.Learning==enabled)return;
        foreach(var f in Book.Flies)f.Discard();
        foreach(var brain in Brains)Array.Clear(brain.Eligibility,0,6);
        if(IsCounter)foreach(var f in Round.Flies)Array.Clear(f.Trace,0,6);
        Config.Learning=enabled;
    }
    internal ActionCredit Origin(int i,int shot){
        var f=Book.Flies[i];
        return new ActionCredit{Fly=i,Life=Bodies[i].Respawns,Action=f.Action,Shot=shot,Generation=f.Generation,
            Trace=Config.Learning?(double[])f.Trace.Clone():null};
    }
    internal void CreditDamage(int target,ActionCredit origin,double effective){
        if(!IsControl||origin==null||effective<=0||Bodies[target].Out||Bodies[origin.Fly].Team==Bodies[target].Team)return;
        var list=Book.Contributions[target];
        if(list.Any(a=>a.Fly==origin.Fly&&a.Shot==origin.Shot&&a.Life==origin.Life))return;
        list.Add(new ActionCredit{Fly=origin.Fly,Life=origin.Life,Action=origin.Action,Shot=origin.Shot,Generation=origin.Generation,Trace=origin.Trace,Effective=effective});
    }
    internal void PayKnockout(int i){
        var b=Bodies[i];var victim=Book.Flies[i];if(!IsControl||victim.LastKnockoutLife==b.Respawns)return;
        victim.LastKnockoutLife=b.Respawns;
        var list=Book.Contributions[i];double total=list.Sum(a=>a.Effective);
        foreach(var sources in list.GroupBy(a=>a.Fly)){
            var f=Book.Flies[sources.Key];double raw=Config.KnockoutCredit*sources.Sum(a=>a.Effective)/total;
            double allowed=Math.Min(raw,Math.Max(0,Config.PositiveBudget-f.Combat));f.Combat+=allowed;f.RawCombat+=raw;
            foreach(var a in sources){
                double portion=Config.KnockoutCredit*a.Effective/total,actual=raw==0?0:allowed*portion/raw;
                if(Config.Learning&&a.Generation==f.Generation)f.Add(actual,a.Trace);
                Book.Events.Add(new RewardRecord{Kind="assist",Frame=Frame,Fly=i,Life=b.Respawns,Source=a.Fly,SourceLife=a.Life,Action=a.Action,Shot=a.Shot,Raw=portion,Applied=actual,EffectiveDamage=a.Effective,Remaining=Math.Max(0,Config.PositiveBudget-f.Combat)});
            }
        }
        list.Clear();
        double penalty=-Math.Min(Config.KnockoutCost,Math.Max(0,Config.PenaltyBudget+victim.Penalty));
        victim.RawPenalty-=Config.KnockoutCost;victim.Penalty+=penalty;if(Config.Learning)victim.Add(penalty,victim.Trace);
        Book.Events.Add(new RewardRecord{Kind="out",Frame=Frame,Fly=i,Life=b.Respawns,Action=victim.Action,Raw=-Config.KnockoutCost,Applied=penalty,Remaining=Math.Max(0,Config.PenaltyBudget+victim.Penalty)});
        victim.Waiting=false;
    }
    void ScoreTick(int owner,int holders,double[] gain){
        if(owner<0||Book.LastScoreFrame==Frame)return;
        Book.LastScoreFrame=Frame;double delta=Config.ScoreRewardScale*Config.PointsPerSecond*Dt/Config.TargetScore;
        double hold=Config.HoldReward*Dt;
        for(int i=0;i<Bodies.Length;i++){
            var f=Book.Flies[i];double r=Bodies[i].Team==owner?delta:-delta;
            if((holders&(1<<i))!=0){gain[i]+=hold;r+=hold;}
            f.Objective+=r;
            if(Config.Learning)f.Add(r,f.Trace);
        }
        // Consecutive score events for one team have exact frame identifiers within the range.
        var last=Book.Events.Count==0?null:Book.Events[Book.Events.Count-1];
        if(last!=null&&last.Kind=="score"&&last.Source==owner&&last.Holders==holders&&last.Last==Frame-1){
            last.Last=Frame;last.Raw+=delta;last.Applied+=delta;last.RewardPerHolder+=hold;
        }else Book.Events.Add(new RewardRecord{Kind="score",Source=owner,Frame=Frame,Last=Frame,Raw=delta,Applied=delta,Holders=holders,RewardPerHolder=hold});
    }
    void Settle(){
        if(Book.Settled)return;Book.Settled=true;int sign=Math.Sign(Control.TicksA-Control.TicksB);
        for(int i=0;i<Bodies.Length;i++){
            var f=Book.Flies[i];f.Terminal=(Bodies[i].Team==0?sign:-sign)*Config.MatchReward;
            if(Config.Learning){f.Add(f.Terminal,f.Trace);f.Commit();}
        }
        Book.Events.Add(new RewardRecord{Kind="finish",Frame=Frame,Raw=sign*Config.MatchReward,Applied=sign*Config.MatchReward});
    }
}
}
