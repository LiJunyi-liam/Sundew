using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Geometry;

namespace Sundew.Core.Legacy {
 public class Settings {
  public int SurfaceMode=0, ModelUnits=1, RayCount=256, Method=0, RayPattern=1;
  public double GridSpacingM=2, HeightM=1.5, SurfaceOffsetM=0, MaxDistanceM=0;
  public bool AutoRelocate=false;
  public double Unit {get{return ModelUnits==1?1000:1;}}
  public string Units {get{return ModelUnits==1?"Millimetres":"Metres";}}
  public string Metric {get{return Method==2?"Sky Exposure":"SVF";}}
  public string MethodLabel {get{return Method==0?"SVF | uniform solid-angle rays, sum(V*cos)/sum(cos)":Method==1?"SVF | cosine-distributed rays, visible/N":"Sky Exposure | uniform solid-angle rays, visible/N";}}
  public Settings Copy(){return (Settings)MemberwiseClone();}
  public void Validate(){
   if(SurfaceMode<0||SurfaceMode>1||ModelUnits<0||ModelUnits>1||Method<0||Method>2||RayPattern<0||RayPattern>1)throw new ArgumentException("Choose a valid sampling mode, metric and model units.");
   if(!Finite(GridSpacingM)||GridSpacingM<=0||!Finite(HeightM)||HeightM<0||!Finite(SurfaceOffsetM)||SurfaceOffsetM<0||!Finite(MaxDistanceM)||MaxDistanceM<0)throw new ArgumentException("Grid spacing must be positive; height, offset and maximum distance must be nonnegative metres.");
   if(RayCount<8||RayCount>8192)throw new ArgumentException("Sky-ray resolution must be 8 to 8192 rays per point.");
  }
  public static bool Finite(double x){return !double.IsNaN(x)&&!double.IsInfinity(x);}
  public string Key(){return string.Join("|",new[]{SurfaceMode.ToString(),ModelUnits.ToString(),RayCount.ToString(),Method.ToString(),RayPattern.ToString(),GridSpacingM.ToString("R",CultureInfo.InvariantCulture),HeightM.ToString("R",CultureInfo.InvariantCulture),SurfaceOffsetM.ToString("R",CultureInfo.InvariantCulture),MaxDistanceM.ToString("R",CultureInfo.InvariantCulture),AutoRelocate.ToString()});}
 }
 public class Inputs {
  public List<Mesh> Obstacles=new List<Mesh>(); public Mesh Terrain; public Curve Boundary;
  public List<Point3d> Points=new List<Point3d>(); public bool UsePoints=false;
  public Inputs Copy(){return new Inputs{Obstacles=Obstacles.Select(m=>m.DuplicateMesh()).ToList(),Terrain=Terrain==null?null:Terrain.DuplicateMesh(),Boundary=Boundary==null?null:Boundary.DuplicateCurve(),Points=new List<Point3d>(Points),UsePoints=UsePoints};}
  public string Key(Settings s){return s.Key()+"|"+UsePoints+"|"+(Boundary==null?"none":Boundary.DataCRC(0).ToString())+"|"+(Terrain==null?"none":Terrain.DataCRC(0).ToString())+"|"+string.Join(",",Obstacles.Select(m=>m.DataCRC(0).ToString()))+"|"+string.Join(";",Points.Select(p=>p.X.ToString("R",CultureInfo.InvariantCulture)+","+p.Y.ToString("R",CultureInfo.InvariantCulture)+","+p.Z.ToString("R",CultureInfo.InvariantCulture)));}
  public static List<Mesh> Meshes(IEnumerable<object> values){
   var list=new List<Mesh>();if(values==null)return list;
   foreach(object obj in values){object value=obj;var prop=value==null?null:value.GetType().GetProperty("Value");if(prop!=null)value=prop.GetValue(value,null);
    Mesh m=value as Mesh;Brep b=value as Brep;Extrusion e=value as Extrusion;Surface surf=value as Surface;
    if(e!=null)b=e.ToBrep();else if(surf!=null)b=surf.ToBrep();
    if(m!=null){if(!m.IsValid||m.Faces.Count==0)throw new ArgumentException("An obstruction mesh is invalid or empty.");list.Add(m.DuplicateMesh());}
    else if(b!=null){var pieces=Mesh.CreateFromBrep(b,MeshingParameters.Default);if(pieces==null||pieces.Length==0)throw new ArgumentException("An obstruction could not be meshed.");var joined=new Mesh();foreach(var p in pieces)joined.Append(p);list.Add(joined);}
    else throw new ArgumentException("Obstructions must be valid meshes, Breps, extrusions or surfaces.");
   }return list;
  }
 }
 public class PointRecord {
  public int Id;public Point3d Original,Evaluated;public bool Valid=true,Relocated=false,Computed=false;public string Reason="";
  public double? Value;public double[] Distances;public Mesh Cell;public double X0,Y0,X1,Y1;
 }
 public class AnalysisResult {
  public List<PointRecord> Records=new List<PointRecord>();public Settings Settings;public Inputs Input;
  public Vector3d[] Directions;public double[] Weights;public string Fingerprint,Status="Running",Error="";public double ElapsedSeconds;
  public DateTime StartedUtc=DateTime.UtcNow;public bool Outdated;public int RayRuns=1;
  public int ValidCount{get{return Records.Count(p=>p.Valid&&p.Value.HasValue);}}
  public int InvalidCount{get{return Records.Count(p=>!p.Valid);}}
  public int RelocatedCount{get{return Records.Count(p=>p.Relocated);}}
  public int PendingCount{get{return Records.Count(p=>p.Valid&&!p.Computed);}}
  public double[] Values{get{return Records.Where(p=>p.Valid&&p.Value.HasValue).Select(p=>p.Value.Value).OrderBy(x=>x).ToArray();}}
  public string EffectiveStatus{get{return Outdated?"Outdated ("+Status+")":Status;}}
  public string Summary(){var v=Values;string stats=v.Length==0?"No valid numerical results.":string.Format(CultureInfo.InvariantCulture,"Min {0:F6} | Max {1:F6} | Mean {2:F6} | Median {3:F6}",v[0],v[v.Length-1],v.Average(),v.Length%2==1?v[v.Length/2]:(v[v.Length/2-1]+v[v.Length/2])/2);
   return EffectiveStatus+" | "+Settings.MethodLabel+"\nValid results "+ValidCount+" | Invalid "+InvalidCount+" | Relocated "+RelocatedCount+" | Pending "+PendingCount+"\n"+stats+"\nSummary: point-weighted (not area-weighted).\n"+Settings.Units+" geometry; grid "+Settings.GridSpacingM+" m; height "+Settings.HeightM+" m; surface offset "+Settings.SurfaceOffsetM+" m (upward local normal); rays "+Settings.RayCount+"; hemisphere world +Z.\nElapsed "+ElapsedSeconds.ToString("F2")+" s. "+Error;
  }
 }
 public class ProgressInfo {public string Stage="Idle";public int Completed,Total;public double ElapsedSeconds;}
 public class DisplaySettings {
  public bool ShowAll=false,ShowRays=false,ShowHits=true,ShowSkyMap=true,ShowDome=false,ShowHeatmap=true;
  public int PointId=1;public double Scale=1,ColorMin=0,ColorMax=1;public Point3d? SkyMapOrigin;
 }
}

