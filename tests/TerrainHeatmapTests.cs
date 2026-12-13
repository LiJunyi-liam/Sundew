using System;using System.Linq;using System.IO;using System.Drawing;using System.Threading;using Rhino.Geometry;using Sundew.Core;using Sundew.Core.Legacy;using Sundew.Display;
public static class TerrainHeatmapTests {
 static int count;static void Check(bool value,string name){if(!value)throw new Exception("FAIL "+name);count++;Console.WriteLine("PASS "+name);}
 static Mesh Box(double x0,double y0,double z0,double x1,double y1,double z1,double unit){return Mesh.CreateFromBox(new BoundingBox(new Point3d(x0*unit,y0*unit,z0*unit),new Point3d(x1*unit,y1*unit,z1*unit)),1,1,1);}
 static Inputs Site(double z,double unit){var m=new Mesh();m.Vertices.Add(0,0,z*unit);m.Vertices.Add(2*unit,0,z*unit);m.Vertices.Add(2*unit,2*unit,z*unit);m.Vertices.Add(0,2*unit,z*unit);m.Faces.AddFace(0,1,2,3);m.Normals.ComputeNormals();return new Inputs{Terrain=m};}
 static bool Excluded(Inputs input,double unit){var prep=new Prepared(input,new Settings{SurfaceMode=1,ModelUnits=unit==1?0:1,GridSpacingM=2,SurfaceOffsetM=1.5,RayCount=8});var row=prep.Sample().Single();Check(row.Valid,"Terrain cell projects successfully");return prep.InvalidReason(row,row.Evaluated)!="";}
 public static int Run(){count=0;
  foreach(double unit in new[]{1.0,1000.0}){
   var slope=new Mesh();slope.Vertices.Add(0,0,2*unit);slope.Vertices.Add(2*unit,0,4*unit);slope.Vertices.Add(2*unit,2*unit,8*unit);slope.Vertices.Add(0,2*unit,6*unit);slope.Faces.AddFace(0,1,2);slope.Faces.AddFace(0,2,3);
   var projection=new TerrainProjection(slope,unit);Point3d projected;Vector3d normal;
   foreach(var xy in new[]{new Point3d(0,0,0),new Point3d(1,1,0),new Point3d(2,2,0),new Point3d(.3,1.4,0)}){
    Check(projection.Project(xy*unit,out projected,out normal)&&projected.X==xy.X*unit&&projected.Y==xy.Y*unit&&Math.Abs(projected.Z-(2+xy.X+2*xy.Y)*unit)<1e-8*unit,"Exact terrain interpolation preserves XY at interiors, edges and vertices in unit "+unit);
   }
   Check(!projection.Project(new Point3d(-.0001*unit,unit,0),out projected,out normal),"Terrain fallback rejects points outside coverage in unit "+unit);
   var upper=slope.DuplicateMesh();upper.Transform(Transform.Translation(0,0,10*unit));slope.Append(upper);
   Check(new TerrainProjection(slope,unit).Project(new Point3d(unit,unit,0),out projected,out normal)&&Math.Abs(projected.Z-15*unit)<1e-8*unit,"Terrain fallback selects uppermost overlapping surface in unit "+unit);
   var gap=Site(0,unit).Terrain;var other=gap.DuplicateMesh();other.Transform(Transform.Translation(2.01*unit,0,0));gap.Append(other);
   Check(!new TerrainProjection(gap,unit).Project(new Point3d(2.005*unit,unit,0),out projected,out normal),"Terrain fallback preserves genuine gaps in unit "+unit);
   var below=Site(10,unit);below.Obstacles.Add(Box(0,0,0,2,2,5,unit));Check(!Excluded(below,unit),"Terrain above a building remains valid in unit "+unit);
   var bridge=Site(0,unit);bridge.Obstacles.Add(Box(0,0,8,2,2,10,unit));Check(!Excluded(bridge,unit),"Terrain below elevated structure remains valid in unit "+unit);
   var inside=Site(0,unit);inside.Obstacles.Add(Box(0,0,-1,2,2,5,unit));Check(Excluded(inside,unit),"Actual building collision remains excluded in unit "+unit);
   var edge=Site(0,unit);edge.Obstacles.Add(Box(1.8,0,-1,3,2,5,unit));Check(Excluded(edge,unit),"Partial building overlap excluded when sample centre is outside in unit "+unit);
   var separate=Site(10,unit);separate.Obstacles.Add(Box(0,0,0,2,2,5,unit));separate.Obstacles.Add(Box(0,0,20,2,2,25,unit));Check(!Excluded(separate,unit),"Vertically separated obstacles do not combine into a false collision in unit "+unit);
   var local=Site(10,unit);var joined=Box(0,0,0,2,2,5,unit);joined.Append(Box(20,20,0,22,22,25,unit));local.Obstacles.Add(joined);Check(!Excluded(local,unit),"Remote tall part of one mesh does not invalidate local terrain in unit "+unit);
  }
  var q=new StudyRequest();q.Settings.ModelUnits=0;q.Settings.RayCount=8;q.Geometry.UsePoints=true;q.Geometry.Points.Add(new Point3d(0,0,1.5));q.Geometry.Points.Add(new Point3d(4,0,1.5));q.Geometry.Obstacles.Add(Box(3,-1,0,5,1,3,1));
  var r=StudyEngine.Run(q,CancellationToken.None,null);Check(r.Status=="Completed"&&r.Sky.Records.Count(p=>p.Valid)==1,"Export fixture includes an actual invalid sample");
  var hidden=Views.Heatmap(r,new PresentationOptions());var requested=Views.Heatmap(r,new PresentationOptions{Invalid=true});Check(hidden.Geometry.Count==requested.Geometry.Count&&requested.Geometry.All(g=>g is Mesh),"Heatmap omits invalid crosses even for saved Show invalid true");
  string folder=@"C:\Documents\SVF_plugin\Sundew\tests\artifacts";Directory.CreateDirectory(folder);var files=Exporter.Export(new ExportRequest{Study=r,Path=Path.Combine(folder,"terrain-no-invalid-crosses"),Groups=new[]{"core"},Formats=new[]{"png","csv","json"},Width=1200,Height=900});Check(files.Count==3&&files.All(File.Exists),"Mixed valid/invalid study exports PNG CSV JSON");
  using(var image=new Bitmap(files.Single(f=>f.EndsWith(".png")))){int markers=0;for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++){var c=image.GetPixel(x,y);if(c.R>200&&c.G<65&&c.B>130&&c.B<190)markers++;}Check(markers==0,"PNG has no magenta invalid crosses or invalid legend swatch");}
  Check(File.ReadAllLines(files.Single(f=>f.EndsWith(".csv"))).Length==3,"Data export retains aligned records including invalid reasons");return count;
 }
}
