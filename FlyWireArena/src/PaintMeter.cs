using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
namespace FlyWireArena {
internal sealed class PaintMeter {
    readonly List<double> intervals=new List<double>(), drawing=new List<double>(),present=new List<double>();
    long last,begin,transfer;int gen;
    bool measuring;
    public void Start(){last=0;gen=GC.CollectionCount(0);intervals.Clear();drawing.Clear();present.Clear();measuring=true;}
    public void Enter(){if(!measuring)return;begin=Stopwatch.GetTimestamp();if(last!=0)intervals.Add((begin-last)*1000.0/Stopwatch.Frequency);last=begin;}
    public void Leave(){if(measuring)drawing.Add((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);}
    public void BeginPresent(){if(measuring)transfer=Stopwatch.GetTimestamp();}
    public void EndPresent(){if(measuring)present.Add((Stopwatch.GetTimestamp()-transfer)*1000.0/Stopwatch.Frequency);}
    static double Percent(List<double> a,double p){return a.Count==0?0:a.OrderBy(x=>x).ElementAt((int)((a.Count-1)*p));}
    public object Report(){measuring=false;return new{frames=drawing.Count,median_interval_ms=Percent(intervals,.5),p95_interval_ms=Percent(intervals,.95),median_draw_ms=Percent(drawing,.5),p95_draw_ms=Percent(drawing,.95),median_composite_ms=Percent(present,.5),gen0_collections=GC.CollectionCount(0)-gen};}
}
}
