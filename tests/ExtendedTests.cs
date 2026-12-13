using System;
using System.Linq;
using System.Threading;
using Rhino.Geometry;
using Sundew.Core;
using Sundew.Display;
public static class ExtendedTests {
 static int passed;
 static void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);passed++;Console.WriteLine("PASS "+name);}
 static void Reject(Action action,string name){bool rejected=false;try{action();}catch(ArgumentException){rejected=true;}Check(rejected,name);}
 static StudyRequest Request(){var q=new StudyRequest();q.Settings.ModelUnits=0;q.Settings.RayCount=64;q.Geometry.UsePoints=true;q.Geometry.Points.Add(new Point3d(0,0,1.5));q.Geometry.Points.Add(new Point3d(2,0,1.5));return q;}
 public static int Run(){
  passed=0;var q=Request();var copy=q.Copy();copy.Geometry.Points[0]=new Point3d(10,0,1.5);copy.Settings.RayCount=128;Check(q.Geometry.Points[0].X==0&&q.Settings.RayCount==64,"Request copy isolates geometry and settings");
  var invalid=Request();invalid.Settings.GridSpacingM=double.NaN;Reject(()=>invalid.Validate(),"Reject nonfinite physical controls");
  invalid=Request();invalid.RunSky=false;Reject(()=>invalid.Validate(),"Sun-only study requires sunlight settings");
  var r=StudyEngine.Run(q,CancellationToken.None,null);Check(r.Status=="Completed"&&r.Sky.Records.Count==2,"Multiple supplied points retain results");
  var baseline=BaselineSnapshot.Capture(r,Metric.SVF);r.Outdated=true;Reject(()=>BaselineSnapshot.Capture(r,Metric.SVF),"Outdated results cannot become baseline");r.Outdated=false;
  Reject(()=>BaselineSnapshot.FromJson("{}"),"Reject unknown baseline schema");
  long rays=Diagnostics.SkyRayTests;var route=Regions.Route(r,new LineCurve(new Point3d(0,0,0),new Point3d(2,0,0)),Metric.SVF,1,"Route");Check(route.Samples.Count==3&&route.Samples.All(x=>x.Value==1),"Route samples cached values and endpoints");Check(Diagnostics.SkyRayTests==rays,"Route creates no new sky rays");
  Reject(()=>Regions.Route(r,new LineCurve(Point3d.Origin,new Point3d(2,0,0)),Metric.SVF,0,"Invalid"),"Reject zero route spacing");
  var sun=Request();sun.RunSky=false;sun.Sun=new Sundew.Core.Solar.Options{Latitude=0,Longitude=0,TimeZone=0,StartDate=new DateTime(2026,3,20),EndDate=new DateTime(2026,3,20),StartHour=9,EndHour=15,StepMinutes=17};var solar=StudyEngine.Run(sun,CancellationToken.None,null);Check(solar.Status=="Completed"&&!solar.HasSky&&Math.Abs(solar.Value(solar.Sky.Records[0],Metric.SunHours).Value-6)<1e-9,"Sun-only execution returns six daylight hours");Reject(()=>solar.Require(Metric.SVF),"Sun-only results reject sky metric");
  var available=Exporter.Availability(new ExportRequest{Study=solar});Check(available["sun"]==""&&available["core"]!="","Sun-only export availability matches computed metrics");
  using(var cancel=new CancellationTokenSource()){cancel.Cancel();var stopped=StudyEngine.Run(q,cancel.Token,null);Check(stopped.Status=="Cancelled","Pre-cancelled study reports cancellation");}
  var types=typeof(Sundew.Grasshopper.StudySettingsComponent).Assembly.GetTypes().Where(t=>!t.IsAbstract&&typeof(Grasshopper.Kernel.GH_Component).IsAssignableFrom(t)).ToArray();
  var ids=new System.Collections.Generic.HashSet<Guid>();
  foreach(var type in types){var component=(Grasshopper.Kernel.GH_Component)Activator.CreateInstance(type);component.CreateAttributes();Check(component.ComponentGuid!=Guid.Empty&&ids.Add(component.ComponentGuid)&&component.Params.Output.Count>0,"Component construction and unique identity: "+component.Name);}
  Check(types.Length>=13,"Component assembly exposes complete analysis family");
  return passed;
 }
}

