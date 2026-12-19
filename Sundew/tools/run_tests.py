import System,traceback
from System import IO
from System.Runtime.Loader import AssemblyLoadContext
try:
 repo=IO.Path.GetFullPath(IO.Path.Combine(IO.Path.GetDirectoryName(__file__),'..'))
 root=IO.Path.Combine(repo,'build','dev')
 report=IO.Path.Combine(repo,'tests','latest.txt')
 context=AssemblyLoadContext('Sundew-tests-'+str(System.Guid.NewGuid()),True)
 def resolve(ctx,name):
  if name.Name.startswith('Sundew'):
   p=IO.Path.Combine(root,name.Name+('.gha' if name.Name=='Sundew' else '.rhp' if name.Name=='Sundew.Rhino' else '.dll'))
   if IO.File.Exists(p):
    stream=IO.MemoryStream(IO.File.ReadAllBytes(p))
    try:return ctx.LoadFromStream(stream)
    finally:stream.Dispose()
  for a in System.AppDomain.CurrentDomain.GetAssemblies():
   if a.GetName().Name==name.Name:return a
  return None
 context.Resolving+=resolve
 for library in ["Sundew.Core.dll","Sundew.Display.dll","Sundew.gha","Sundew.Rhino.rhp"]:
  data=IO.MemoryStream(IO.File.ReadAllBytes(IO.Path.Combine(root,library)))
  try:context.LoadFromStream(data)
  finally:data.Dispose()
 stream=IO.MemoryStream(IO.File.ReadAllBytes(root+'\\Sundew.Tests.dll'))
 assembly=context.LoadFromStream(stream);stream.Dispose()
 previous=System.Console.Out;writer=IO.StringWriter();System.Console.SetOut(writer)
 try:result=assembly.GetType('EngineTests').GetMethod('Run').Invoke(None,None)
 finally:System.Console.SetOut(previous)
 IO.File.WriteAllText(report,writer.ToString()+'\nExit '+str(result))
 context.Resolving-=resolve;context.Unload()
except:IO.File.WriteAllText(report,traceback.format_exc())

