// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class InjectDirectBackbuffer {
 static void Need(bool a,string m){if(!a)throw new InvalidDataException(m);}
 static string Hash(byte[] a)=>Convert.ToHexString(SHA256.HashData(a));
 static bool Is(Instruction i,string type,string method)=>i.Operand is MethodReference r&&r.DeclaringType.FullName==type&&r.Name==method;
 static string Finger(MethodDefinition f) {
  if(!f.HasBody)return "-";
  var map=f.Body.Instructions.Select((x,i)=>(x,i)).ToDictionary(p=>p.x,p=>p.i);
  string A(Instruction i)=>i==null?"end":map[i].ToString(CultureInfo.InvariantCulture);
  string Op(object o)=>o switch { null=>"",Instruction i=>A(i),Instruction[] a=>string.Join(",",a.Select(A)),
   MemberReference m=>m.FullName,VariableDefinition v=>"V"+v.Index,ParameterDefinition p=>"P"+p.Index,_=>Convert.ToString(o,CultureInfo.InvariantCulture)};
  return string.Join("|",f.Body.Instructions.Select(i=>i.OpCode.Code.ToString()+":"+Op(i.Operand)))+"#"+
   string.Join(",",f.Body.Variables.Select(v=>v.VariableType.FullName))+"#"+
   string.Join("|",f.Body.ExceptionHandlers.Select(h=>h.HandlerType+":"+A(h.TryStart)+":"+A(h.TryEnd)+":"+A(h.HandlerStart)+":"+A(h.HandlerEnd)+":"+A(h.FilterStart)+":"+h.CatchType?.FullName));
 }

 static TypeDefinition Clone(ModuleDefinition dst,TypeDefinition t) {
  Need(t!=null && !t.HasNestedTypes && !t.HasGenericParameters && t.Methods.All(m=>m.IsStatic && !m.HasGenericParameters),"unexpected compiled helper shape");
  var nt=new TypeDefinition(t.Namespace,t.Name,t.Attributes,dst.ImportReference(t.BaseType));dst.Types.Add(nt);
  var fields=new Dictionary<string,FieldDefinition>();
  foreach(var f in t.Fields){
   var nf=new FieldDefinition(f.Name,f.Attributes,dst.ImportReference(f.FieldType));nt.Fields.Add(nf);fields.Add(f.FullName,nf);
  }
  var methods=new Dictionary<string,MethodDefinition>();
  foreach(var f in t.Methods){
   var nf=new MethodDefinition(f.Name,f.Attributes,dst.ImportReference(f.ReturnType));nt.Methods.Add(nf);methods.Add(f.FullName,nf);
   foreach(var p in f.Parameters)nf.Parameters.Add(new ParameterDefinition(p.Name,p.Attributes,dst.ImportReference(p.ParameterType)));
  }
  foreach(var f in t.Methods){
   var nf=methods[f.FullName];
   nf.Body.InitLocals=f.Body.InitLocals;nf.Body.MaxStackSize=f.Body.MaxStackSize;
   foreach(var v in f.Body.Variables)nf.Body.Variables.Add(new VariableDefinition(dst.ImportReference(v.VariableType)));
   var instructions=new Dictionary<Instruction,Instruction>();
   foreach(var i in f.Body.Instructions){
    var ni=Instruction.Create(OpCodes.Nop);ni.OpCode=i.OpCode;nf.Body.Instructions.Add(ni);instructions.Add(i,ni);
   }
   Instruction I(Instruction i)=>i==null?null:instructions[i];
   object Map(object op)=>op switch {
    null=>null,Instruction i=>I(i),Instruction[] aa=>aa.Select(I).ToArray(),
    MethodReference r=>methods.TryGetValue(r.FullName,out var localMethod)?localMethod:dst.ImportReference(r),
    FieldReference r=>fields.TryGetValue(r.FullName,out var localField)?localField:dst.ImportReference(r),
    TypeReference r=>dst.ImportReference(r),VariableDefinition v=>nf.Body.Variables[v.Index],ParameterDefinition p=>nf.Parameters[p.Index],
    string or int or long or sbyte or byte or float or double=>op,
    _=>throw new InvalidDataException("unexpected helper operand "+op.GetType().FullName)
   };
   foreach(var i in f.Body.Instructions)I(i).Operand=Map(i.Operand);
   foreach(var eh in f.Body.ExceptionHandlers)
    nf.Body.ExceptionHandlers.Add(new ExceptionHandler(eh.HandlerType){TryStart=I(eh.TryStart),TryEnd=I(eh.TryEnd),HandlerStart=I(eh.HandlerStart),HandlerEnd=I(eh.HandlerEnd),FilterStart=I(eh.FilterStart),CatchType=eh.CatchType==null?null:dst.ImportReference(eh.CatchType)});
   Need(Finger(nf)==Finger(f),"transplant logic changed in "+f.FullName);
  }
  return nt;
 }

 static void Main(string[] args) {
  Need(args.Length==3 || (args.Length==4 && args[3]=="--fixture"),"guarded-input helper output [--fixture]");
  var input=Path.GetFullPath(args[0]);var output=Path.GetFullPath(args[2]);
  Need(input!=output,"distinct input and output required");
  byte[] data=File.ReadAllBytes(input);
  bool fixture=args.Length==4;
  using var dst=ModuleDefinition.ReadModule(new MemoryStream(data,false),new ReaderParameters{InMemory=true});
  using var src=ModuleDefinition.ReadModule(args[1],new ReaderParameters{InMemory=true});
  var t=src.GetType("RgdsDirectBackbuffer");
  Need(dst.GetType("RgdsDirectBackbuffer")==null,"helper already installed");
  var apply=dst.GetType("CameraRenderScaledApply");
  var safe=apply.Methods.Single(f=>f.Name=="RgdsTryNativeBlit");
  var fails=dst.GetType("CameraRenderScaled").Methods.Single(f=>f.Name=="RgdsFallbackNativeWorld");
  var old=dst.GetTypes().SelectMany(x=>x.Methods).Where(f=>f.FullName!=safe.FullName).GroupBy(f=>f.FullName).ToDictionary(g=>g.Key,g=>new Queue<string>(g.Select(Finger)));
  var helper=Clone(dst,t);var copy=helper.Methods.Single(f=>f.Name=="Copy"&&f.Parameters.Count==2&&f.ReturnType.MetadataType==MetadataType.String);
  var p=safe.Body.Instructions;
  var main=p.Single(i=>Is(i,"UnityEngine.Camera","get_main"));
  var redirect=p.Single(i=>i.OpCode==OpCodes.Brfalse && i.Operand==main);
  var start=p.Skip(p.IndexOf(main)).First(i=>i.OpCode==OpCodes.Brfalse).Operand as Instruction;
  Need(start!=null&&start.OpCode==OpCodes.Ldarg_0&&Is(start.Next,"UnityEngine.Texture","get_width"),"source validation anchor mismatch");
  var last=p.Skip(p.IndexOf(main)).TakeWhile(i=>i!=start).ToArray();
  Need(last.Length==9 && Is(last[6],"UnityEngine.Camera","get_targetTexture"),"implicit target block does not match version");
  var prevWarning=p.Single(i=>i.OpCode==OpCodes.Ldstr&&(string)i.Operand=="[r36-scale] fallback=implicit-main-target");
  var activeBlit=p.Where(i=>Is(i,"UnityEngine.Graphics","Blit")).ToArray();
  Need(activeBlit.Length==2 && activeBlit[0].Previous.OpCode==OpCodes.Ldarg_1 &&
      activeBlit[0].Next.OpCode==OpCodes.Ldsfld,"checked/stock blit structure changed");

  redirect.Operand=start;
  var el=safe.Body.GetILProcessor();
  foreach(var i in last)el.Remove(i);
  el.Remove(prevWarning.Next);el.Remove(prevWarning);
  var checkedCall=activeBlit[0];
  var success=Instruction.Create(OpCodes.Pop);
  var next=checkedCall.Next;
  checkedCall.Operand=copy;
  foreach(var i in new[]{Instruction.Create(OpCodes.Dup),Instruction.Create(OpCodes.Brfalse,success),
    Instruction.Create(OpCodes.Call,fails),Instruction.Create(OpCodes.Ret),success})
   el.InsertBefore(next,i);
  dst.Write(output);

  using var verify=ModuleDefinition.ReadModule(output,new ReaderParameters{InMemory=true});
  var vsafe=verify.GetType(apply.FullName).Methods.Single(f=>f.Name==safe.Name);
  var vh=verify.GetType(helper.FullName);
  Need(vh.Fields.Count==t.Fields.Count && vh.Methods.Count==t.Methods.Count &&
   vh.Methods.All(f=>Finger(f)==Finger(t.Methods.Single(x=>x.FullName==f.FullName))),"helper transplant not exact after re-open");
  var q=vsafe.Body.Instructions;
  var active=q.Single(i=>Is(i,vh.FullName,"Copy"));
  Need(active.Previous.OpCode==OpCodes.Ldarg_1&&active.Next.OpCode==OpCodes.Dup&&Is(active.Next.Next.Next,"CameraRenderScaled",fails.Name)&&
       q.Count(i=>Is(i,"UnityEngine.Graphics","Blit"))==1&&!q.Any(i=>Is(i,"UnityEngine.Camera","get_main")),
       "checked path or plain stock copy not preserved");
  Need(!verify.AssemblyReferences.Any(r=>r.Name==src.Assembly.Name.Name),"helper dependency left");
  var k=vh.Methods.Single(f=>f.Name=="Copy");
  var blits=k.Body.Instructions.Where(i=>Is(i,"UnityEngine.Graphics","Blit")).Select(i=>(MethodReference)i.Operand).ToArray();
  Need(blits.Length==2 && blits.Count(f=>f.Parameters.Count==3 && f.Parameters[1].ParameterType.FullName=="UnityEngine.Material")==1,
    "direct path does not use exact material-only blit");
  Need(k.Body.ExceptionHandlers.Count(h=>h.HandlerType==ExceptionHandlerType.Finally)==2,"target restore handlers absent");
  foreach(var f in verify.GetTypes().Where(x=>x.FullName!=vh.FullName).SelectMany(x=>x.Methods).Where(x=>x.FullName!=vsafe.FullName)){
   Need(old.TryGetValue(f.FullName,out var queue)&&queue.Count!=0&&queue.Dequeue()==Finger(f),"unrelated method differs "+f.FullName);
  }
  Need(old.Values.All(x=>x.Count==0),"missing original method");
  Console.WriteLine("Only guarded blit branch and one local helper changed; native cull/initializer, authored 1.3x and background renderer identical.");
  Console.WriteLine("SHA256 "+Hash(File.ReadAllBytes(output)));
 }
}

