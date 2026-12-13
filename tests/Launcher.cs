using System;using System.IO;using System.Reflection;using System.Runtime.CompilerServices;using System.Runtime.InteropServices;
public static class Launcher {
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetDllDirectory(string directory);
 [STAThread]public static int Main(){try{string system=@"C:\Program Files\Rhino 8\System";SetDllDirectory(system);AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{string name=new AssemblyName(e.Name).Name+".dll";foreach(string folder in new[]{system+"\\netcore",system,system+"\\..\\Plug-ins\\Grasshopper"}){string file=Path.Combine(folder,name);if(File.Exists(file))return Assembly.LoadFrom(file);}return null;};return Run();}catch(Exception e){Console.WriteLine(e);return 1;}}
 [MethodImpl(MethodImplOptions.NoInlining)]static int Run(){using(var core=new Rhino.Runtime.InProcess.RhinoCore(new[]{"/nosplash","/notemplate"},Rhino.Runtime.InProcess.WindowStyle.NoWindow)){Console.WriteLine("ISOLATED_RHINO_READY "+Rhino.RhinoApp.Version);return EngineTests.Run();}}
}
