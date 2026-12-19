using System;
using System.Collections.Generic;
using Rhino.Geometry;

namespace Sundew.Core.Legacy {
 // Exact-XY fallback for vertical MeshRay misses at terrain triangle boundaries.
 // Only existing triangle coverage is accepted: no nearest-point gap filling.
 public sealed class TerrainProjection {
  readonly List<Point3d[]> triangles=new List<Point3d[]>();
  readonly RTree tree=new RTree();
  readonly double tolerance;
  public TerrainProjection(Mesh terrain,double unit){
   tolerance=1e-9*unit;
   using(var mesh=terrain.DuplicateMesh()){
    mesh.Faces.ConvertQuadsToTriangles();
    foreach(var f in mesh.Faces){
     var a=new Point3d(mesh.Vertices[f.A]);var b=new Point3d(mesh.Vertices[f.B]);var c=new Point3d(mesh.Vertices[f.C]);
     double det=(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
     if(Math.Abs(det)<=1e-18*unit*unit)continue;
     int id=triangles.Count;triangles.Add(new[]{a,b,c});
     tree.Insert(new BoundingBox(new Point3d(Math.Min(a.X,Math.Min(b.X,c.X))-tolerance,Math.Min(a.Y,Math.Min(b.Y,c.Y))-tolerance,-1),new Point3d(Math.Max(a.X,Math.Max(b.X,c.X))+tolerance,Math.Max(a.Y,Math.Max(b.Y,c.Y))+tolerance,1)),id);
    }
   }
  }
  public bool Project(Point3d p,out Point3d ground,out Vector3d normal){
   ground=p;normal=Vector3d.ZAxis;if(!p.IsValid)return false;
   var hits=new List<int>();var q=new Point3d(p.X,p.Y,0);
   tree.Search(new BoundingBox(q,q),(sender,e)=>hits.Add(e.Id));
   double highest=double.NegativeInfinity;Vector3d best=Vector3d.ZAxis;
   foreach(int id in hits){
    var t=triangles[id];var a=t[0];var ab=t[1]-a;var ac=t[2]-a;
    double det=ab.X*ac.Y-ab.Y*ac.X,dx=p.X-a.X,dy=p.Y-a.Y;
    double v=(dx*ac.Y-dy*ac.X)/det,w=(ab.X*dy-ab.Y*dx)/det,u=1-v-w;
    // Dimensionless roundoff allowance, far smaller than modelling tolerances.
    if(u< -1e-12||v< -1e-12||w< -1e-12)continue;
    double z=u*a.Z+v*t[1].Z+w*t[2].Z;
    var n=Vector3d.CrossProduct(ab,ac);if(n.Z<0)n=-n;
    if(!n.Unitize()||n.Z<=1e-6||z<=highest)continue;
    highest=z;best=n;
   }
   if(double.IsNegativeInfinity(highest))return false;
   ground=new Point3d(p.X,p.Y,highest);normal=best;return true;
  }
 }
}
