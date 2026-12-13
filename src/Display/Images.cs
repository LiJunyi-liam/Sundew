using System;using System.Linq;using System.Drawing;using System.Drawing.Imaging;using System.Drawing.Drawing2D;using System.Globalization;using Rhino.Geometry;using Sundew.Core.Legacy;namespace Sundew.Display {public static class Images {
  public static void PNG(AnalysisResult r,DisplaySettings d,string path,int width,int height,string title,string metric,bool difference,int palette=0){
   Func<double,Color> colour=x=>difference?Palette.Delta(x*2-1):palette==1?Palette.SVF(x):Primitives.Inferno(x);
   if(width<800||height<600||width>12000||height>12000)throw new ArgumentException("PNG dimensions must be 800-12000 by 600-12000 pixels.");
   using(var bitmap=new Bitmap(width,height))using(var g=Graphics.FromImage(bitmap)){
    bitmap.SetResolution(144,144);g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;float fs=width/150f,margin=width*.035f,header=height*.18f,footer=height*.15f,legendWidth=width*.14f;
    using(var font=new Font("Segoe UI",fs))using(var heading=new Font("Segoe UI",fs*1.6f,FontStyle.Bold))using(var small=new Font("Segoe UI",fs*.82f)){
     g.DrawString(string.IsNullOrWhiteSpace(title)?"Sky View Analysis":title,heading,Brushes.Black,margin,margin/2);
     g.DrawString(r.EffectiveStatus+" | "+(metric.Contains("sunlight")?"Direct sunlight interval integration":r.Settings.MethodLabel),font,r.Outdated||r.Status!="Completed"?Brushes.DarkRed:Brushes.Black,margin,margin/2+fs*2.5f);
     g.DrawString("World +Z hemisphere | Top projection | Invalid "+r.InvalidCount+" | Relocated "+r.RelocatedCount,font,Brushes.DimGray,margin,margin/2+fs*4.2f);
     var bb=BoundingBox.Empty;foreach(var p in r.Records.Where(p=>p.Valid&&p.Value.HasValue&&p.Cell!=null))bb.Union(p.Cell.GetBoundingBox(true));if(!bb.IsValid)bb=new BoundingBox(Point3d.Origin,new Point3d(r.Settings.Unit,r.Settings.Unit,0));
     double dx=Math.Max(bb.Max.X-bb.Min.X,r.Settings.Unit),dy=Math.Max(bb.Max.Y-bb.Min.Y,r.Settings.Unit),mapW=width-margin*2-legendWidth,mapH=height-header-footer,scale=Math.Min(mapW/dx,mapH/dy);
     Func<Point3d,PointF> project=p=>new PointF((float)(margin+(mapW-dx*scale)/2+(p.X-bb.Min.X)*scale),(float)(header+(mapH-dy*scale)/2+(bb.Max.Y-p.Y)*scale));
     using(var brush=new SolidBrush(Color.LightGray)){foreach(var m in r.Input.Obstacles)foreach(var face in m.Faces){var verts=face.IsQuad?new[]{face.A,face.B,face.C,face.D}:new[]{face.A,face.B,face.C};g.FillPolygon(brush,verts.Select(i=>project(m.Vertices[i])).ToArray());}}
     foreach(var p in r.Records){if(p.Valid&&p.Value.HasValue&&p.Cell!=null){using(var brush=new SolidBrush(colour((p.Value.Value-d.ColorMin)/(d.ColorMax-d.ColorMin))))foreach(var face in p.Cell.Faces){var verts=face.IsQuad?new[]{face.A,face.B,face.C,face.D}:new[]{face.A,face.B,face.C};g.FillPolygon(brush,verts.Select(i=>project(p.Cell.Vertices[i])).ToArray());}}
     }
     float lx=width-legendWidth,ly=(float)(header+mapH*.1),lh=(float)(mapH*.7),lw=width*.018f;for(int j=0;j<256;j++)using(var brush=new SolidBrush(colour(j/255.0)))g.FillRectangle(brush,lx,ly+lh*(255-j)/256,lw,lh/256+1);
     g.DrawString(metric,font,Brushes.Black,lx-width*.01f,ly-fs*2);for(int j=0;j<=5;j++)g.DrawString((d.ColorMin+(d.ColorMax-d.ColorMin)*j/5).ToString("F2",CultureInfo.InvariantCulture),font,Brushes.Black,lx+lw+fs,ly+lh*(1-j/5f)-fs/2);
     string summary=metric+" | "+r.EffectiveStatus+" | "+r.Settings.Units+" geometry\nWorld +Z reference | Invalid/missing samples omitted\nWeighting: "+(metric.Contains("sunlight")?"Direct sunlight interval integration":r.Settings.MethodLabel);g.DrawString(summary,small,Brushes.Black,new RectangleF(margin,height-footer+fs,width-margin*2,footer-fs));
    }bitmap.Save(path,ImageFormat.Png);
   }
  }

 public static void Sky(AnalysisResult r,PointRecord p,byte[] cats,string path,string metric,double value,string report){
  using(var b=new Bitmap(1400,1000))using(var g=Graphics.FromImage(b))using(var font=new Font("Segoe UI",16))using(var small=new Font("Segoe UI",12)){
   g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawString("P"+p.Id+" | "+metric+" "+value.ToString("F5")+" | "+r.EffectiveStatus,font,Brushes.Black,30,20);
   Color[] colours={Color.FromArgb(40,150,235),Color.FromArgb(35,175,85),Color.FromArgb(215,65,55)};
   for(int i=0;i<r.Directions.Length;i++){var d=r.Directions[i];using(var br=new SolidBrush(colours[cats[i]]))g.FillEllipse(br,395+(float)d.X*350,445-(float)d.Y*350,10,10);}
   for(int alt=0;alt<=60;alt+=30){float rr=(float)(350*Math.Cos(alt*Math.PI/180));g.DrawEllipse(Pens.Gray,400-rr,450-rr,rr*2,rr*2);}
   g.DrawString("N (+Y)",font,Brushes.Black,370,70);g.DrawString("Blue: sky   Green: vegetation   Red: opaque",font,Brushes.Black,80,850);
   g.DrawString(report,small,Brushes.Black,new RectangleF(810,100,560,840));b.Save(path,ImageFormat.Png);
  }
 }
 public static void Route(double[] distances,double[] values,string name,string metric,string path,double ymax=1){
  ymax=Math.Max(.01,ymax);using(var b=new Bitmap(1600,900))using(var g=Graphics.FromImage(b))using(var font=new Font("Segoe UI",18))using(var small=new Font("Segoe UI",14)){
   g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;float left=130,top=110,w=1380,h=610;double length=Math.Max(.01,distances.Length==0?1:distances.Max()),raw=length/5,power=Math.Pow(10,Math.Floor(Math.Log10(raw))),step=new[]{1.0,2,5,10}.First(x=>x*power>=raw)*power,max=Math.Ceiling(length/step)*step;
   g.DrawString(name+" | "+metric+" (0-"+ymax.ToString("G4")+")",font,Brushes.Black,left,35);
   for(int i=0;i<=10;i++){float y=top+h*(1-i/10f);g.DrawLine(i%2==0?Pens.LightGray:Pens.Gainsboro,left,y,left+w,y);if(i%2==0)g.DrawString((i/10.0*ymax).ToString("G3"),small,Brushes.Black,65,y-12);}
   for(int i=0;i<=Math.Round(max/(step/5));i++){float x=left+(float)(i*step/5/max)*w;g.DrawLine(i%5==0?Pens.LightGray:Pens.Gainsboro,x,top,x,top+h);if(i%5==0)g.DrawString((i*step/5).ToString("G4"),small,Brushes.Black,x-15,top+h+20);}
   g.DrawLine(Pens.Black,left,top,left,top+h);g.DrawLine(Pens.Black,left,top+h,left+w,top+h);PointF? prev=null;
   using(var pen=new Pen(Color.DodgerBlue,3)){for(int i=0;i<values.Length;i++){if(double.IsNaN(values[i])){prev=null;float xx=left+(float)(distances[i]/max)*w;g.DrawLine(Pens.Magenta,xx-4,top+h+4,xx+4,top+h+12);continue;}var p=new PointF(left+(float)(distances[i]/max)*w,top+h-(float)(values[i]/ymax)*h);if(prev.HasValue)g.DrawLine(pen,prev.Value,p);prev=p;}}
   g.TranslateTransform(24,700);g.RotateTransform(-90);g.DrawString(metric+" (0-"+ymax.ToString("G4")+")",small,Brushes.Black,0,0);g.ResetTransform();
   g.DrawString("Cumulative route distance (m)",font,Brushes.Black,550,790);g.DrawString("Gaps / magenta marks: missing or invalid samples",small,Brushes.DimGray,left,845);b.Save(path,ImageFormat.Png);
  }
 }
}}
