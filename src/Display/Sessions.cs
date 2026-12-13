using System;using System.Collections.Generic;using System.Linq;using System.Threading;using Sundew.Core;using Sundew.Core.Legacy;using Rhino;
namespace Sundew.Display {
 public sealed class PanelStudy:IDisposable {
  public uint Document;public bool Dirty,OwnViewport,ShowSite,ShowOpaque,ShowBoundary,ShowVegetation,ShowHeatmap=true,ShowDifference,ShowZones=true,ShowRoutes=true;public Guid QueryId;public List<Guid>[] References=Enumerable.Range(0,5).Select(x=>new List<Guid>()).ToArray();public StudyController Controller=new StudyController();public StudyRequest Request=new StudyRequest();public StudyResult Adopted;public string Source="Panel study";public PresentationOptions View=new PresentationOptions();public PreviewConduit Preview=new PreviewConduit();public BaselineSnapshot Baseline;public Inspection Inspection;public Comparison Comparison;public List<ZoneResult> Zones=new List<ZoneResult>();public List<RouteResult> Routes=new List<RouteResult>();public int VisiblePanels;
  public StudyResult Result{get{return Adopted??Controller.Result;}}
  public void Start(){Adopted=null;Source="Panel study";Controller.Start(Request);}
  public void Adopt(StudyResult r){Adopted=r;Source="Component result: "+r.Name;Preview.Enabled=false;}
  public void Dispose(){Controller.Dispose();Preview.Enabled=false;}
 }
 public static class Hub {
  static Dictionary<uint,PanelStudy> panels=new Dictionary<uint,PanelStudy>();static Dictionary<string,StudyResult> sources=new Dictionary<string,StudyResult>();
  public static PanelStudy For(uint document){PanelStudy s;if(!panels.TryGetValue(document,out s)){s=new PanelStudy{Document=document};panels[document]=s;}return s;}
  public static void Dirty(uint document){PanelStudy s;if(panels.TryGetValue(document,out s))s.Dirty=true;}public static void DisposeAll(){foreach(var s in panels.Values)s.Dispose();panels.Clear();sources.Clear();}
  public static void Publish(uint document,Guid component,StudyResult result){sources[document+":"+component]=result;}
  public static void Remove(uint document,Guid component){sources.Remove(document+":"+component);}
  public static void Close(uint document){PanelStudy s;if(panels.TryGetValue(document,out s)){s.Dispose();panels.Remove(document);}foreach(var key in sources.Keys.Where(k=>k.StartsWith(document+":")).ToArray())sources.Remove(key);}
  public static IEnumerable<KeyValuePair<string,StudyResult>> Sources(uint document){return sources.Where(k=>k.Key.StartsWith(document+":"));}
 }
}
