using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Rhino.Geometry;
using Sundew.Core.Legacy;
namespace Sundew.Core.Solar {
 public class Options {
  public double Latitude,Longitude,TimeZone,North,StartHour=8,EndHour=18,StepMinutes=15;
  public DateTime StartDate=new DateTime(2026,6,21),EndDate=new DateTime(2026,6,21);
  public Options Copy(){return (Options)MemberwiseClone();}
  public void Validate(){
   if(new[]{Latitude,Longitude,TimeZone,North,StartHour,EndHour,StepMinutes}.Any(x=>!Settings.Finite(x)))throw new ArgumentException("Sun inputs must be finite numbers.");
   if(Math.Abs(Latitude)>90||Math.Abs(Longitude)>180||TimeZone< -12||TimeZone>14)throw new ArgumentException("Invalid latitude, longitude or UTC offset.");
   if(StartHour<0||EndHour>24||EndHour<=StartHour||StepMinutes<1||StepMinutes>60)throw new ArgumentException("Use 0 <= start < end <= 24 and a 1-60 minute step.");
   if(EndDate.Date<StartDate.Date||(EndDate.Date-StartDate.Date).Days>365)throw new ArgumentException("Date range must be ordered and at most 366 days.");
  }
  public string Key(){return string.Join("|",new[]{Latitude,Longitude,TimeZone,North,StartHour,EndHour,StepMinutes}.Select(x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)))+"|"+StartDate.Ticks+"|"+EndDate.Ticks;}
 }
 public class Step {public Vector3d Direction;public double Hours;public DateTime Time;}
 public class Result {public List<PointRecord> Records=new List<PointRecord>();public List<Step> Steps;public Settings Settings;public Inputs Input;public Options Options;public string Status="Running",Error="",Key;public bool Outdated;public double AvailableHours;}
 public static class Engine {
  // NOAA fractional-year approximation; local STANDARD time, east-positive longitude.
  // Geometric solar centre, no atmospheric refraction or weather adjustment.
  public static Vector3d Direction(DateTime local,Options o){
   double g=2*Math.PI/(DateTime.IsLeapYear(local.Year)?366:365)*(local.DayOfYear-1+(local.TimeOfDay.TotalHours-12)/24);
   double eq=229.18*(.000075+.001868*Math.Cos(g)-.032077*Math.Sin(g)-.014615*Math.Cos(2*g)-.040849*Math.Sin(2*g));
   double dec=.006918-.399912*Math.Cos(g)+.070257*Math.Sin(g)-.006758*Math.Cos(2*g)+.000907*Math.Sin(2*g)-.002697*Math.Cos(3*g)+.00148*Math.Sin(3*g);
   double h=(local.TimeOfDay.TotalMinutes+eq+4*o.Longitude-60*o.TimeZone)/4-180;h*=Math.PI/180;double lat=o.Latitude*Math.PI/180;
   double east=-Math.Cos(dec)*Math.Sin(h),north=Math.Cos(lat)*Math.Sin(dec)-Math.Sin(lat)*Math.Cos(dec)*Math.Cos(h),up=Math.Sin(lat)*Math.Sin(dec)+Math.Cos(lat)*Math.Cos(dec)*Math.Cos(h);
   double a=o.North*Math.PI/180;var d=new Vector3d(east*Math.Cos(a)-north*Math.Sin(a),east*Math.Sin(a)+north*Math.Cos(a),up);d.Unitize();return d;
  }
  public static List<Step> Times(Options o){o.Validate();var steps=new List<Step>();for(var day=o.StartDate.Date;day<=o.EndDate.Date;day=day.AddDays(1))for(double h=o.StartHour;h<o.EndHour-1e-10;){double duration=Math.Min(o.StepMinutes/60,o.EndHour-h);var t=day.AddHours(h+duration/2);var d=Direction(t,o);if(d.Z>0)steps.Add(new Step{Direction=d,Hours=duration,Time=t});h+=duration;}return steps;}
  public static Result Run(Inputs input,Settings settings,Options o,CancellationToken token,Action<string> progress){
   var r=new Result{Input=input,Settings=settings,Options=o,Key=input.Key(settings)+o.Key()};
   try{
    r.Steps=Times(o);r.AvailableHours=r.Steps.Sum(x=>x.Hours);token.ThrowIfCancellationRequested();var p=new Prepared(input,settings);int count=p.EstimateCount();
    if(count>100000||(long)count*r.Steps.Count>20000000)throw new ArgumentException("Sun workload exceeds 100,000 points or 20 million rays. Increase grid/time spacing or shorten dates.");
    r.Records=p.Sample();int done=0;
    foreach(var rec in r.Records){token.ThrowIfCancellationRequested();if(rec.Valid){string why=p.InvalidReason(rec,rec.Evaluated);if(why!=""){Point3d q;if(settings.AutoRelocate&&p.Relocate(rec,out q)){rec.Evaluated=q;rec.Relocated=q.DistanceTo(rec.Original)>p.Tol;rec.Cell=p.Cell(rec,q);}else{rec.Valid=false;rec.Reason=why;}}}
     if(rec.Valid){Point3d ground;Vector3d n=Vector3d.ZAxis;if(settings.SurfaceMode==1)p.Surface(rec.Evaluated,out ground,out n);var origin=rec.Evaluated+n*p.Epsilon;double hours=0;int j=0;rec.Distances=new double[r.Steps.Count];
      foreach(var step in r.Steps){if((j++&31)==0)token.ThrowIfCancellationRequested();double t=p.RayMesh.Faces.Count==0?-1:Rhino.Geometry.Intersect.Intersection.MeshRay(p.RayMesh,new Ray3d(origin,step.Direction));System.Threading.Interlocked.Increment(ref Sundew.Core.Diagnostics.SunRayTests);if(settings.MaxDistanceM>0&&t>settings.MaxDistanceM*settings.Unit)t=-1;rec.Distances[j-1]=t;if(t<0)hours+=step.Hours;}
      rec.Value=hours;
     }rec.Computed=true;if(progress!=null&&((++done&31)==0||done==count))progress("Sun hours "+done+" / "+count);
    }r.Status="Completed";
   }catch(OperationCanceledException){r.Status="Cancelled";r.Error="Partial result; uncomputed IDs remain missing.";}catch(Exception e){r.Status="Failed";r.Error=e.Message;}
   return r;
  }
 }
 public class Job {
  public Result Result;public Task Task;public CancellationTokenSource Cancellation;public string Key,Progress="Ready - set location/dates and Run sun hours";public bool Outdated;
  public bool Running{get{return Task!=null&&!Task.IsCompleted;}}
  public void Start(Inputs input,Settings s,Options options){if(Running)throw new ArgumentException("Wait for or cancel the running sun study.");var i=input.Copy();var c=s.Copy();var o=options.Copy();Key=i.Key(c)+o.Key();Outdated=false;Cancellation=new CancellationTokenSource();Task=System.Threading.Tasks.Task.Factory.StartNew(()=>{Result=Engine.Run(i,c,o,Cancellation.Token,x=>Progress=x);Progress=Result.Status+" "+Result.Error;},CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default);}
  public void Cancel(){if(Cancellation!=null)Cancellation.Cancel();}
 }
}
