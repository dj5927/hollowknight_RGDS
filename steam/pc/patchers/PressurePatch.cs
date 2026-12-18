using System;using System.Linq;using Mono.Cecil;using Mono.Cecil.Cil;
class P {
 static void Main(string[] a){
 using var res=new DefaultAssemblyResolver();res.AddSearchDirectory(a[2]);
 using var m=ModuleDefinition.ReadModule(a[0],new ReaderParameters{InMemory=true,AssemblyResolver=res});
 var t=m.GetType("SceneLoad");var pressure=t.Methods.Single(x=>x.Name=="IsClearMemoryRequired"&&x.IsStatic&&x.Parameters.Count==0);
 var zero=pressure.Body.Instructions.Single(x=>x.OpCode==OpCodes.Ldc_I4_0&&x.Next.OpCode==OpCodes.Ret);
 if(!pressure.Body.Instructions.Any(x=>x.Operand is MethodReference v&&v.Name=="GetEstimateAllocatableMemoryMB"))throw new Exception("Unexpected stock hook.");
 var factory=t.Methods.Single(x=>x.Name=="TryClearMemory"&&x.IsStatic&&x.Parameters.Count==2);
 var core=m.TypeSystem.CoreLibrary;
 TypeReference D(string n)=>new TypeReference("System",n,m,core);
 var f=new GenericInstanceType(D("Func"+(char)96+"1"));
 f.ElementType.GenericParameters.Add(new GenericParameter("TResult",f.ElementType));
 f.GenericArguments.Add(m.TypeSystem.Boolean);
 var fInvoke=new MethodReference("Invoke",f.ElementType.GenericParameters[0],f){HasThis=true};
 var action=D("Action");var aInvoke=new MethodReference("Invoke",m.TypeSystem.Void,action){HasThis=true};
 var check=new FieldDefinition("SilksongPressureCheck",FieldAttributes.Public|FieldAttributes.Static,f);
 var mark=new FieldDefinition("SilksongPressureMarked",FieldAttributes.Public|FieldAttributes.Static,action);
 t.Fields.Add(check);t.Fields.Add(mark);
 var il=pressure.Body.GetILProcessor();
 var invoke=Instruction.Create(OpCodes.Callvirt,fInvoke);var ret=Instruction.Create(OpCodes.Ret);
 zero.OpCode=OpCodes.Ldsfld;zero.Operand=check;
 var tail=zero;
 foreach(var i in new[]{Instruction.Create(OpCodes.Dup),Instruction.Create(OpCodes.Brtrue,invoke),
    Instruction.Create(OpCodes.Pop),Instruction.Create(OpCodes.Ldc_I4_0),Instruction.Create(OpCodes.Ret),invoke,ret}) {
    il.InsertAfter(tail,i);tail=i;
 }
 // Preserve actual stock coroutine scheduling; only record it at entry.
 var fil=factory.Body.GetILProcessor();var first=factory.Body.Instructions[0];
 var call=Instruction.Create(OpCodes.Callvirt,aInvoke);
 foreach(var i in new[]{Instruction.Create(OpCodes.Ldsfld,mark),Instruction.Create(OpCodes.Dup),
    Instruction.Create(OpCodes.Brtrue,call),Instruction.Create(OpCodes.Pop),Instruction.Create(OpCodes.Br,first),call})fil.InsertBefore(first,i);
 m.Write(a[1]);
 using var v=ModuleDefinition.ReadModule(a[1]);
 var st=v.GetType("SceneLoad");
 if(st.Fields.Count(x=>x.Name.StartsWith("SilksongPressure"))!=2 ||
    !st.Methods.Single(x=>x.Name=="IsClearMemoryRequired").Body.Instructions.Any(x=>x.Operand is FieldReference f2&&f2.Name==check.Name) ||
    !st.Methods.Single(x=>x.Name=="TryClearMemory").Body.Instructions.Any(x=>x.Operand is FieldReference f3&&f3.Name==mark.Name))throw new Exception("Hook verification failed");
 Console.WriteLine("Stock memory checks preserved; pressure fallback + cleanup notification verified.");
 }
}