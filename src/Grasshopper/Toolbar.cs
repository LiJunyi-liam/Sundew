using System;using System.Linq;using System.Windows.Forms;using Grasshopper.GUI.Ribbon;
namespace Sundew.Grasshopper {
 public static class Toolbar {
  static bool waiting;
  public static void Install(){if(waiting)return;waiting=true;Rhino.RhinoApp.Idle+=Ready;}
  static void Ready(object sender,EventArgs e){var editor=global::Grasshopper.Instances.DocumentEditor;if(editor==null)return;var ribbon=Find(editor);if(ribbon==null||!ribbon.Tabs.Any(t=>t.NameFull=="Sundew"))return;Apply(ribbon);Rhino.RhinoApp.Idle-=Ready;waiting=false;}
  static GH_Ribbon Find(Control control){var ribbon=control as GH_Ribbon;if(ribbon!=null)return ribbon;foreach(Control child in control.Controls){ribbon=Find(child);if(ribbon!=null)return ribbon;}return null;}
  public static void EnsureTitleWidth(GH_RibbonPanel panel){int required=TextRenderer.MeasureText(panel.Name,panel.RibbonFont()).Width+18;int missing=required-panel.MinimumWidth();if(missing>0){var p=panel.Padding;panel.Padding=new Padding(p.Left+missing/2,p.Top,p.Right+missing-missing/2,p.Bottom);}}
  public static void Apply(GH_Ribbon ribbon){var tab=ribbon.Tabs.FirstOrDefault(t=>t.NameFull=="Sundew");if(tab==null)return;foreach(var panel in tab.Panels)EnsureTitleWidth(panel);ribbon.LayoutRibbon();ribbon.Invalidate();}
 }
}
