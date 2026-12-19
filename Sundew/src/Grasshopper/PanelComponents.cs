using System;using Grasshopper.Kernel;using Sundew.Core;using Sundew.Display;
namespace Sundew.Grasshopper {
 public abstract class PanelComponent:SundewComponent {
  bool primed,last;readonly bool extension;
  protected PanelComponent(int id,string name,bool ext):base(id,name,name,"Open a registered dockable Sundew panel. Optional result is explicitly adopted for inspection; analysis remains owned by its source component. Panel-owned studies can be read here.","Interface",ext?"X":"P"){extension=ext;}
  protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Study result","Study","Optional component result to adopt read-only.",GH_ParamAccess.item);p[0].Optional=true;p.AddBooleanParameter("Open panel","Open","OFF -> ON opens once.",GH_ParamAccess.item,false);}
  protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddGenericParameter("Panel result","Result","Active panel study result; recompute this component to retrieve latest completed result.",GH_ParamAccess.item);p.AddTextParameter("Source","Source","Explicit panel or component ownership.",GH_ParamAccess.item);}
  protected override void Solve(IGH_DataAccess d){var doc=Rhino.RhinoDoc.ActiveDoc;if(doc==null)return;var s=Hub.For(doc.RuntimeSerialNumber);bool on=Get(d,1,false),edge=primed&&on&&!last;last=on;primed=true;if(edge){var r=Data<StudyResult>(d,0,false);if(r!=null)s.Adopt(r);var id=new Guid("eec1b09c-886b-44f5-9d43-ddf54f32aa01");if(!Rhino.PlugIns.PlugIn.LoadPlugIn(id))throw new ArgumentException("Install the companion Sundew.Rhino.rhp to open dockable panels.");Rhino.UI.Panels.OpenPanel(new Guid(extension?"eec1b09c-886b-44f5-9d43-ddf54f32aa03":"eec1b09c-886b-44f5-9d43-ddf54f32aa02"));}Output(d,0,s.Result);d.SetData(1,s.Source);}
 }
 public class BasicPanelComponent:PanelComponent{public BasicPanelComponent():base(13,"Basic Study Panel",false){}}
 public class ExtensionPanelComponent:PanelComponent{public ExtensionPanelComponent():base(14,"Extension Study Panel",true){}}
}
