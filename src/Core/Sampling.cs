using System;
using System.Collections.Generic;
using System.Linq;
using Rhino.Geometry;

namespace Sundew.Core.Legacy {
 public class Prepared {
  public Inputs Input;public Settings Settings;public Plane Plane=Plane.WorldXY;public double Width,Height,Tol,Epsilon,Clearance;
  public Mesh RayMesh=new Mesh();public List<Point2d[]> Triangles=new List<Point2d[]>();public RTree Tree=new RTree();
  readonly List<Point3d[]> spatialTriangles=new List<Point3d[]>();readonly List<int> triangleOwners=new List<int>();
  readonly TerrainProjection terrainProjection;
  public Prepared(Inputs input,Settings settings){
   Settings=settings;Input=input;settings.Validate();Tol=1e-6*settings.Unit;Epsilon=1e-5*settings.Unit;Clearance=.05*settings.Unit;
   if(settings.SurfaceMode==1&&(input.Terrain==null||!input.Terrain.IsValid||input.Terrain.Faces.Count==0))throw new ArgumentException("No valid site mesh selected - select one mesh in Inputs.");
   if(input.Terrain!=null){if(!input.Terrain.IsValid||input.Terrain.Faces.Count==0)throw new ArgumentException("The sampling/terrain mesh is invalid or empty - replace it in Inputs.");input.Terrain.Normals.ComputeNormals();terrainProjection=new TerrainProjection(input.Terrain,settings.Unit);}
   if(!input.UsePoints){
    if(input.Boundary==null){
     if(settings.SurfaceMode==1){var bb=input.Terrain.GetBoundingBox(true);Plane=new Plane(new Point3d(bb.Min.X,bb.Min.Y,bb.Min.Z),Vector3d.ZAxis);Width=bb.Max.X-bb.Min.X;Height=bb.Max.Y-bb.Min.Y;}
     else throw new ArgumentException("No analysis region selected - select a horizontal rectangular boundary in Inputs.");
    }else{
     Polyline poly;if(!input.Boundary.IsClosed||!input.Boundary.TryGetPolyline(out poly)||poly.Count!=5)throw new ArgumentException("Analysis region must be one closed four-sided horizontal rectangle.");
     var x=poly[1]-poly[0];var y=poly[3]-poly[0];Width=x.Length;Height=y.Length;x.Unitize();y.Unitize();
     if(Math.Abs(x*y)>1e-7||Math.Abs(x.Z)>1e-7||Math.Abs(y.Z)>1e-7||poly[2].DistanceTo(poly[0]+x*Width+y*Height)>Tol*10)throw new ArgumentException("Analysis boundary must be a horizontal rectangle; use Site mesh mode to follow elevations.");
     Plane=new Plane(poly[0],x,y);
    }
    if(Width<=Tol||Height<=Tol)throw new ArgumentException("Analysis region has zero area.");
   }
   int owner=0;foreach(var original in input.Obstacles){
    var m=original.DuplicateMesh();m.Faces.ConvertQuadsToTriangles();RayMesh.Append(m);
    foreach(var f in m.Faces){var t=new[]{ToLocal(m.Vertices[f.A]),ToLocal(m.Vertices[f.B]),ToLocal(m.Vertices[f.C])};
     if(Math.Abs(Cross(t[0],t[1],t[2]))<Tol*Tol)continue;int k=Triangles.Count;Triangles.Add(t);
     spatialTriangles.Add(new[]{new Point3d(t[0].X,t[0].Y,m.Vertices[f.A].Z),new Point3d(t[1].X,t[1].Y,m.Vertices[f.B].Z),new Point3d(t[2].X,t[2].Y,m.Vertices[f.C].Z)});triangleOwners.Add(owner);
     Tree.Insert(new BoundingBox(new Point3d(t.Min(p=>p.X),t.Min(p=>p.Y),-1),new Point3d(t.Max(p=>p.X),t.Max(p=>p.Y),1)),k);
    }
    owner++;
   }
   // Terrain is a sky obstruction as well as a sampling reference. Offset ray origins avoid self-hits.
   if(input.Terrain!=null)RayMesh.Append(input.Terrain);RayMesh.Compact();
  }
  public Point2d ToLocal(Point3d p){double x,y;Plane.ClosestParameter(p,out x,out y);return new Point2d(x,y);}
  public static double Cross(Point2d a,Point2d b,Point2d c){return (b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);}
  public bool Surface(Point3d p,out Point3d ground,out Vector3d normal){
   ground=p;normal=Vector3d.ZAxis;if(Input.Terrain==null)return false;
   var bb=Input.Terrain.GetBoundingBox(true);double z=bb.Max.Z+Math.Max(Settings.Unit,bb.Diagonal.Length*.01);
   double t=Rhino.Geometry.Intersect.Intersection.MeshRay(Input.Terrain,new Ray3d(new Point3d(p.X,p.Y,z),-Vector3d.ZAxis));
   bool fallback=t<0||double.IsNaN(t)||double.IsInfinity(t);
   if(fallback){if(!terrainProjection.Project(p,out ground,out normal))return false;}
   else ground=new Point3d(p.X,p.Y,z-t);
   var mp=Input.Terrain.ClosestMeshPoint(ground,0);if(mp==null)return fallback;
   normal=Input.Terrain.NormalAt(mp);if(normal.Z<0)normal=-normal;return normal.Unitize()&&normal.Z>1e-6;
  }
  public bool Evaluate(Point3d source,out Point3d p){p=source;if(Settings.SurfaceMode==0)return p.IsValid;
   Point3d g;Vector3d n;if(!Surface(source,out g,out n))return false;p=g+n*(Settings.SurfaceOffsetM*Settings.Unit);return true;
  }
  public Mesh Cell(PointRecord r,Point3d evaluated){
   double u=Settings.Unit;var m=new Mesh();var a=ToLocal(r.Original);var b=ToLocal(evaluated);double dx=b.X-a.X,dy=b.Y-a.Y;
   if(Input.UsePoints){double half=Settings.GridSpacingM*u*.25;for(int j=0;j<2;j++)for(int i=0;i<2;i++)m.Vertices.Add(evaluated+new Vector3d((i==0?-half:half),(j==0?-half:half),.002*u));m.Faces.AddFace(0,1,3,2);}
   else{
    for(int j=0;j<3;j++)for(int i=0;i<3;i++){
     var q=Plane.PointAt(r.X0+dx+(r.X1-r.X0)*i/2.0,r.Y0+dy+(r.Y1-r.Y0)*j/2.0);
     if(Settings.SurfaceMode==1){Point3d g;Vector3d n;if(!Surface(q,out g,out n))return null;q=g+n*(.002*u);}
     else q+=Vector3d.ZAxis*(Settings.HeightM*u+.002*u);
     m.Vertices.Add(q);
    }
    for(int j=0;j<2;j++)for(int i=0;i<2;i++){int k=j*3+i;m.Faces.AddFace(k,k+1,k+4,k+3);}
   }
   m.Normals.ComputeNormals();return m;
  }
  static List<Point3d> ClipFootprint(Point3d[] triangle,double x0,double y0,double x1,double y1){
   var p=triangle.ToList();for(int k=0;k<4;k++){
    int axis=k/2;double lim=k==0?x0:k==1?x1:k==2?y0:y1;bool low=k%2==0;var src=p;p=new List<Point3d>();if(src.Count==0)return p;var a=src[src.Count-1];
    Func<Point3d,double> coord=q=>axis==0?q.X:q.Y;bool ain=low?coord(a)>=lim:coord(a)<=lim;
    foreach(var b in src){bool bin=low?coord(b)>=lim:coord(b)<=lim;if(bin!=ain){double t=(lim-coord(a))/(coord(b)-coord(a));p.Add(a+(b-a)*t);}if(bin)p.Add(b);a=b;ain=bin;}
   }return p;
  }
  public bool Footprint(PointRecord r,Point3d p){
   if(Input.UsePoints)return false;var a=ToLocal(r.Original);var b=ToLocal(p);double dx=b.X-a.X,dy=b.Y-a.Y;
   var hits=new List<int>();Tree.Search(new BoundingBox(new Point3d(r.X0+dx,r.Y0+dy,-1),new Point3d(r.X1+dx,r.Y1+dy,1)),(sender,e)=>hits.Add(e.Id));
   // Clip in plan but retain local world-Z extents, separately for each obstacle.
   // A roof below terrain or an elevated bridge above the evaluation band is not a collision.
   var cell=p.DistanceToSquared(r.Evaluated)<=Tol*Tol?r.Cell:Cell(r,p);
   var bounds=cell==null?new BoundingBox(p,p):cell.GetBoundingBox(true);bounds.Union(p);
   double z0=bounds.Min.Z-Clearance,z1=bounds.Max.Z+Clearance;
   var ranges=new Dictionary<int,Interval>();double areaTol=Math.Max(Tol*Tol,Math.Pow(Settings.GridSpacingM*Settings.Unit,2)*1e-12);
   foreach(int i in hits){var poly=ClipFootprint(spatialTriangles[i],r.X0+dx,r.Y0+dy,r.X1+dx,r.Y1+dy);double area=0;
    for(int j=0;j<poly.Count;j++){var v=poly[j];var w=poly[(j+1)%poly.Count];area+=v.X*w.Y-w.X*v.Y;}
    if(Math.Abs(area)*.5<=areaTol)continue;
    int key=triangleOwners[i];Interval range;double lo=poly.Min(v=>v.Z),hi=poly.Max(v=>v.Z);
    if(ranges.TryGetValue(key,out range)){lo=Math.Min(lo,range.T0);hi=Math.Max(hi,range.T1);}ranges[key]=new Interval(lo,hi);
   }
   return ranges.Values.Any(v=>v.T0<=z1&&v.T1>=z0);
  }
  public string InvalidReason(PointRecord r,Point3d p){
   if(!p.IsValid)return "Invalid coordinate";
   if(Footprint(r,p))return "Inside obstacle footprint (cell overlap)";
   foreach(var m in Input.Obstacles){var bb=m.GetBoundingBox(true);bb.Inflate(Clearance);if(!bb.Contains(p))continue;
    if(m.IsClosed&&m.IsPointInside(p,Tol,false))return "Inside obstacle";
    var cp=m.ClosestPoint(p);if(cp.DistanceTo(p)<Clearance*.99)return "On or too close to obstacle";
    if(!m.IsClosed){var lines=Rhino.Geometry.Intersect.Intersection.MeshPlane(m,new Plane(p,Vector3d.ZAxis));if(lines!=null){var curves=Curve.JoinCurves(lines.Select(l=>(Curve)new PolylineCurve(l)),Tol*1000);int inside=0;
     foreach(var c in curves){if(!c.IsClosed&&c.PointAtStart.DistanceTo(c.PointAtEnd)<Tol*1000)c.MakeClosed(Tol*1000);if(!c.IsClosed)continue;c.Transform(Transform.PlanarProjection(Plane.WorldXY));if(c.Contains(new Point3d(p.X,p.Y,0),Plane.WorldXY,Tol)!=PointContainment.Outside)inside++;}if(inside%2==1)return "Inside obstacle (closed wall section)";
    }}
   }
   if(Input.Terrain!=null){Point3d g;Vector3d n;if(Surface(p,out g,out n)&&p.Z<g.Z-Epsilon)return "Below terrain surface";}
   return "";
  }
  public bool Relocate(PointRecord r,out Point3d p){
   p=r.Original;var candidates=new List<Point3d>();double cell=Settings.GridSpacingM*Settings.Unit;
   foreach(var mesh in Input.Obstacles){var bb=mesh.GetBoundingBox(true);double margin=Input.UsePoints?Clearance*1.1:cell*.8+Clearance;
    candidates.Add(new Point3d(bb.Min.X-margin,p.Y,p.Z));candidates.Add(new Point3d(bb.Max.X+margin,p.Y,p.Z));candidates.Add(new Point3d(p.X,bb.Min.Y-margin,p.Z));candidates.Add(new Point3d(p.X,bb.Max.Y+margin,p.Z));}
   for(int ring=1;ring<=12;ring++)for(int k=0;k<16;k++){double a=2*Math.PI*k/16;double rad=ring*Math.Max(cell*.6,Clearance*2);candidates.Add(p+new Vector3d(Math.Cos(a)*rad,Math.Sin(a)*rad,0));}
   foreach(var q0 in candidates.OrderBy(q=>q.DistanceTo(r.Original))){Point3d q;if(!Evaluate(q0,out q))continue;
    if(!Input.UsePoints){var xy=ToLocal(q);if(xy.X<0||xy.Y<0||xy.X>Width||xy.Y>Height)continue;}
    if(InvalidReason(r,q)==""&&Cell(r,q)!=null){p=q;return true;}
   }return false;
  }
  public int EstimateCount(){if(Input.UsePoints)return Input.Points.Count;return checked((int)Math.Ceiling(Width/(Settings.GridSpacingM*Settings.Unit))*(int)Math.Ceiling(Height/(Settings.GridSpacingM*Settings.Unit)));}
  public List<PointRecord> Sample(){
   var records=new List<PointRecord>();double grid=Settings.GridSpacingM*Settings.Unit;
   if(Input.UsePoints){for(int i=0;i<Input.Points.Count;i++){var r=new PointRecord{Id=i+1,Original=Input.Points[i],Evaluated=Input.Points[i]};Point3d p;if(!Evaluate(r.Original,out p)){r.Valid=false;r.Reason="Surface projection failed";}else r.Original=r.Evaluated=p;r.Cell=Cell(r,r.Evaluated);records.Add(r);}return records;}
   int nx=(int)Math.Ceiling(Width/grid),ny=(int)Math.Ceiling(Height/grid);
   for(int j=0;j<ny;j++)for(int i=0;i<nx;i++){
    var r=new PointRecord{Id=records.Count+1,X0=i*grid,Y0=j*grid,X1=Math.Min(Width,(i+1)*grid),Y1=Math.Min(Height,(j+1)*grid)};
    var seed=Plane.PointAt((r.X0+r.X1)/2,(r.Y0+r.Y1)/2)+Vector3d.ZAxis*(Settings.HeightM*Settings.Unit);r.Original=r.Evaluated=seed;Point3d q;
    if(Evaluate(seed,out q)){r.Original=r.Evaluated=q;}else{r.Valid=false;r.Reason="Surface projection failed";}
    r.Cell=Cell(r,r.Evaluated);if(r.Cell==null&&r.Valid){r.Valid=false;r.Reason="Surface projection failed (incomplete cell coverage)";}records.Add(r);
   }return records;
  }
 }
}

