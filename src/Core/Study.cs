using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Rhino.Geometry;
using Sundew.Core.Legacy;
using Sundew.Core.Extensions;
namespace Sundew.Core {
 public enum Metric { SVF=0, Vegetation=1, SunHours=2 }
 public sealed class StudyRequest {
  public string Name="Study";public bool RunSky=true;
  public Inputs Geometry=new Inputs(); public Settings Settings=new Settings();
  public Solar.Options Sun; public List<Mesh> Vegetation=new List<Mesh>();
  public StudyRequest Copy(){return new StudyRequest{Name=Name,RunSky=RunSky,Geometry=Geometry.Copy(),Settings=Settings.Copy(),Sun=Sun==null?null:Sun.Copy(),Vegetation=Vegetation.Select(m=>m.DuplicateMesh()).ToList()};}
  public string Key(){return "sky:"+RunSky+"|"+Geometry.Key(Settings)+"|sun:"+(Sun==null?"none":Sun.Key())+"|vegetation:"+string.Join(",",Vegetation.Select(m=>m.DataCRC(0)));}
  public void Validate(){Settings.Validate();if(!RunSky&&Sun==null)throw new ArgumentException("Sun-only study requires Sunlight Settings.");if(!RunSky&&Vegetation.Count>0)throw new ArgumentException("Vegetation view requires SVF; choose SVF + optional sunlight.");if(Sun!=null)Sun.Validate();if(Vegetation.Any(m=>m==null||!m.IsValid||m.Faces.Count==0))throw new ArgumentException("Vegetation must contain valid nonempty meshes.");if(Geometry.UsePoints&&Geometry.Points.Count==0)throw new ArgumentException("Supply at least one evaluation point, or a rectangular region/site mesh.");}
 }
 public sealed class StudyResult {
  public Guid StudyId=Guid.NewGuid(); public string Name,Key,Status="Running",Error="";public bool Outdated;public bool HasSky=true;
  public DateTime StartedUtc=DateTime.UtcNow; public double ElapsedSeconds;public int Generation;
  public AnalysisResult Sky; public Solar.Result Sun;public VegetationResult Vegetation;public List<Mesh> VegetationGeometry=new List<Mesh>();
  public string EffectiveStatus{get{return (Outdated?"OUTDATED | ":"")+Status;}}
  public string MetricName(Metric m){if(m==Metric.SunHours)return "Direct sunlight hours";if(m==Metric.Vegetation)return Sky.Settings.Method==2?"Sky + Vegetation Exposure":"Sky + Vegetation View Factor";return Sky.Settings.Metric;}
  public double? Value(PointRecord p,Metric m){if(!p.Valid||!p.Computed)return null;if(m==Metric.SVF)return HasSky?p.Value:null;if(m==Metric.SunHours){var q=Sun==null?null:(p.Id>0&&p.Id<=Sun.Records.Count&&Sun.Records[p.Id-1].Id==p.Id?Sun.Records[p.Id-1]:Sun.Records.FirstOrDefault(r=>r.Id==p.Id));return q==null||!q.Valid||!q.Computed?null:q.Value;}VegetationRow v;return Vegetation!=null&&Vegetation.Status=="Completed"&&Vegetation.Rows.TryGetValue(p.Id,out v)?(double?)v.Modified:null;}
  public void Require(Metric m){if(Sky==null)throw new ArgumentException("Run Study first.");if(m==Metric.SVF&&!HasSky)throw new ArgumentException("This is a sun-only study. Select metric 2 or run SVF.");if(m==Metric.SunHours&&(Sun==null||Sun.Status!="Completed"))throw new ArgumentException("Connect Sunlight Settings and run a completed study.");if(m==Metric.Vegetation&&(Vegetation==null||Vegetation.Status!="Completed"))throw new ArgumentException("Connect Vegetation geometry and run a completed study.");}
  public string Summary(Metric m){Require(m);var values=Sky.Records.Select(p=>Value(p,m)).Where(v=>v.HasValue).Select(v=>v.Value).OrderBy(v=>v).ToArray();return Name+" | "+MetricName(m)+" | "+EffectiveStatus+"\nValid "+values.Length+" / "+Sky.Records.Count+" | "+Sky.Settings.Units+" geometry\n"+(values.Length==0?"No valid results":string.Format(System.Globalization.CultureInfo.InvariantCulture,"Minimum {0:F5} | Mean {1:F5} | Maximum {2:F5}",values.First(),values.Average(),values.Last()))+"\n"+(m==Metric.SunHours?"Geometric direct sunlight; interval-midpoint integration in local standard time":Sky.Settings.MethodLabel)+"\nWorld +Z sky; physical controls in metres. "+Error;}
 }
 public static class Diagnostics {public static long Studies, SkyRayTests, SunRayTests;}
 public static class StudyEngine {
  public static StudyResult Run(StudyRequest request,CancellationToken token,Action<ProgressInfo> progress){
   Interlocked.Increment(ref Diagnostics.Studies);var watch=System.Diagnostics.Stopwatch.StartNew();var q=request.Copy();var r=new StudyResult{Name=q.Name,Key=q.Key(),VegetationGeometry=q.Vegetation,HasSky=q.RunSky};
   try {q.Validate();if(!q.RunSky){r.Sun=Solar.Engine.Run(q.Geometry,q.Settings,q.Sun,token,t=>{if(progress!=null)progress(new ProgressInfo{Stage=t});});r.Sky=new AnalysisResult{Settings=q.Settings,Input=q.Geometry,Records=r.Sun.Records,Directions=r.Sun.Steps.Select(x=>x.Direction).ToArray(),Weights=r.Sun.Steps.Select(x=>x.Hours).ToArray(),Status=r.Sun.Status};r.Status=r.Sun.Status;r.Error=r.Sun.Error;if(r.Status=="Completed")Cache.Prepare(r.Sky);return r;}r.Sky=Legacy.Engine.Run(q.Geometry,q.Settings,token,progress);r.Status=r.Sky.Status;if(r.Status!="Completed"){r.Error=r.Sky.Error;return r;}
    Cache.Prepare(r.Sky);token.ThrowIfCancellationRequested();
    if(q.Vegetation.Count>0){r.Vegetation=VegetationJob.Calculate(Cache.Get(r.Sky),q.Vegetation,token,t=>{if(progress!=null)progress(new ProgressInfo{Stage=t});});if(r.Vegetation.Status!="Completed"){r.Status=r.Vegetation.Status;r.Error=r.Vegetation.Error;return r;}}
    if(q.Sun!=null){r.Sun=Solar.Engine.Run(q.Geometry,q.Settings,q.Sun,token,t=>{if(progress!=null)progress(new ProgressInfo{Stage=t});});if(r.Sun.Status!="Completed"){r.Status=r.Sun.Status;r.Error=r.Sun.Error;return r;}}
    r.Status="Completed";
   }catch(OperationCanceledException){r.Status="Cancelled";}catch(Exception e){r.Status="Failed";r.Error=e.Message;}finally{r.ElapsedSeconds=watch.Elapsed.TotalSeconds;}
   return r;
  }
 }
 // One controller per component or explicit panel study. No global computation cache.
 public sealed class StudyController:IDisposable {
  readonly object gate=new object();CancellationTokenSource cancel;Task task;int generation;bool disposed;string expected;
  public StudyResult Result{get;private set;}public ProgressInfo Progress=new ProgressInfo();public int RunCount{get;private set;}
  public bool Running{get{lock(gate)return task!=null&&!task.IsCompleted;}}
  public void Observe(string fingerprint){lock(gate){expected=fingerprint;if(Result!=null)Result.Outdated=Result.Key!=fingerprint;}}
  public void Start(StudyRequest request){request.Validate();var snapshot=request.Copy();lock(gate){if(disposed)throw new ObjectDisposedException("StudyController");if(cancel!=null)cancel.Cancel();cancel=new CancellationTokenSource();var token=cancel.Token;int mine=++generation;expected=snapshot.Key();RunCount++;
   task=Task.Factory.StartNew(()=>{var r=StudyEngine.Run(snapshot,token,p=>{lock(gate)if(mine==generation)Progress=p;});lock(gate){if(disposed||mine!=generation)return;r.Generation=mine;r.Outdated=r.Key!=expected;Result=r;Progress=new ProgressInfo{Stage=r.EffectiveStatus};}},CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default);}}
  public void Cancel(){lock(gate)if(cancel!=null)cancel.Cancel();}
  public void Dispose(){lock(gate){disposed=true;generation++;if(cancel!=null)cancel.Cancel();}}
 }
 public sealed class Inspection {
  public StudyResult Study;public Match Match;public Metric Metric;
  public string Report{get{if(Match.Selected==null)return Match.Message;var p=Match.Selected;var v=Study.Value(p,Metric);string text=Study.EffectiveStatus+"\n"+Match.Message+"\nQuery "+Match.Query+"\nEvaluated P"+p.Id+" "+p.Evaluated+" ("+Study.Sky.Settings.Units+")\n"+Study.MetricName(Metric)+" = "+(v.HasValue?v.Value.ToString("F6"):"missing");VegetationRow row;if(Study.Vegetation!=null&&Study.Vegetation.Rows.TryGetValue(p.Id,out row))text+="\nSky "+row.Sky.ToString("F6")+" + vegetation "+row.Vegetation.ToString("F6")+" = "+row.Modified.ToString("F6")+"; opaque "+row.Opaque.ToString("F6");return text;}}
 }
 public static class Queries {
  public static Inspection Inspect(StudyResult r,Point3d q,Metric m){r.Require(m);return new Inspection{Study=r,Match=Inspector.Find(Cache.Get(r.Sky),q),Metric=m};}
 }
}
