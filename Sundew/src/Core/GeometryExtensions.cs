using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using Sundew.Core.Legacy;
namespace Sundew.Core.Extensions {
 public class Cached {
  public AnalysisResult Base;public Dictionary<int,Point3d> Origins=new Dictionary<int,Point3d>();
  public Dictionary<int,PointRecord> Records=new Dictionary<int,PointRecord>();
 }
 public static class Cache {
  static ConditionalWeakTable<AnalysisResult,Cached> table=new ConditionalWeakTable<AnalysisResult,Cached>();
  public static int Builds;public static long VegetationRayTests;
  // Called by the analysis adapter when a result completes, never by point selection.
  public static Cached Prepare(AnalysisResult r){lock(table){Cached c;if(table.TryGetValue(r,out c))return c;
   c=new Cached{Base=r};Prepared prep=r.Settings.SurfaceMode==1?new Prepared(r.Input,r.Settings):null;
   foreach(var p in r.Records){c.Records[p.Id]=p;Vector3d normal=Vector3d.ZAxis;Point3d ground;if(prep!=null&&p.Valid)prep.Surface(p.Evaluated,out ground,out normal);c.Origins[p.Id]=p.Evaluated+normal*(1e-5*r.Settings.Unit);}
   table.Add(r,c);Builds++;return c;}}
  public static Cached Get(AnalysisResult r){Cached c;return r!=null&&table.TryGetValue(r,out c)?c:null;}
 }
 public class Match {
  public Point3d Query;public PointRecord Nearest,Selected;public double Distance;public bool Fallback;public string Message;
 }
 public static class Inspector {
  public static bool Valid(PointRecord p){return p.Valid&&p.Computed&&p.Value.HasValue&&Settings.Finite(p.Value.Value)&&p.Distances!=null;}
  public static Match Find(Cached c,Point3d q){var m=new Match{Query=q};if(c==null){m.Message="Run the main analysis to populate its display cache.";return m;}
   if(!q.IsValid){m.Message="Reference a valid Rhino point in Query point.";return m;}
   var ordered=c.Base.Records.Where(p=>p.Evaluated.IsValid).OrderBy(p=>p.Evaluated.DistanceToSquared(q)).ThenBy(p=>p.Id);
   m.Nearest=ordered.FirstOrDefault();m.Selected=ordered.FirstOrDefault(Valid);if(m.Selected==null){m.Message="No valid cached results. Check inputs/exclusions and run SVF.";return m;}
   m.Fallback=m.Nearest.Id!=m.Selected.Id;m.Distance=m.Selected.Evaluated.DistanceTo(q);
   m.Message=(m.Fallback?"Nearest P"+m.Nearest.Id+" is invalid/uncomputed ("+m.Nearest.Reason+"); selected closest valid P"+m.Selected.Id:"Closest analysed point: P"+m.Selected.Id)+"; 3D distance "+(m.Distance/c.Base.Settings.Unit).ToString("G6")+" m.";return m;}
 }
 public class VegetationRow {public int Id;public double Sky,Vegetation,Opaque,Modified;public byte[] Categories;public double[] Distances;}
 public class VegetationResult {public string Key,Status="Completed",Error="";public bool Outdated;public Dictionary<int,VegetationRow> Rows=new Dictionary<int,VegetationRow>();}
 public class VegetationJob {
  public VegetationResult Result;public Task Task;public CancellationTokenSource CancelSource;public string Progress="Not run",Key;public int RunCount;
  public bool Running{get{return Task!=null&&!Task.IsCompleted;}}
  public static string Fingerprint(Cached c,IEnumerable<Mesh> vegetation){return c.Base.Fingerprint+"|"+c.Base.StartedUtc.Ticks+"|"+string.Join(",",vegetation.Select(m=>m.DataCRC(0)));}
  public static VegetationResult Calculate(Cached c,List<Mesh> vegetation,CancellationToken token,Action<string> progress){
   if(c==null||c.Base.Status!="Completed"||c.Base.Outdated)throw new ArgumentException("Run a completed current SVF analysis first.");
   if(vegetation.Count==0||vegetation.Any(m=>m==null||!m.IsValid||m.Faces.Count==0))throw new ArgumentException("Connect valid vegetation geometry before running vegetation view analysis.");
   var mesh=new Mesh();foreach(var m in vegetation)mesh.Append(m);mesh.Compact();
   var r=new VegetationResult{Key=Fingerprint(c,vegetation)};double total=c.Base.Weights.Sum(),tol=1e-6*c.Base.Settings.Unit,max=c.Base.Settings.MaxDistanceM*c.Base.Settings.Unit;int done=0;
   try{foreach(var p in c.Base.Records){token.ThrowIfCancellationRequested();if(progress!=null&&done++%32==0)progress("Vegetation first hits "+done+" / "+c.Base.Records.Count);if(!Inspector.Valid(p))continue;
    var row=new VegetationRow{Id=p.Id,Categories=new byte[c.Base.Directions.Length],Distances=new double[c.Base.Directions.Length]};
    for(int j=0;j<c.Base.Directions.Length;j++){if((j&63)==0)token.ThrowIfCancellationRequested();double opaque=p.Distances[j],veg=Intersection.MeshRay(mesh,new Ray3d(c.Origins[p.Id],c.Base.Directions[j]));Interlocked.Increment(ref Cache.VegetationRayTests);if(max>0&&veg>max)veg=-1;
     // Coincident hits conservatively resolve to opaque; a strictly nearer vegetation hit is beneficial.
     byte category=(byte)(veg>=0&&(opaque<0||veg<opaque-tol)?1:opaque>=0?2:0);row.Categories[j]=category;row.Distances[j]=category==1?veg:opaque;
     double w=c.Base.Weights[j]/total;if(category==0)row.Sky+=w;else if(category==1)row.Vegetation+=w;else row.Opaque+=w;
    }row.Modified=row.Sky+row.Vegetation;r.Rows[p.Id]=row;
   }}catch(OperationCanceledException){r.Status="Cancelled";r.Error="Incomplete vegetation cache; explicitly rerun.";}return r;
  }
  public void Start(Cached c,List<Mesh> vegetation){if(Running)throw new ArgumentException("Vegetation analysis is already running.");var copy=vegetation.Select(m=>m.DuplicateMesh()).ToList();Key=Fingerprint(c,copy);CancelSource=new CancellationTokenSource();RunCount++;
   Task=System.Threading.Tasks.Task.Factory.StartNew(()=>{try{Result=Calculate(c,copy,CancelSource.Token,p=>Progress=p);Progress=Result.Status;}catch(Exception e){Progress="Failed: "+e.Message;}},CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default);}
  public void Cancel(){if(CancelSource!=null)CancelSource.Cancel();}
 }
 public class Projected {public List<Line> Segments=new List<Line>();public int Missing,Ambiguous;public string Message;}
 public class SurfaceProjector {
  struct Tri {public Point3d A,B,C;public double Den;}
  List<Tri> tris=new List<Tri>();RTree tree=new RTree();double tol,z,unit;bool terrain;
  public SurfaceProjector(AnalysisResult r){unit=r.Settings.Unit;tol=unit*1e-6;terrain=r.Settings.SurfaceMode==1;
   if(!terrain){if(r.Input.Boundary!=null)z=r.Input.Boundary.GetBoundingBox(true).Min.Z+r.Settings.HeightM*unit;else{var ps=r.Records.Where(p=>p.Valid).Select(p=>p.Evaluated.Z).ToArray();if(ps.Length==0||ps.Max()-ps.Min()>tol)throw new ArgumentException("Flat projection requires a defined plane or coplanar valid analysis points.");z=ps[0];}return;}
   if(r.Input.Terrain==null)throw new ArgumentException("Site mesh is missing.");var mesh=r.Input.Terrain.DuplicateMesh();mesh.Faces.ConvertQuadsToTriangles();
   foreach(var f in mesh.Faces){var t=new Tri{A=mesh.Vertices[f.A],B=mesh.Vertices[f.B],C=mesh.Vertices[f.C]};t.Den=(t.B.Y-t.C.Y)*(t.A.X-t.C.X)+(t.C.X-t.B.X)*(t.A.Y-t.C.Y);if(Math.Abs(t.Den)<tol*tol)continue;int id=tris.Count;tris.Add(t);tree.Insert(new BoundingBox(new Point3d(Math.Min(t.A.X,Math.Min(t.B.X,t.C.X))-tol,Math.Min(t.A.Y,Math.Min(t.B.Y,t.C.Y))-tol,-1),new Point3d(Math.Max(t.A.X,Math.Max(t.B.X,t.C.X))+tol,Math.Max(t.A.Y,Math.Max(t.B.Y,t.C.Y))+tol,1)),id);}
  }
  double[] Bary(Tri t,Point3d p){double a=((t.B.Y-t.C.Y)*(p.X-t.C.X)+(t.C.X-t.B.X)*(p.Y-t.C.Y))/t.Den,b=((t.C.Y-t.A.Y)*(p.X-t.C.X)+(t.A.X-t.C.X)*(p.Y-t.C.Y))/t.Den;return new[]{a,b,1-a-b};}
  List<int> Candidates(Point3d a,Point3d b){var ids=new List<int>();tree.Search(new BoundingBox(new Point3d(Math.Min(a.X,b.X)-tol,Math.Min(a.Y,b.Y)-tol,-1),new Point3d(Math.Max(a.X,b.X)+tol,Math.Max(a.Y,b.Y)+tol,1)),(s,e)=>ids.Add(e.Id));return ids;}
  public int Project(Point3d q,out Point3d p){p=new Point3d(q.X,q.Y,z);if(!terrain)return 1;var zs=new List<double>();foreach(int id in Candidates(q,q)){var t=tris[id];var b=Bary(t,q);if(b.Min()>=-1e-9){double h=b[0]*t.A.Z+b[1]*t.B.Z+b[2]*t.C.Z;if(!zs.Any(v=>Math.Abs(v-h)<=tol*10))zs.Add(h);}}
   if(zs.Count==1)p.Z=zs[0];return zs.Count==0?0:zs.Count==1?1:2;}
  public Projected Boundary(Curve curve,double maxStep){var result=new Projected();if(curve==null||!curve.IsClosed)throw new ArgumentException("Zone boundaries must be closed curves.");
   // Tessellation is explicitly bounded; triangle-edge splitting then preserves holes and discontinuities.
   Polyline pl;var poly=curve.ToPolyline(Math.Max(tol*10,unit*.001),.05,0,maxStep);if(poly==null||!poly.TryGetPolyline(out pl))throw new ArgumentException("Could not tessellate zone boundary.");if(pl.Count>10000)throw new ArgumentException("Zone boundary exceeds 10,000 tessellation vertices; simplify the curve.");
   for(int i=1;i<pl.Count;i++){var a=pl[i-1];var b=pl[i];var cuts=new List<double>{0,1};
    if(terrain)foreach(int id in Candidates(a,b)){var aa=Bary(tris[id],a);var bb=Bary(tris[id],b);double lo=0,hi=1;for(int k=0;k<3;k++){double d=bb[k]-aa[k];if(Math.Abs(d)<1e-14){if(aa[k]<-1e-10){lo=1;hi=0;break;}}else if(d>0)lo=Math.Max(lo,-aa[k]/d);else hi=Math.Min(hi,-aa[k]/d);}if(lo<hi&&lo<=1&&hi>=0){cuts.Add(Math.Max(0,lo));cuts.Add(Math.Min(1,hi));}}
    cuts.Sort();for(int k=1;k<cuts.Count;k++){double l=cuts[k-1],h=cuts[k];if(h-l<1e-10)continue;var mid=a+(b-a)*((l+h)*.5);Point3d pm;int count=Project(mid,out pm);if(count==0){result.Missing++;continue;}if(count>1){result.Ambiguous++;continue;}
     Point3d pa,pb;Project(a+(b-a)*(l+(h-l)*1e-7),out pa);Project(a+(b-a)*(h-(h-l)*1e-7),out pb);pa.X=a.X+(b.X-a.X)*l;pa.Y=a.Y+(b.Y-a.Y)*l;pb.X=a.X+(b.X-a.X)*h;pb.Y=a.Y+(b.Y-a.Y)*h;pa.Z+=unit*.002;pb.Z+=unit*.002;result.Segments.Add(new Line(pa,pb));
    }
   }result.Message="World-Z projection: "+result.Segments.Count+" segments; "+result.Missing+" outside/hole spans; "+result.Ambiguous+" multiple-elevation spans omitted.";return result;
  }
 }
}
