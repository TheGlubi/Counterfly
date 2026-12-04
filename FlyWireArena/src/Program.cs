using System;
using System.IO;
using System.Windows.Forms;

namespace FlyWireArena {
internal static class Program {
    [STAThread] static int Main(string[] args) {
        bool check=args.Length>0 && args[0]!="--city" && args[0]!="--trenches" && args[0]!="--watch" && args[0]!="--counterfly";
        try{
            string config=Files.PathOf("settings.json");
            var settings=Files.Read<Settings>(config);if(Array.IndexOf(args,"--city")>=0||Array.IndexOf(args,"--city-gui-check")>=0){settings.Mode=ArenaMode.CityControlPoint;settings.Map=ArenaMap.SmallCity;settings.Flies=12;}
            if(Array.IndexOf(args,"--trenches")>=0||Array.IndexOf(args,"--trench-gui-check")>=0){settings.Mode=ArenaMode.CityControlPoint;settings.Map=ArenaMap.Trenches;settings.Flies=12;}
            if(Array.IndexOf(args,"--counterfly")>=0&&Array.IndexOf(args,"--watch")>=0){
                string why;settings.RoundMap=CounterMap.Inspect(out why);if(settings.RoundMap==null)throw new InvalidDataException(why);
                settings.Mode=ArenaMode.Counterfly;settings.Flies=10;settings.Map=settings.RoundMap.Arena;
            }
            if(check&&args[0]=="--build-counter-routes"){
                string reason;var map=CounterMap.Inspect(out reason);if(map==null)throw new InvalidDataException(reason);
                DustMap.Data.SaveGroundRoutes(map);return 0;
            }
            bool stallProbe=check&&args[0]=="--stall-probe";
            if(stallProbe)settings=StallProbe.Config(args);
            settings.Check();
            var graph=new Graph();
            if(check&&args[0]=="--counter-coverage"){DefusalChecks.Coverage(graph);return 0;}
            string activePolicy=Files.PathOf("experiments/active-defusal-v2-10.fwpolicy");
            if(check&&args[0]=="--counter-curriculum"){
                var curriculumConfig=StallProbe.Config(new[]{"","",args[1]});
                var w=new World(graph,curriculumConfig);
                if(File.Exists(activePolicy))Files.Read<PolicyFile>(activePolicy).Apply(w,true);
                var job=new TrainingRun(graph,Files.PathOf("experiments/stall-curriculum"));
                if(!File.Exists(job.FileAt("batch.json")))job.Prepare(w,1,240,true);
                var reference=Files.Read<PolicyFile>(job.FileAt("pre-training.json"));
                new CounterCurriculum(job).Bootstrap(reference);return 0;
            }
            if(check&&args[0]=="--counter-defuse-replay"){
                var job=new TrainingRun(graph,Files.PathOf("experiments/stall-curriculum"));
                new CounterCurriculum(job).ReplayDefuse(int.Parse(args[1]));return 0;
            }
            if(check&&args[0]=="--dust-check"){DustCheck.Run(graph);return 0;}
            if(check&&args[0]=="--counter-check"){CounterChecks.Run(graph);DefusalChecks.Run(graph);RouteChecks.Run();return 0;}
            if(check&&args[0]=="--counter-eval"){CounterChecks.Compare(graph);return 0;}
            if(check&&args[0]=="--pickup-check"){PickupChecks.Run(graph);return 0;}
            if(check&&args[0]=="--hiding-check"){HidingChecks.Run(graph);return 0;}
            if(check&&args[0]=="--learning-check"){LearningChecks.Run(graph);return 0;}
            if(check&&args[0]=="--training-study"){
                var c=CityChecks.Defaults();c.Map=ArenaMap.Trenches;c.Seed=784;c.CitySeconds=24;
                var run=new TrainingRun(graph,TrainingRun.NewFolder());run.Prepare(new World(graph,c),3,24,true);
                File.WriteAllText(Files.PathOf("validation/training-study-path.txt"),run.Folder);
                run.Run();run.Compare();return 0;
            }
            if(check&&args[0]=="--equipment-check"){EquipmentChecks.Run(graph);return 0;}
            if(check&&args[0]=="--state-check"){StateChecks.Run(graph);return 0;}
            if(check&&args[0]=="--trench-check"){TrenchChecks.Run(graph);return 0;}
            if(check&&args[0]=="--city-check"){CityChecks.Run(graph);return 0;}
            if(check&&args[0]=="--check"){Checks.Run(graph);return 0;}
            if(check&&args[0]=="--bench"){Bench.Run(graph);return 0;}
            Directory.CreateDirectory(Files.PathOf("experiments"));
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            PolicyFile probePolicy=stallProbe&&File.Exists(activePolicy)?Files.Read<PolicyFile>(activePolicy):null;
            using(var session=new Session(graph,settings,!check,probePolicy))using(var desk=new Desk(session)){
                desk.PreferCounter=Array.IndexOf(args,"--counterfly")>=0;
                if(stallProbe){
                    desk.OnCycle=new StallProbe(session,args[1],int.Parse(args[3]),double.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture)).Record;
                }
                if(check&&args[0]=="--dust-render")desk.OnCycle=new DustCheck(session).Render;
                if(check&&args[0]=="--counter-render")desk.OnCycle=new CounterProbe(session).Cycle;
                if(check&&args[0]=="--first-person-render")desk.OnCycle=new FirstPersonProbe(session).Cycle;
                if(!check&&!session.World.IsCounter)desk.RestoreBatch();
                desk.OpenMenuAtStart=!check && Array.IndexOf(args,"--watch")<0;
                if(check&&(args[0]=="--city-gui-check"||args[0]=="--trench-gui-check"))desk.OnCycle=new CityProbe(session).Cycle;
                if(check&&(args[0]=="--flight-trench"||args[0]=="--flight-city"))desk.OnCycle=new FlightProbe(session,args[0]=="--flight-trench"?ArenaMap.Trenches:ArenaMap.SmallCity).Cycle;
                if(check&&(args[0]=="--training-ui"||args[0]=="--training-results"))desk.TestTrainingUi(args[0]=="--training-results");
                if(check&&args[0]=="--gui-check")desk.OnCycle=new GuiProbe(session).Cycle;
                if(check&&(args[0]=="--pickup-trench"||args[0]=="--pickup-city"))desk.OnCycle=new PickupProbe(session,args[0]=="--pickup-city"?ArenaMap.SmallCity:ArenaMap.Trenches).Cycle;
                if(check&&args[0]=="--chamber-regression")desk.OnCycle=new GuiProbe(session,"validation/chamber-regression/").Cycle;
                if(settings.Mode==ArenaMode.Counterfly||Array.IndexOf(args,"--city")>=0||Array.IndexOf(args,"--trenches")>=0)desk.Arena.Recenter();
                Application.Run(desk);
            }
            return Environment.ExitCode;
        }catch(Exception e){
            if(check)File.WriteAllText(Files.PathOf("validation/last-error.txt"),e.ToString());
            else MessageBox.Show("FlyWire Arena could not start.\n\n"+e.Message+"\n\nFor a missing or changed graph, run Prepare data.cmd. Check settings.json for invalid settings.","FlyWire Arena",MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
}
