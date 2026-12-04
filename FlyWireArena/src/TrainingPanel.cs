using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace FlyWireArena {
internal sealed partial class Desk {
    readonly Panel trainingPane=new Panel();
    Label batchInfo,comparison,progress;
    Button toggleLearn,startBatch,stopBatch,resumeBatch,evaluate,trainEntry;
    Label matchLength;NumericUpDown count,seconds;CheckBox fast;
    TrainingRun training;bool batchRunning,pendingApply,wasPaused,trainingReady;
    string progressFolder;int batchTarget;
    string comparisonFile;
    CurriculumComparison shortResult;
    internal string TrainingHome=Files.PathOf("experiments");
    internal TrainingRun ActiveTraining{get{return training;}}
    Label TrainingLabel(string text,int y,int h,bool title=false){
        var l=new Label{Text=text,Font=Ink.Font(title?15:10,title),ForeColor=title?Ink.Text:Ink.Muted};
        l.SetBounds(16,y,345,h);trainingPane.Controls.Add(l);return l;
    }
    Button TrainingButton(string text,int x,int y,int w,Action action){
        var b=MakeButton(text,action);b.SetBounds(x,y,w,35);trainingPane.Controls.Add(b);return b;
    }
    NumericUpDown Number(int x,int y,int w,int value,int max){
        var n=new NumericUpDown{Minimum=1,Maximum=max,Value=value};n.SetBounds(x,y,w,30);trainingPane.Controls.Add(n);return n;
    }
    internal bool TrainingScreen{get{return openDrawer==3;}}
    void BuildTraining(){
        trainingPane.SetBounds(0,0,368,666);trainingPane.BackColor=Ink.Paper;drawer.Controls.Add(trainingPane);
        TrainingLabel("Training",10,34,true);
        toggleLearn=TrainingButton("Learning on",16,51,161,()=>session.SetLearning(!session.Latest.Config.Learning));
        progress=TrainingLabel("",96,49);
        TrainingLabel("Matches",148,24);matchLength=TrainingLabel("Seconds per match",148,24);matchLength.Left=157;matchLength.Width=185;
        count=Number(16,174,112,3,100);seconds=Number(157,174,166,Math.Max(1,Math.Min(3600,session.Latest.Config.CitySeconds)),3600);
        fast=new CheckBox{Text="Fast training · skip drawing",Checked=true,AutoSize=true,Location=new Point(16,209),ForeColor=Ink.Text};trainingPane.Controls.Add(fast);
        startBatch=TrainingButton("Train multiple matches",16,245,212,StartTraining);
        stopBatch=TrainingButton("Stop training",232,245,125,()=>{if(training!=null)training.Stop=true;});
        resumeBatch=TrainingButton("Resume batch",16,288,156,ResumeTraining);
        TrainingButton("Open saved batch",178,288,179,()=>FileAction("json",true,p=>{if(Path.GetFileName(p)!="batch.json")throw new InvalidDataException("Choose the batch.json file.");OpenBatch(Path.GetDirectoryName(p));}));
        batchInfo=TrainingLabel("",334,50);
        TrainingLabel("Fixed-baseline comparison",389,32,true);
        comparison=TrainingLabel("Not evaluated yet",430,90);
        evaluate=TrainingButton("Evaluate saved batch",16,522,224,EvaluateTraining);
        TrainingButton("Save training",16,576,154,()=>FileAction("fwpolicy",false,p=>session.PolicyFileIO(p,false)));
        TrainingButton("Load training",178,576,156,()=>FileAction("fwpolicy",true,p=>{if(session.SamePolicyRoster(p)||MessageBox.Show(this,"These are different individuals. Transfer their weights by fly number into the current roster?","Load training",MessageBoxButtons.YesNo)==DialogResult.Yes)session.PolicyFileIO(p,true);}));
        TrainingLabel("Policy files carry all flies’ learned weights.",620,36);trainingReady=true;
    }
    internal void OpenBatch(string folder){
        if(training!=null&&training.Busy)throw new InvalidOperationException("Stop the current job first.");
        var state=Files.Read<BatchState>(Path.Combine(folder,"batch.json"));
        if(state.Requested<1||state.Seconds<1||state.Completed>state.Requested)throw new InvalidDataException("Invalid batch");
        training=new TrainingRun(session.Graph,folder){Completed=state.Completed,Status=state.Partial?"Stopped · ready to resume":"Saved batch"};
        string curriculumPath=training.FileAt("curriculum.json");
        if(File.Exists(curriculumPath)){
            var stage=Files.Read<CurriculumState>(curriculumPath);
            training.Status=string.Format("{0}\n{1}/24 episodes · {2} samples",stage.Stage,stage.Next,stage.Samples);
        }
        var path=training.FileAt("evaluation.json");if(File.Exists(path)){var result=Files.Read<Evaluation>(path);if(result.PolicyHash==Files.Hash(training.CommittedPolicy()))training.Result=result;}
        batchTarget=state.Requested;count.Value=state.Requested;seconds.Value=state.Seconds;fast.Checked=state.Fast;progressFolder=folder;
        RefreshTraining();
    }
    void BeginJob(bool apply){
        wasPaused=session.Paused;session.PauseAtBoundary();batchRunning=true;pendingApply=apply;
        if(apply)training.Start();else training.Evaluate();
        RefreshTraining();
    }
    void StartTraining(){
        if(!session.Latest.Config.Learning)throw new InvalidOperationException("Turn learning on to train a batch.");
        bool paused=session.Paused;session.PauseAtBoundary();
        try{
            var job=new TrainingRun(session.Graph,Path.Combine(TrainingHome,Path.GetFileName(TrainingRun.NewFolder())));
            session.PrepareBatch(job,(int)count.Value,(int)seconds.Value,fast.Checked,Arena.Selected,Arena.Follow);
            batchTarget=(int)count.Value;training=job;progressFolder=job.Folder;RememberFolder();BeginJob(true);wasPaused=paused;
        }catch{session.Paused=paused;throw;}
    }
    void ResumeTraining(){
        if(training==null||training.Busy)return;
        session.Checkpoint(training.FileAt("watched-"+Guid.NewGuid().ToString("N")+".fwa"),false,Arena.Selected,Arena.Follow);
        BeginJob(true);
    }
    void EvaluateTraining(){if(training!=null)BeginJob(false);}
    void RefreshTraining(){
        if(!trainingReady)return;
        if(batchRunning&&!training.Busy){
            batchRunning=false;
            if(pendingApply&&training.Failure==null&&session.Latest.Round==null){
                try{
                    var path=training.CommittedPolicy();if(session.SamePolicyRoster(path)){session.PolicyFileIO(path,true);session.SaveActive();}
                    else training.Status="Saved in batch · different watched roster";
                }
                catch(Exception e){training.Status=e.Message;}
            }
            pendingApply=false;session.Paused=wasPaused;
        }
        bool busy=training!=null&&training.Busy;
        bool control=session.Latest.Config.Mode==ArenaMode.CityControlPoint||session.Latest.Round!=null;
        if(openDrawer!=3)return;
        toggleLearn.Text=session.Latest.Config.Learning?"Learning on":"Learning off";toggleLearn.Enabled=!busy;
        startBatch.Text=session.Latest.Round==null?"Train multiple matches":"Train Bomb Defusal";
        startBatch.Enabled=control&&!busy&&session.Latest.Config.Learning;stopBatch.Enabled=busy;
        evaluate.Enabled=!busy&&training!=null&&training.Completed>0;
        resumeBatch.Enabled=!busy&&training!=null&&training.Completed<batchTarget&&session.Latest.Config.Learning;
        count.Enabled=fast.Enabled=!busy;seconds.Enabled=!busy&&session.Latest.Round==null;seconds.Visible=session.Latest.Round==null;matchLength.Text=seconds.Visible?"Seconds per match":"Uses round timers";
        progress.Text=control?"Completed training matches   "+(training==null?0:training.Completed):"Choose a six-versus-six control-point map.";
        batchInfo.Text=training==null?"Ready":training.Status;
        string shortPath=training==null||session.Latest.Round==null?null:training.FileAt("comparison-summary.json");
        if(shortPath!=comparisonFile){comparisonFile=shortPath;shortResult=null;}
        if(shortResult==null&&shortPath!=null&&!busy&&File.Exists(shortPath))shortResult=Files.Read<CurriculumComparison>(shortPath);
        if(training!=null&&training.Result!=null)comparison.Text="Before   "+Evaluation.Summary(training.Result.Before)+"\nAfter       "+Evaluation.Summary(training.Result.After);
        else if(shortResult!=null)comparison.Text=string.Format("{0} improved · {1} tied · {2} worsened\n{3}",
            shortResult.Better,shortResult.Unchanged,shortResult.Worse,shortResult.ReadyForFull?"Passed the shortened matches":"Provisional policy · gate missed");
        else comparison.Text="Not evaluated yet";
        foreach(Control c in trainingPane.Controls)if(c.Text=="Load training"||c.Text=="Open saved batch"||c.Text=="Save training")c.Enabled=!busy;
    }
    internal void RestoreBatch(){
        if(!File.Exists(Files.PathOf("experiments/last-training.txt")))return;
        var folder=File.ReadAllText(Files.PathOf("experiments/last-training.txt"));
        if(File.Exists(Path.Combine(folder,"batch.json")))OpenBatch(folder);
    }
    void RememberFolder(){
        if(session.Persist&&progressFolder!=null)Files.Atomic(Files.PathOf("experiments/last-training.txt"),f=>{
            var bytes=System.Text.Encoding.UTF8.GetBytes(progressFolder);f.Write(bytes,0,bytes.Length);
        });
    }
    void EndTraining(){
        if(training!=null){training.Close();RefreshTraining();}
        RememberFolder();
    }
}
}
