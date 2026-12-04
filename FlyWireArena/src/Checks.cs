using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;

namespace FlyWireArena {
internal static class Checks {
    static Dictionary<string,object> report;
    static void Require(bool ok,string msg){if(!ok)throw new Exception("Check failed: "+msg);}
    static string Serial(Brain b){using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
        b.Save(w);ms.Position=0;using(var h=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(h.ComputeHash(ms));}}
    public static void Run(Graph g) {
        report=new Dictionary<string,object>();
        long total=0;for(int i=0;i<g.N;i++) {
            int prior=-1;
            for(int e=g.Offset[i];e<g.Offset[i+1];e++){
                Require(g.Post[e]>prior&&g.Post[e]<g.N&&g.Count[e]>0&&Math.Abs(g.Signed[e])<=g.Count[e],"directed CSR");
                total+=g.Count[e];prior=g.Post[e];
            }
        }
        Require(total==g.Anatomy && g.Id.Distinct().Count()==g.N,"counts and ID uniqueness");
        report["data"]=new{g.N,g.E,total,g.Hash};
        Trace(g);
        var cue=new[]{.75,.12,.4,.02,.7,.0};var enabled=new Brain(g,144);var cut=new Brain(g,144){Disconnect=true};
        var untouched=new Brain(g,312);string before=Serial(untouched);
        var direct=new HashSet<int>();foreach(int i in g.Drive.SelectMany(p=>p)){direct.Add(i);for(int e=g.Offset[i];e<g.Offset[i+1];e++)direct.Add(g.Post[e]);}
        for(int i=0;i<240;i++){enabled.Step(cue);cut.Step(cue);}
        int beyond=Enumerable.Range(0,g.N).Count(i=>!direct.Contains(i)&&Math.Abs(enabled.Voltage(i))>.0001);
        Require(enabled.Signal.Sum()>.02&&cut.Signal.Sum()==0&&beyond>0,"imported synaptic transmission and polysynaptic spread");
        var body=new Body();World.Decode(body,enabled,new Settings(),0);double normal=body.Speed;
        var steering=new Body{NextDecision=100};World.Decode(steering,enabled,new Settings(),0);
        double intactTurn=steering.Angle,oldLeft=enabled.Signal[0];enabled.Signal[0]=0;
        steering=new Body{NextDecision=100};World.Decode(steering,enabled,new Settings(),0);
        Require(Math.Abs(steering.Angle-intactTurn)>.0001,"clamping left odor readout changes turn");
        enabled.Signal[0]=oldLeft;
        Array.Clear(enabled.Signal,0,6);World.Decode(body,enabled,new Settings(),1);Require(normal!=0&&body.Speed==0,"readout clamp stops movement");
        report["causality"]=new{intact_turn_rad=intactTurn,odor_left_clamped_turn_rad=steering.Angle,intact_speed_mm_s=normal,clamped_speed_mm_s=body.Speed,disconnected_readout_sum=cut.Signal.Sum(),active_cells_beyond_direct_targets=beyond};
        var trials=new List<object>();const int seeds=8;
        for(uint seed=1;seed<=seeds;seed++){
            var learning=new Brain(g,seed);var frozen=new Brain(g,seed);
            for(int f=0;f<36;f++){
                for(int t=0;t<20;t++){learning.Step(cue);frozen.Step(cue);}
                learning.Learn(0,f%5==0?.8:0,true,.3);frozen.Learn(0,f%5==0?.8:0,false,.3);
            }
            // Same later cue, with no outcome. Compare decoder probability and sampled actions.
            for(int t=0;t<100;t++){learning.Step(cue);frozen.Step(cue);}
            double trained=World.Approach(learning.Signal,learning.Gain,new Settings()),control=World.Approach(frozen.Signal,frozen.Gain,new Settings());
            Require(learning.Signal.SequenceEqual(frozen.Signal)&&control-trained>.05&&frozen.Gain.All(v=>v==0)&&learning.Gain.All(v=>Math.Abs(v)<=1),"matched conditioning");
            int withdrawLearned=0,withdrawFrozen=0;
            for(int f=0;f<200;f++){learning.Rng=frozen.Rng=(uint)(47+(f+1)*7039);
                var a=new Body();var b=new Body();World.Decode(a,learning,new Settings(),0);World.Decode(b,frozen,new Settings(),0);
                if(a.Action=="Withdraw")withdrawLearned++;if(b.Action=="Withdraw")withdrawFrozen++;
            }
            Require(withdrawLearned>withdrawFrozen,"sampled later withdrawal");
            trials.Add(new{seed,trained,control,withdrawLearned,withdrawFrozen,probes=200});
        }
        report["learning_paired_seeds"]=trials;
        var pair=new World(g,new Settings{Flies=2});string other=Serial(pair.Brains[1]);
        for(int t=0;t<120;t++)pair.Brains[0].Step(cue);pair.Brains[0].Learn(0,1,true,.3);
        Require(other==Serial(pair.Brains[1])&&before==Serial(untouched)&&object.ReferenceEquals(pair.Brains[0].Graph,pair.Brains[1].Graph),"private state");
        report["independence"]="All serialized private state of unstimulated second fly unchanged.";
        string temp=Path.Combine(Path.GetTempPath(),"fwa-test-"+Guid.NewGuid().ToString("N")+".fwa");
        try {
            for(int k=0;k<12;k++)pair.Step();pair.Save(temp);var loaded=World.Load(g,temp);
            for(int k=0;k<15;k++){pair.Step();loaded.Step();}
            Require(Files.Json().Serialize(pair.Bodies)==Files.Json().Serialize(loaded.Bodies)&&
                pair.Brains.Select(Serial).SequenceEqual(loaded.Brains.Select(Serial)),"checkpoint replay");
        }finally{if(File.Exists(temp))File.Delete(temp);}
        report["checkpoint"]="Exact bodies, weights, RNG and brain state after 15 further world steps.";
        Files.JsonFile(Files.PathOf("validation/checks.json"),report);
    }
    static void Trace(Graph g) {
        var pos=new Dictionary<int,int>();var neg=new Dictionary<int,int>();int target=-1,ex=-1,inh=-1;
        for(int i=0;i<g.N&&target<0;i++){
            bool weak=true;for(int e=g.Offset[i];e<g.Offset[i+1];e++)if(Math.Abs(g.Signed[e])>70)weak=false;
            if(!weak)continue;
            for(int e=g.Offset[i];e<g.Offset[i+1];e++){
                int j=g.Post[e];int w=g.Signed[e];if(i==j || Math.Abs(w)<12 ||Math.Abs(w)>65)continue;
                if(w>0)pos[j]=i;else neg[j]=i;
                if(pos.ContainsKey(j)&&neg.ContainsKey(j)){target=j;ex=pos[j];inh=neg[j];break;}
            }
        }
        Require(target>=0,"find target with excitatory and inhibitory inputs");
        var brain=new Brain(g,7);var samples=new List<double>();
        for(int t=0;t<=90;t++){
            if(t==5){brain.Pulse(ex);brain.Pulse(ex);Require(brain.TotalSpikes==1,"refractory blocks immediate repeat");}
            if(t==40)brain.Pulse(inh);
            samples.Add(brain.Voltage(target));if(t<90)brain.Step(null);
        }
        Require(samples[7]==0 && samples[8]>0 && samples[55]<0 && samples.All(v=>!double.IsInfinity(v)&&!double.IsNaN(v)),"delay / sign / finite");
        Files.JsonFile(Files.PathOf("validation/native-trace.json"),new{pre_exc=ex,pre_inh=inh,target,root_ids=new[]{g.Id[ex].ToString(),g.Id[inh].ToString(),g.Id[target].ToString()},offset_mv=samples,spikes=brain.TotalSpikes,step_ms=1});
        report["neural"]=new{excitatory_peak_mv=samples.Max(),inhibitory_min_mv=samples.Min(),first_positive_ms=samples.FindIndex(v=>v>0),brain.TotalSpikes};
    }
}
internal sealed class GuiProbe {
    readonly Session session;readonly Stopwatch clock=Stopwatch.StartNew();long startPaint;double startTime;int stage;
    readonly List<object> modes=new List<object>();
    readonly string output;
    public GuiProbe(Session s,string folder="validation/"){session=s;output=folder;Directory.CreateDirectory(Files.PathOf(output));}
    public void Cycle(Desk f) {
        try{
            var s=session.Latest;
            if(stage==0){session.Paused=true;session.StepOnce();int frame=session.Latest.Frame;session.StepOnce();
                if(session.Latest.Frame!=frame+1)throw new Exception("Pause/step check failed");
                session.Reset(new Settings(),false);f.Arena.Home();session.SpeedPercent=400;startPaint=f.Arena.Paints;startTime=clock.Elapsed.TotalSeconds;stage=1;session.Paused=false;return;}
            if(stage==1 && s.Time<8)return;
            if(stage==2 && s.Result=="")return;
            session.PauseAtBoundary();s=session.Latest;session.Video.Sample();
            double wall=clock.Elapsed.TotalSeconds-startTime;
            string name=s.Config.Mode.ToString().ToLowerInvariant();
            using(var bitmap=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){f.Controls[0].DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.ClientSize));bitmap.Save(Files.PathOf(output+name+".png"));}
            session.Export(Files.PathOf(output+name));
            modes.Add(new{mode=name,participants=s.Bodies.Length,sim_seconds=s.Time,wall_seconds=wall,ratio=s.Time/wall,
                rendered_frames=f.Arena.Paints-startPaint,mean_render_fps=(f.Arena.Paints-startPaint)/wall,requested_speed=session.SpeedPercent/100.0,gpu_local_peak_bytes=session.Video.LocalPeak,gpu_nonlocal_peak_bytes=session.Video.NonLocalPeak,gpu_sample_count=session.Video.Samples,peak_ram_bytes=Process.GetCurrentProcess().PeakWorkingSet64,
                result=s.Result,hits=s.Bodies.Sum(b=>b.Hits),sampled_active=s.Bodies.Count(b=>!b.Out),total_distance_mm=s.Bodies.Sum(b=>b.Distance)});
            if(stage==1){session.Reset(new Settings{Mode=ArenaMode.Combat,DurationSeconds=8},true);stage=2;startTime=clock.Elapsed.TotalSeconds;startPaint=f.Arena.Paints;session.Paused=false;}
            else{Files.JsonFile(Files.PathOf(output+"gui-performance.json"),modes);f.Close();}
        }catch(Exception e){File.WriteAllText(Files.PathOf(output+"gui-error.txt"),e.ToString());f.Close();Environment.ExitCode=1;}
    }
}
}
