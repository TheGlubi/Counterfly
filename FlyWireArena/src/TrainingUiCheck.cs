using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace FlyWireArena {
internal sealed partial class Desk {
    int probeStep;readonly Stopwatch probeClock=new Stopwatch();long probeFrames;
    string probeBatch;int frozenFrame;bool resultsOnly;
    internal void TestTrainingUi(bool results){
        resultsOnly=results;OnCycle=CycleTrainingCheck;
    }
    void TrainingScreenshot(string name){
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        PerformLayout();RefreshChrome();
        using(var image=new Bitmap(ClientSize.Width,ClientSize.Height)){
            Controls[0].DrawToBitmap(image,new Rectangle(Point.Empty,ClientSize));
            image.Save(Files.PathOf("validation/"+name+".png"));
        }
    }
    void CycleTrainingCheck(Desk form){
        try{
            if(probeStep==0){
                probeStep=1;session.PauseAtBoundary();var c=CityChecks.Defaults();c.Map=ArenaMap.Trenches;c.Seed=784;session.Reset(c,false,true,true);
                Text="FlyWire Arena · Training check";ClientSize=new Size(1324,750);Arena.Home();Arena.Recenter();
                if(resultsOnly){
                    var folder=File.ReadAllText(Files.PathOf("validation/training-study-path.txt"));OpenBatch(folder);
                    trainEntry.PerformClick();TrainingScreenshot("training-results");Close();return;
                }
                TrainingHome=Files.PathOf("validation/training-ui-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(TrainingHome);
                Arena.Timing.Start();probeFrames=Arena.Paints;probeClock.Start();session.Paused=false;return;
            }
            if(probeStep==1){
                if(session.Latest.Time<12)return;session.PauseAtBoundary();probeClock.Stop();
                var s=session.Latest;
                Files.JsonFile(Files.PathOf("validation/learning-watched.json"),new{sim=s.Time,wall=probeClock.Elapsed.TotalSeconds,achieved=s.Time/probeClock.Elapsed.TotalSeconds,
                    fps=(Arena.Paints-probeFrames)/probeClock.Elapsed.TotalSeconds,times=Arena.Timing.Report(),renderer=Arena.RenderQuality,flies=s.Bodies.Length,seed=s.Config.Seed,
                    flights=s.Bodies.Sum(b=>b.Takeoffs),shots=s.Bodies.Sum(b=>b.RifleShots+b.RpgShots),objective_choices=s.TaskAdvance.Sum()+s.TaskWait.Sum()+s.TaskContinue.Sum()+s.TaskDescend.Sum()});
                trainEntry.PerformClick();toggleLearn.PerformClick();if(session.Latest.Config.Learning)throw new Exception("Learning toggle off");
                toggleLearn.PerformClick();count.Value=2;seconds.Value=4;TrainingScreenshot("training-panel");
                frozenFrame=session.Latest.Frame;startBatch.PerformClick();probeBatch=training.Folder;probeClock.Restart();probeStep++;return;
            }
            if(probeStep==2){
                if(probeClock.ElapsedMilliseconds<600)return;stopBatch.PerformClick();probeStep++;return;
            }
            if(probeStep==3){
                if(training.Busy||batchRunning)return;
                var state=Files.Read<BatchState>(training.FileAt("batch.json"));
                if(!state.Partial||!File.Exists(training.FileAt(state.ResumeFile))||session.Latest.Frame!=frozenFrame)throw new Exception("Stop did not preserve both sessions");
                resumeBatch.PerformClick();probeStep++;return;
            }
            if(probeStep==4){
                if(training.Busy||batchRunning)return;
                if(training.Completed!=2||session.Latest.Frame!=frozenFrame||session.World.Book.Flies.Any(f=>f.Policy.Episodes<2))throw new Exception("Repeated training was not imported");
                string file=training.FileAt("ui-roundtrip.fwpolicy");session.PolicyFileIO(file,false);
                string ledger=Files.Json().Serialize(session.World.Book.Events);int ammo=session.Latest.Bodies[0].RifleLoaded;
                session.PolicyFileIO(file,true);
                if(ledger!=Files.Json().Serialize(session.World.Book.Events)||ammo!=session.Latest.Bodies[0].RifleLoaded)throw new Exception("Policy load changed the world");
                Size=new Size(920,620);PerformLayout();TrainingScreenshot("training-small");
                ClientSize=new Size(1324,750);SetDrawer(0);ShowFlyControls();SetDrawer(2);SetDrawer(0);
                Files.JsonFile(Files.PathOf("validation/training-ui.json"),new{batch=probeBatch,stopped_and_resumed=true,training_matches=2,watch_preserved=true,policy_roundtrip=true,small_window=true});
                Close();
            }
        }catch(Exception e){File.WriteAllText(Files.PathOf("validation/training-ui-error.txt"),e.ToString());Environment.ExitCode=1;Close();}
    }
}
}
