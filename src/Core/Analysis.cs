using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Rhino.Geometry;

namespace Sundew.Core.Legacy {
 public static class Engine {
  public static void ValidateWorkload(int count,int rays){if(count>250000||(long)count*rays>100000000)throw new ArgumentException("Workload exceeds 250,000 points or 100 million sky rays (requested "+count.ToString("N0")+" points x "+rays+" rays) - increase grid spacing or reduce sky-ray resolution.");}
  public static Vector3d[] Directions(Settings s){
   var dirs=new Vector3d[s.RayCount];for(int i=0;i<dirs.Length;i++){
    double u=(i+.5)/dirs.Length,z=s.Method==1?Math.Sqrt(1-u):1-u;
    double v=0,b=.5;int k=i;while(k>0){v+=(k&1)*b;k>>=1;b*=.5;}
    double a=s.RayPattern==1?i*Math.PI*(3-Math.Sqrt(5)):2*Math.PI*v,r=Math.Sqrt(Math.Max(0,1-z*z));dirs[i]=new Vector3d(r*Math.Cos(a),r*Math.Sin(a),z);
   }return dirs;
  }
  public static AnalysisResult Run(Inputs input,Settings settings,CancellationToken cancel,Action<ProgressInfo> progress){
   var watch=Stopwatch.StartNew();var s=settings.Copy();var result=new AnalysisResult{Settings=s,Input=input,Fingerprint=input.Key(s)};
   Action<string,int,int> update=(stage,n,total)=>{if(progress!=null)progress(new ProgressInfo{Stage=stage,Completed=n,Total=total,ElapsedSeconds=watch.Elapsed.TotalSeconds});};
   try{
    update("Preparing geometry",0,0);var prep=new Prepared(input,s);int count=prep.EstimateCount();
    ValidateWorkload(count,s.RayCount);
    update("Sampling",0,count);result.Records=prep.Sample();result.Directions=Directions(s);result.Weights=result.Directions.Select(d=>s.Method==0?Math.Max(0,d.Z):1.0).ToArray();
    double denominator=result.Weights.Sum();int done=0;
    foreach(var rec in result.Records){
     cancel.ThrowIfCancellationRequested();update("Validating / relocating",done,count);
     if(rec.Valid){string reason=prep.InvalidReason(rec,rec.Evaluated);if(reason!=""){
      Point3d moved;if(s.AutoRelocate&&prep.Relocate(rec,out moved)){rec.Evaluated=moved;rec.Relocated=moved.DistanceTo(rec.Original)>prep.Tol;rec.Cell=prep.Cell(rec,moved);}
      else{rec.Valid=false;rec.Reason=s.AutoRelocate?"Relocation unsuccessful: "+reason:reason;rec.Evaluated=rec.Original;}
     }}
     done++;
    }
    done=0;
    foreach(var rec in result.Records){
     cancel.ThrowIfCancellationRequested();update("Ray tracing",done,count);
     if(rec.Valid){
      rec.Distances=new double[s.RayCount];double visible=0;Point3d ground;Vector3d normal=Vector3d.ZAxis;
      if(s.SurfaceMode==1)prep.Surface(rec.Evaluated,out ground,out normal);
      Point3d origin=rec.Evaluated+normal*prep.Epsilon;
      for(int j=0;j<s.RayCount;j++){
       if((j&31)==0)cancel.ThrowIfCancellationRequested();var d=result.Directions[j];
       double distance=prep.RayMesh.Faces.Count==0?-1:Rhino.Geometry.Intersect.Intersection.MeshRay(prep.RayMesh,new Ray3d(origin,d));
       if(distance>=0&&s.MaxDistanceM>0&&distance>s.MaxDistanceM*s.Unit)distance=-1;
       System.Threading.Interlocked.Increment(ref Sundew.Core.Diagnostics.SkyRayTests);rec.Distances[j]=distance;if(distance<0)visible+=result.Weights[j];
      }
      rec.Value=Math.Max(0,Math.Min(1,visible/denominator));
     }
     rec.Computed=true;done++;update("Ray tracing",done,count);
    }
    result.Status="Completed";update("Completed",count,count);
   }catch(OperationCanceledException){result.Status="Cancelled";result.Error="Partial run: uncomputed points have missing values.";update("Cancelled",result.Records.Count(r=>r.Computed),result.Records.Count);}
   catch(Exception ex){result.Status="Failed";result.Error=ex.Message;update("Failed",0,result.Records.Count);}
   result.ElapsedSeconds=watch.Elapsed.TotalSeconds;return result;
  }
  public static AnalysisResult RunSync(Inputs input,Settings settings){return Run(input.Copy(),settings,CancellationToken.None,null);}
 }
 public class Job {
  public volatile ProgressInfo Progress=new ProgressInfo();public AnalysisResult Result;public Task Task;public CancellationTokenSource Cancellation=new CancellationTokenSource();
  public string Fingerprint;public bool LastRun,Outdated;public int RunCount;
  public bool Running{get{return Task!=null&&!Task.IsCompleted;}}
  public void Start(Inputs input,Settings settings){
   if(Running)throw new InvalidOperationException("Analysis is already running. Cancel or wait before starting another run.");
   var copy=input.Copy();var s=settings.Copy();Fingerprint=copy.Key(s);Outdated=false;Cancellation=new CancellationTokenSource();RunCount++;
   Task=System.Threading.Tasks.Task.Factory.StartNew(()=>{var r=Engine.Run(copy,s,Cancellation.Token,p=>Progress=p);r.RayRuns=RunCount;r.Outdated=Outdated;Result=r;});
  }
  public void MarkOutdated(){Outdated=true;if(Result!=null)Result.Outdated=true;}
  public void Cancel(){Cancellation.Cancel();}
 }
 public static class Sessions {
  static Dictionary<string,Job> jobs=new Dictionary<string,Job>();
  public static Job Get(string key){Job j;if(!jobs.TryGetValue(key,out j)){j=new Job();jobs[key]=j;}return j;}
  public static Job Request(string key,Inputs input,Settings settings,bool run){var j=Get(key);string fp=input.Key(settings);if(j.Fingerprint!=null&&j.Fingerprint!=fp)j.MarkOutdated();bool start=run&&!j.LastRun;j.LastRun=run;if(start&&!j.Running)j.Start(input,settings);return j;}
 }
}

