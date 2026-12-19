using System;using System.Drawing;using System.IO;using System.Runtime.InteropServices;
namespace Sundew.Display {public static class Branding {
 static string Name(string mark){switch(mark){case "S":return "study-settings";case "U":return "sunlight-settings";case "R":return "sundew-symbol";case "H":return "heatmap";case "I":return "inspect-point";case "K":return "sky-visualisation";case "D":return "result-data";case "A":return "baseline";case "B":return "compare-designs";case "Z":return "zone-analysis";case "T":return "route-analysis";case "V":return "vegetation-view";case "P":return "basic-study-panel";case "X":return "extension-study-panel";case "E":return "export-results";default:return "sundew-symbol";}}
 public static Stream Asset(string name,bool dark=false){var s=typeof(Branding).Assembly.GetManifestResourceStream("Sundew.Artwork."+(dark?"dark":"light")+"."+name);if(s==null)throw new InvalidOperationException("Missing Sundew artwork: "+name);return s;}
 public static Bitmap Icon(string mark,bool dark=false,int size=24){using(var s=Asset(Name(mark)+"-"+size+".png",dark))using(var image=new Bitmap(s))return new Bitmap(image);}
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr handle);
 public static System.Drawing.Icon WindowIcon(){using(var bitmap=Icon("",false,32)){var handle=bitmap.GetHicon();try{return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone();}finally{DestroyIcon(handle);}}}
}}
