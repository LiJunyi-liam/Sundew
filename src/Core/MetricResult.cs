using System;using System.IO;using System.Text.Json;
namespace Sundew.Core {
 // A selected measure with its source locations/settings, rather than an unlabelled value list.
 public sealed class MetricResult {
  public StudyResult Study;public Metric Metric;public BaselineSnapshot Saved;
  public MetricResult(){}public MetricResult(StudyResult study,Metric metric){study.Require(metric);Study=study;Metric=metric;}
  public BaselineSnapshot Snapshot(){return Saved??(Saved=BaselineSnapshot.Capture(Study,Metric));}
  public override string ToString(){return Study==null?(Saved==null?"Empty metric result":Saved.Name+" | "+Saved.Metric):Study.Name+" | "+Study.MetricName(Metric)+" | "+Study.EffectiveStatus;}
  public static BaselineSnapshot ReadFile(string path){string text=File.ReadAllText(path);using(var document=JsonDocument.Parse(text)){JsonElement snapshot;if(document.RootElement.TryGetProperty("comparison_snapshot",out snapshot)){if(snapshot.ValueKind==JsonValueKind.Null)throw new ArgumentException("Export has no completed current metric snapshot. Rerun and export JSON again.");return BaselineSnapshot.FromJson(snapshot.GetRawText());}}return BaselineSnapshot.Load(path);}
 }
}
