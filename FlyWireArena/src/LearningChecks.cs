using System;
using System.IO;
using System.Linq;
namespace FlyWireArena {
internal static class LearningChecks {
    static void Require(bool test,string name){if(!test)throw new Exception("Task learning: "+name);}
    static bool Same(double a,double b){return Math.Abs(a-b)<1e-9;}
    static string Pack(object o){return Files.Json().Serialize(o);}
    public static void Run(Graph g){
        var c=CityChecks.Defaults();c.Map=ArenaMap.Trenches;c.Seed=784;
        var w=new World(g,c);var a=w.Book.Flies[0];var b=w.Book.Flies[1];
        var f=w.Bodies[0];f.Flight=FlightState.Grounded;f.Action="Take point";f.Speed=1;w.Frame=25;
        w.ObjectiveDecision(0);Require(a.DecisionCount==0,"silent neural input masks choices");
        w.Brains[0].Signal[0]=.35;w.ObjectiveDecision(0);Require(a.DecisionCount==1&&a.Trace[0]!=0,"neural signal accepted");
        double prior=a.Policy.Probability(w.Brains[0].Signal,0);
        a.Add(4,a.Trace);a.Commit();Require(a.Policy.Probability(w.Brains[0].Signal,0)!=prior&&b.Policy.Weights.All(v=>v==0),"independent learned probability");
        w.Book.Flies[6].Trace[4]=1;w.Book.Flies[7].Trace[4]=-1;
        var one=w.Origin(6,1);var two=w.Origin(7,2);
        w.CreditDamage(0,one,75);w.CreditDamage(0,one,75);w.CreditDamage(0,two,25);w.CreditDamage(0,w.Origin(1,9),30);
        w.KnockOut(0);w.PayKnockout(0);
        Require(Same(w.Book.Flies[6].Combat,.75)&&Same(w.Book.Flies[7].Combat,.25)&&a.Penalty==-1,"single capped shared payout");
        var before=Pack(w.Book);w.QueueControl(w.Roster[3].Id,SignalTarget.Appetitive,Adjustment.Make(InterventionMode.Persistent,.8,0));Require(before==Pack(w.Book),"manual controls cannot pay rewards");
        w.Bodies[6].X=w.Bodies[6].Y=0;w.Bodies[6].Z=Trench.Height(0);
        w.ResolveControl(new double[12]);
        double unit=2*c.PointsPerSecond*World.Dt/c.TargetScore;
        Require(w.Book.Flies.Take(6).All(v=>Same(v.Objective,-unit))&&Same(w.Book.Flies[6].Objective,unit+c.HoldReward*World.Dt)&&w.Book.Flies.Skip(7).All(v=>Same(v.Objective,unit)),"holder bonus and team payments");
        var oldOrigin=w.Origin(6,100);w.KnockOut(6);w.Frame=w.Bodies[6].ReturnFrame;w.AdvanceRespawns();
        Require(w.Bodies[6].Respawns==1&&oldOrigin.Life==0,"projectile origin life");
        w.Book.Flies[6].Trace[4]=10;double oldGradient=w.Book.Flies[6].Gradient[4];
        w.CreditDamage(1,oldOrigin,100);w.KnockOut(1);
        Require(Same(w.Book.Flies[6].Gradient[4]-oldGradient,oldOrigin.Trace[4]),"old life uses original decision trace");
        w.LearningEnabled(false);Require(w.Book.Flies.All(x=>x.Gradient.All(v=>v==0)&&x.Trace.All(v=>v==0)),"discard uncommitted training");
        string weights=Pack(w.Book.Flies.Select(x=>x.Policy.Weights)),gains=Pack(w.Brains.Select(x=>x.Gain));
        for(int n=0;n<5;n++)w.Step();
        Require(weights==Pack(w.Book.Flies.Select(x=>x.Policy.Weights))&&gains==Pack(w.Brains.Select(x=>x.Gain)),"evaluation freezes both readouts");
        w.LearningEnabled(true);w.CreditDamage(2,oldOrigin,100);w.KnockOut(2);
        Require(w.Book.Flies[6].Gradient.All(v=>v==0),"disabled rollout cannot cross enable boundary");
        var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".fwa");
        try{
            w.Save(path);var copy=World.Load(g,path);before=Pack(copy.Book);copy.PayKnockout(2);Require(before==Pack(copy.Book),"reload cannot repay a life");
            copy.Step();w.Step();Require(Pack(w.Book)==Pack(copy.Book)&&Pack(w.Bodies)==Pack(copy.Bodies),"full replay parity");
            var policy=PolicyFile.From(w);int rounds=w.Bodies[0].RifleLoaded,life=w.Bodies[0].Respawns;
            string ledger=Pack(w.Book.Events),manual=Pack(w.Roster);double budget=w.Book.Flies[6].Combat;
            policy.Apply(w,false);Require(ledger==Pack(w.Book.Events)&&manual==Pack(w.Roster)&&budget==w.Book.Flies[6].Combat&&rounds==w.Bodies[0].RifleLoaded&&life==w.Bodies[0].Respawns,"policy import leaves active world and budgets intact");
        }finally{if(File.Exists(path))File.Delete(path);}
        var budgetWorld=new World(g,c);for(int j=0;j<5;j++){
            budgetWorld.CreditDamage(6,budgetWorld.Origin(0,j),90);budgetWorld.KnockOut(6);
            budgetWorld.Frame=budgetWorld.Bodies[6].ReturnFrame;budgetWorld.AdvanceRespawns();
        }
        Require(budgetWorld.Book.Flies[0].Combat==3&&budgetWorld.Book.Flies[6].Penalty==-3&&budgetWorld.Book.Flies[0].RawCombat==5,"separate match caps");
        budgetWorld.Control.TicksA=100;budgetWorld.Frame=c.CitySeconds*50;budgetWorld.ResolveControl(new double[12]);var settled=Pack(budgetWorld.Book);
        budgetWorld.ResolveControl(new double[12]);Require(settled==Pack(budgetWorld.Book)&&budgetWorld.Book.Flies[0].Terminal==10&&budgetWorld.Book.Flies[11].Terminal==-10,"terminal once");
        using(var session=new Session(g,c)){session.PauseAtBoundary();var x=Pack(session.World.Book);System.Threading.Thread.Sleep(50);Require(x==Pack(session.World.Book),"pause freezes ledger and trainer");}
        Files.JsonFile(Files.PathOf("validation/learning-checks.json"),new{passed=true,neural_silence_mask=true,probability_before=prior,
            probability_after=a.Policy.Probability(new[]{.35,0,0,0,0,0},0),duplicate_credit=true,old_life_attribution=true,team_vector=true,
            budget_caps=true,terminal_once=true,frozen_evaluation=true,checkpoint_replay=true,policy_import=true,manual_separation=true,pause=true});
    }
}

}
