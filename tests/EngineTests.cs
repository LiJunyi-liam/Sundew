using System;using System.Linq;using System.IO;using System.Collections.Generic;using System.Threading;using Rhino.Geometry;using Sundew.Core;using Sundew.Core.Legacy;
public static class EngineTests {
 static int pass;static void Check(bool v,string name){if(!v)throw new Exception("FAIL "+name);pass++;Console.WriteLine("PASS "+name);}
 static StudyRequest Request(double unit=1){var q=new StudyRequest();q.Settings.ModelUnits=unit==1?0:1;q.Settings.RayCount=512;q.Geometry.UsePoints=true;q.Geometry.Points.Add(new Point3d(0,0,1.5*unit));return q;}
 static StudyResult Run(StudyRequest q){var r=StudyEngine.Run(q,CancellationToken.None,null);Check(r.Status=="Completed","Completed study");return r;}
 public static int Run(){try{
  var denseInput=new Inputs{Boundary=new Rectangle3d(Plane.WorldXY,new Interval(0,64),new Interval(0,64)).ToNurbsCurve()};var denseSettings=new Settings{ModelUnits=0,GridSpacingM=1,RayCount=8192};
  var dense=Engine.RunSync(denseInput,denseSettings);Check(dense.Status=="Completed"&&dense.Records.Count==4096&&dense.Records.All(p=>p.Value==1),"Actual 64m site at 1m grid and 8192 rays completes with SVF one");dense=null;
  for(int method=0;method<3;method++){var q=Request();q.Settings.Method=method;var r=Run(q);Check(Math.Abs(r.Sky.Records[0].Value.Value-1)<1e-12,"Analytic unobstructed sky method "+method);}
  var roof=Mesh.CreateFromBox(new BoundingBox(new Point3d(-1000,-1000,2),new Point3d(1000,1000,3)),1,1,1);var blocked=Request();blocked.Geometry.Obstacles.Add(roof);var b=Run(blocked);Check(b.Sky.Records[0].Value<.002,"Near-total roof obstruction approaches zero");
  var wall=Mesh.CreateFromBox(new BoundingBox(new Point3d(-10000,1,-10000),new Point3d(10000,2,10000)),1,1,1);var half=Request();half.Settings.RayCount=4096;half.Geometry.Obstacles.Add(wall);var h=Run(half);Check(Math.Abs(h.Sky.Records[0].Value.Value-.5)<.003,"Analytic half-sky wall SVF 0.5 tolerance 0.003");
  var mm=half.Copy();mm.Settings.ModelUnits=1;mm.Geometry.Obstacles[0].Transform(Transform.Scale(Point3d.Origin,1000));mm.Geometry.Points[0]*=1000;var hm=Run(mm);Check(Math.Abs(hm.Sky.Records[0].Value.Value-h.Sky.Records[0].Value.Value)<1e-12,"Metre / millimetre numerical equivalence");
  long runs=Diagnostics.Studies,rays=Diagnostics.SkyRayTests;var match=Queries.Inspect(h,new Point3d(0,0,2),Metric.SVF);Check(match.Match.Selected.Id==1,"Cached inspector stable ID");Check(Diagnostics.Studies==runs&&Diagnostics.SkyRayTests==rays,"Inspection performs no analysis or ray tests");
  var baseLine=BaselineSnapshot.Capture(h,Metric.SVF);string before=baseLine.ToJson();h.Sky.Records[0].Value=.1;Check(baseLine.ToJson()==before,"Baseline snapshot independent of current values");h.Sky.Records[0].Value=baseLine.Rows[0].Value;var compare=Comparisons.Compare(hm,baseLine,Metric.SVF);Check(compare.Rows[0].Delta==0,"Baseline equivalent units align");
  var restored=BaselineSnapshot.FromJson(before);Check(restored.Rows[0].Value==baseLine.Rows[0].Value,"Portable baseline JSON round trip");
  var veg=Request();veg.Geometry.Obstacles.Add(wall);var front=wall.DuplicateMesh();front.Transform(Transform.Translation(0,-.5,0));veg.Vegetation.Add(front);var vr=Run(veg);Check(vr.Vegetation.Rows[1].Vegetation>.49&&vr.Vegetation.Rows[1].Modified>.99,"Vegetation before opaque counts beneficially");var behind=wall.DuplicateMesh();behind.Transform(Transform.Translation(0,2,0));veg.Vegetation.Clear();veg.Vegetation.Add(behind);var br=Run(veg);Check(br.Vegetation.Rows[1].Vegetation==0,"Opaque before vegetation blocks");
  var sun=Request();sun.Sun=new Sundew.Core.Solar.Options{Latitude=0,Longitude=0,TimeZone=0,StartDate=new DateTime(2026,3,20),EndDate=new DateTime(2026,3,20),StartHour=9,EndHour=15,StepMinutes=17};var sr=Run(sun);Check(Math.Abs(sr.Sun.Records[0].Value.Value-6)<1e-9,"Sun duration integrates partial final timestep exactly");var d=Sundew.Core.Solar.Engine.Direction(new DateTime(2026,3,20,12,0,0),sun.Sun);Check(d.Z>.998,"Equatorial equinox noon near zenith");
  pass+=ExtendedTests.Run();pass+=WorkflowTests.Run();pass+=IdentityComparisonTests.Run();pass+=TerrainHeatmapTests.Run();Console.WriteLine("TOTAL_PASS "+pass);return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}}
}



