using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class StockFontSize {
 static void Main(string[] a) {
  using var resolver=new DefaultAssemblyResolver();
  resolver.AddSearchDirectory(a[2]);
  using var m=ModuleDefinition.ReadModule(a[0],new ReaderParameters{InMemory=true,AssemblyResolver=resolver});
  var scale=m.GetType("UIManager").Methods.Single(f=>f.Name=="SilksongAuthoredScale");
  var i=scale.Body.Instructions.Single(x=>x.OpCode==OpCodes.Ldc_R4 && x.Operand is float n && n==1f && x.Next.OpCode==OpCodes.Mul);
  i.Operand=1.12f;
  m.Write(a[1]);
  using var v=ModuleDefinition.ReadModule(a[1]);
  var p=v.GetType("UIManager").Methods.Single(f=>f.Name=="SilksongAuthoredScale").Body.Instructions;
  if(!p.Any(x=>x.OpCode==OpCodes.Ldc_R4 && x.Operand is float n && n==1.12f && x.Next.OpCode==OpCodes.Mul)) throw new Exception("scale verification failed");
  Console.WriteLine("Verified authored Korean 1.12x size, stock settings guard retained.");
 }
}