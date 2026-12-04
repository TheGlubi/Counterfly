using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace FlyWireArena {
internal static class Bench {
    public static void Run(Graph g) {
        var world=new World(g,new Settings());
        var timer=Stopwatch.StartNew();
        for(int k=0;k<150;k++) world.Step();
        timer.Stop();
        Files.JsonFile(Files.PathOf("validation/early-benchmark.json"),new {
            population=world.Brains.Length,neurons_each=g.N,pairs_each=g.E,synapses=g.Anatomy,
            simulated_seconds=world.Sim,wall_seconds=timer.Elapsed.TotalSeconds,
            simulated_per_wall=world.Sim/timer.Elapsed.TotalSeconds,peak_working_set_bytes=Process.GetCurrentProcess().PeakWorkingSet64,
            spikes=world.Brains.Select(b=>b.TotalSpikes),readouts=world.Brains.Select(b=>b.Signal),
            actions=world.Bodies.Select(b=>b.Action),distance_mm=world.Bodies.Select(b=>b.Distance)
        });
    }
}
}
