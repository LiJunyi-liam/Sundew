using System;
using System.Linq;
using System.Threading;
using System.IO;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using GH_IO.Serialization;
using Rhino.Geometry;
using Sundew.Core;
using Sundew.Display;
using Sundew.Grasshopper;
public static class WorkflowTests {
 static int count;
 static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);count++;Console.WriteLine("PASS "+name);}
 static void SetBool(GH_Component c,int i,bool value){var p=(Param_Boolean)c.Params.Input[i];p.PersistentData.Clear();p.SetPersistentData(value);c.ExpireSolution(false);}
 static T Value<T>(GH_Component c,int output){return (T)c.Params.Output[output].VolatileData.AllData(true).First().ScriptVariable();}
 static void Solve(GH_Document doc){doc.Enabled=true;doc.NewSolution(false);foreach(var c in doc.Objects.OfType<GH_Component>())foreach(var message in c.RuntimeMessages(GH_RuntimeMessageLevel.Error))Console.WriteLine("GH_ERROR "+c.Name+": "+message);}
 public static int Run(){count=0;
  Sundew.Core.Legacy.Engine.ValidateWorkload(4096,8192);Check(true,"One metre 64m site at 8192 rays passes raised workload limit");
  bool capped=false;try{Sundew.Core.Legacy.Engine.ValidateWorkload(250000,8192);}catch(ArgumentException){capped=true;}Check(capped,"Large workloads retain a protective limit");
  using(var doc=new GH_Document()){
   var settings=new StudySettingsComponent();var run=new RunStudyComponent();var data=new ResultDataComponent();var heat=new HeatmapComponent();var baseline=new BaselineComponent();
   GH_Component[] nodes={settings,run,data,heat,baseline};foreach(var c in nodes){c.CreateAttributes();doc.AddObject(c,false);}
   ((Param_Integer)settings.Params.Input[1]).PersistentData.Clear();((Param_Integer)settings.Params.Input[1]).SetPersistentData(0);((Param_Integer)settings.Params.Input[5]).PersistentData.Clear();((Param_Integer)settings.Params.Input[5]).SetPersistentData(64);
   ((Param_Point)run.Params.Input[3]).SetPersistentData((System.Collections.Generic.IEnumerable<GH_Point>)new[]{new GH_Point(new Point3d(0,0,1.5)),new GH_Point(new Point3d(2,0,1.5))});
   run.Params.Input[5].AddSource(settings.Params.Output[0]);data.Params.Input[0].AddSource(run.Params.Output[0]);heat.Params.Input[0].AddSource(run.Params.Output[0]);baseline.Params.Input[0].AddSource(run.Params.Output[0]);
   Solve(doc);Check(Value<int>(run,2)==0,"GH initial solution does not start analysis");SetBool(run,7,true);Solve(doc);
   var clock=System.Diagnostics.Stopwatch.StartNew();while(!run.Params.Output[0].VolatileData.AllData(true).Any()&&clock.ElapsedMilliseconds<10000){Thread.Sleep(20);run.ExpireSolution(false);Solve(doc);}
   Check(Value<int>(run,2)==1,"GH rising Run starts one calculation");var result=Value<StudyResult>(run,0);Check(result.Status=="Completed","GH asynchronous result reaches downstream components");
   data.ExpireSolution(false);heat.ExpireSolution(false);Solve(doc);Check(data.Params.Output[3].VolatileData.AllData(true).Count()==2&&data.Params.Output[3].VolatileData.AllData(true).All(x=>(double)x.ScriptVariable()==1),"GH Result Data returns aligned unobstructed values");
   Check(heat.Params.Output[0].VolatileDataCount>0&&heat.RuntimeMessages(GH_RuntimeMessageLevel.Error).Count==0,"GH heatmap produces geometry without errors");
   Check(heat.Message!="Check inputs","Successful component clears its startup error caption");long rays=Diagnostics.SkyRayTests;heat.ExpireSolution(false);run.ExpireSolution(false);Solve(doc);Check(Value<int>(run,2)==1&&Diagnostics.SkyRayTests==rays,"GH held Run and presentation recompute do not retrace");
   var zone=new ZoneAnalysisComponent();zone.CreateAttributes();doc.AddObject(zone,false);zone.Params.Input[0].AddSource(run.Params.Output[0]);
   var curves=(Param_Curve)zone.Params.Input[1];curves.SetPersistentData((System.Collections.Generic.IEnumerable<GH_Curve>)new[]{new GH_Curve(new Rectangle3d(Plane.WorldXY,new Interval(-.5,.5),new Interval(-.5,.5)).ToNurbsCurve()),new GH_Curve(new Rectangle3d(Plane.WorldXY,new Interval(1.5,2.5),new Interval(-.5,.5)).ToNurbsCurve())});
   ((Param_String)zone.Params.Input[3]).PersistentData.Clear();((Param_String)zone.Params.Input[3]).SetPersistentData((System.Collections.Generic.IEnumerable<GH_String>)new[]{new GH_String("Zone A"),new GH_String("Zone B")});Solve(doc);
   var sceneField=typeof(SundewComponent).GetField("scene",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);var zoneScene=(Scene)sceneField.GetValue(zone);
   Check(zone.Params.Output[0].VolatileDataCount==2&&zoneScene.Labels.Count==2,"Multiple zones keep both preview labels");
   Check(zone.Params.Output[5].VolatileDataCount==2&&zoneScene.Geometry.OfType<Mesh>().Count()==2,"Both zones expose selected colored cell meshes");
   Check(zoneScene.Labels.All(x=>x.Text.Contains("SVF mean 1.000")),"Zone preview labels show selected metric and mean");
   zone.ExpireSolution(false);Solve(doc);Check(((Scene)sceneField.GetValue(zone)).Labels.Count==2,"Recompute resets region preview without accumulating duplicates");
   SetBool(baseline,2,true);Solve(doc);var saved=Value<BaselineSnapshot>(baseline,0);Check(saved.Rows.Length==2,"GH baseline captures on explicit save edge");
   var archive=new GH_Archive();Check(archive.AppendObject(baseline,"Baseline"),"GH baseline component serializes");var bytes=archive.Serialize_Binary();var restoredArchive=new GH_Archive();restoredArchive.Deserialize_Binary(bytes);var restored=new BaselineComponent();restored.CreateAttributes();Check(restoredArchive.ExtractObject(restored,"Baseline"),"GH baseline component restores from binary archive");doc.AddObject(restored,false);Solve(doc);Check(Value<BaselineSnapshot>(restored,0).ToJson()==saved.ToJson(),"GH restored baseline retains immutable snapshot");
   var settingArchive=new GH_Archive();settingArchive.AppendObject(settings,"Settings");var settings2=new StudySettingsComponent();settings2.CreateAttributes();settingArchive.ExtractObject(settings2,"Settings");doc.AddObject(settings2,false);Solve(doc);Check(Value<Sundew.Core.Legacy.Settings>(settings2,0).ModelUnits==0,"GH study controls survive archive round trip");
   var folder=@"C:\Documents\SVF_plugin\Sundew\tests\artifacts";Directory.CreateDirectory(folder);
   var files=Exporter.Export(new ExportRequest{Study=result,Path=Path.Combine(folder,"open-sky"),Groups=new[]{"core","metadata","geometry"},Formats=new[]{"csv","json","png","3dm"},Width=1200,Height=900});Check(files.Count==5&&files.All(File.Exists),"Unified export writes CSV JSON PNG metadata and geometry");
   ((Param_Number)settings.Params.Input[2]).PersistentData.Clear();((Param_Number)settings.Params.Input[2]).SetPersistentData(3.0);settings.ExpireSolution(false);Solve(doc);Check(Value<StudyResult>(run,0).Outdated&&Value<int>(run,2)==1,"GH changed settings mark cache outdated without running");
  }
  var a=Hub.For(4000000001);var b=Hub.For(4000000002);a.Request.Name="isolated A";Check(b.Request.Name!="isolated A","Panel sessions isolate different Rhino documents");Hub.Close(4000000001);Check(!object.ReferenceEquals(a,Hub.For(4000000001)),"Closing document releases panel session");Hub.Close(4000000001);Hub.Close(4000000002);
  var heavy=new StudyRequest();heavy.Settings.ModelUnits=0;heavy.Settings.RayCount=8192;heavy.Geometry.UsePoints=true;for(int i=0;i<2000;i++)heavy.Geometry.Points.Add(new Point3d(i,0,1.5));
  using(var controller=new StudyController()){long beforeRays=Diagnostics.SkyRayTests;controller.Start(heavy);var wait=System.Diagnostics.Stopwatch.StartNew();while(Diagnostics.SkyRayTests==beforeRays&&controller.Running&&wait.ElapsedMilliseconds<2000)Thread.Sleep(1);controller.Cancel();while(controller.Running&&wait.ElapsedMilliseconds<10000)Thread.Sleep(5);Check(!controller.Running&&controller.Result!=null&&controller.Result.Status=="Cancelled","Running controller responds to cancellation within ten seconds");Console.WriteLine("CANCELLATION_MS "+wait.ElapsedMilliseconds);}
  return count;
 }
}








