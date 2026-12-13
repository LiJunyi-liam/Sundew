using System;using System.Drawing;using System.Linq;using System.Collections.Generic;using System.Text.Json;using Grasshopper.Kernel;using Grasshopper.Kernel.Types;using Grasshopper.Kernel.Data;using GH_IO.Serialization;using Rhino.Geometry;using Sundew.Core;using Sundew.Core.Legacy;using Sundew.Display;
namespace Sundew.Grasshopper {
 public static class Ids {public static Guid Get(int n){return new Guid("403fd20a-6c78-4ba9-943b-"+n.ToString("D12"));}}
 public class ObjectGoo:GH_Goo<object> {
  public ObjectGoo(){}public ObjectGoo(object value){Value=value;}public override bool IsValid{get{return Value!=null;}}public override string TypeName{get{return Value==null?"Sundew data":"Sundew "+Value.GetType().Name;}}public override string TypeDescription{get{return "Structured Sundew settings, results or extension record; connect to compatible Sundew components.";}}public override string ToString(){var metric=Value as MetricResult;if(metric!=null)return metric.ToString();var r=Value as StudyResult;return r==null?TypeName:r.Name+" | "+r.EffectiveStatus;}public override IGH_Goo Duplicate(){var s=Value as Settings;var sun=Value as Sundew.Core.Solar.Options;var b=Value as BaselineSnapshot;var selected=Value as MetricResult;if(selected!=null)return new ObjectGoo(new MetricResult{Study=selected.Study,Metric=selected.Metric,Saved=selected.Saved==null?null:BaselineSnapshot.FromJson(selected.Saved.ToJson())});return new ObjectGoo(s!=null?(object)s.Copy():sun!=null?(object)sun.Copy():b!=null?(object)BaselineSnapshot.FromJson(b.ToJson()):Value);}public override object ScriptVariable(){return Value;}
  public override bool Write(GH_IWriter writer){if(Value is MetricResult){writer.SetString("Kind","MetricResult");writer.SetString("Data",((MetricResult)Value).Snapshot().ToJson());}else if(Value is Settings){writer.SetString("Kind","Settings");writer.SetString("Data",JsonSerializer.Serialize((Settings)Value,Json.Options));}else if(Value is Sundew.Core.Solar.Options){writer.SetString("Kind","Sun");writer.SetString("Data",JsonSerializer.Serialize((Sundew.Core.Solar.Options)Value,Json.Options));}else if(Value is BaselineSnapshot){writer.SetString("Kind","Baseline");writer.SetString("Data",((BaselineSnapshot)Value).ToJson());}return true;}
  public override bool Read(GH_IReader reader){if(!reader.ItemExists("Kind"))return true;string k=reader.GetString("Kind"),data=reader.GetString("Data");Value=k=="MetricResult"?(object)new MetricResult{Saved=BaselineSnapshot.FromJson(data)}:k=="Settings"?(object)JsonSerializer.Deserialize<Settings>(data,Json.Options):k=="Sun"?(object)JsonSerializer.Deserialize<Sundew.Core.Solar.Options>(data,Json.Options):BaselineSnapshot.FromJson(data);return true;}
 }
 public abstract class SundewComponent:GH_Component {
  readonly int id;readonly string mark;protected Scene scene;
  protected SundewComponent(int id,string name,string nick,string description,string category,string mark):base(name,nick,description,"Sundew",RibbonCategory(category)){this.id=id;this.mark=mark;}
  static string RibbonCategory(string category){switch(category){case "Inputs":return "1 Input";case "Analysis":return "2 Analysis";case "Results":return "3 Results";case "Extensions":return "4 Extensions";case "Interface":return "5 Panels";case "Export":return "6 Export";default:return category;}}
  public override GH_Exposure Exposure{get{int slot=id<=2?id-1:id==3?0:id<=7?id-4:id<=12?id-8:id<=14?id-13:0;return new[]{GH_Exposure.primary,GH_Exposure.secondary,GH_Exposure.tertiary,GH_Exposure.quarternary,GH_Exposure.quinary}[slot];}}
  public override Guid ComponentGuid{get{return Ids.Get(id);}}protected override Bitmap Icon{get{return Branding.Icon(mark,global::Grasshopper.GUI.Canvas.GH_Skin.canvas_back.GetBrightness()<.45f);}}
  protected override void BeforeSolveInstance(){base.BeforeSolveInstance();scene=null;Message="";}
  protected override void SolveInstance(IGH_DataAccess da){var previous=scene;scene=null;try{Solve(da);}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);Message="Check inputs";}finally{if(previous!=null){if(scene!=null)previous.Append(scene);scene=previous;}}}
  protected abstract void Solve(IGH_DataAccess da);
  protected static T Data<T>(IGH_DataAccess da,int index,bool required=true) where T:class {object value=null;da.GetData(index,ref value);for(int k=0;k<4;k++){var goo=value as IGH_Goo;if(goo==null)break;value=goo.ScriptVariable();}var typed=value as T;if(typed==null&&required)throw new ArgumentException("Input "+(index+1)+" needs Sundew "+typeof(T).Name+".");return typed;}
  protected static T Get<T>(IGH_DataAccess da,int i,T fallback){T v=fallback;da.GetData(i,ref v);return v;}
  protected static List<T> List<T>(IGH_DataAccess da,int i){var v=new List<T>();da.GetDataList(i,v);return v;}
  protected static Metric MetricAt(IGH_DataAccess da,int i){int m=Get(da,i,0);if(m<0||m>2)throw new ArgumentException("Metric: 0 standard SVF / Sky Exposure; 1 Sky + Vegetation; 2 direct sunlight hours.");return (Metric)m;}
  protected static void Output(IGH_DataAccess da,int i,object value){if(value!=null)da.SetData(i,new ObjectGoo(value));}
  protected void Display(IGH_DataAccess da,Scene value,int geometry,int colours){scene=value;da.SetDataList(geometry,value.Geometry);da.SetDataList(colours,value.Colours);}
  public override BoundingBox ClippingBox{get{return scene==null?BoundingBox.Empty:scene.Bounds;}}
  public override void DrawViewportWires(IGH_PreviewArgs args){if(!Hidden&&!Locked&&scene!=null)scene.Draw(args.Display);}
  public override void DrawViewportMeshes(IGH_PreviewArgs args){}

 }
 public class AssemblyInfo:GH_AssemblyInfo {public override string Name{get{return "Sundew";}}public override string Description{get{return "Sky view and direct sunlight studies with cached inspection and extensions.";}}public override Guid Id{get{return Ids.Get(900);}}public override Bitmap Icon{get{return Branding.Icon("");}}public override string AuthorName{get{return "Local development build";}}public override string AuthorContact{get{return "";}}public override string Version{get{return "0.2.3";}}}
 public class Priority:GH_AssemblyPriority {public override GH_LoadingInstruction PriorityLoad(){global::Grasshopper.Instances.ComponentServer.AddCategoryIcon("Sundew",Branding.Icon(""));global::Grasshopper.Instances.ComponentServer.AddCategorySymbolName("Sundew",'S');Toolbar.Install();return GH_LoadingInstruction.Proceed;}}
}



