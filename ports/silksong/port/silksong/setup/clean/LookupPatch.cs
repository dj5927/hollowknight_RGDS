// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

class RoomPatch {
 static void N(bool v,string s){if(!v)throw new InvalidDataException(s);}
 static string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
 static bool Call(Instruction i,string type,string n)=>i!=null && i.Operand is MethodReference r && r.DeclaringType.FullName==type && r.Name==n;
 static string F(MethodDefinition f,ICollection<Instruction> skip=null,Instruction redirect=null){
  if(!f.HasBody)return "-";
  var seq=f.Body.Instructions.Where(i=>skip==null||!skip.Contains(i)).ToArray();
  var map=seq.Select((x,i)=>(x,i)).ToDictionary(p=>p.x,p=>p.i);
  string A(Instruction i)=>i==null?"~":map[skip!=null&&skip.Contains(i)?redirect:i].ToString(CultureInfo.InvariantCulture);
  string O(object o)=>o switch{null=>"",Instruction i=>A(i),Instruction[] a=>string.Join(",",a.Select(A)),MemberReference r=>r.FullName,VariableDefinition v=>"V"+v.Index,ParameterDefinition p=>"P"+p.Index,_=>Convert.ToString(o,CultureInfo.InvariantCulture)};
  return string.Join("|",seq.Select(i=>i.OpCode.Code.ToString()+":"+O(i.Operand)))+"#"+string.Join(",",f.Body.Variables.Select(v=>v.VariableType.FullName))+"#"+string.Join("|",f.Body.ExceptionHandlers.Select(h=>h.HandlerType+":"+A(h.TryStart)+":"+A(h.TryEnd)+":"+A(h.HandlerStart)+":"+A(h.HandlerEnd)+":"+A(h.FilterStart)+":"+h.CatchType?.FullName));
 }
 static void Main(string[] a) {
  N(a.Length>=3 && Path.GetFullPath(a[0])!=Path.GetFullPath(a[2]),"input helper output [--fixture]");
  bool fixture=a.Contains("--fixture");
  using var m=ModuleDefinition.ReadModule(a[0],new ReaderParameters{InMemory=true});
  using var source=ModuleDefinition.ReadModule(a[1],new ReaderParameters{InMemory=true});
  var target=m.GetType("GameManager");var compiler=source.GetType("GameManager");
  var interfaceType=target.NestedTypes.Single(x=>x.Name=="ISceneManualSimulatePhysics");
  N(compiler.NestedTypes.Count==1 && compiler.Methods.Count==3 && compiler.Fields.Count==2,"unexpected compiler-cached or nested methods");
  var callers=target.Methods.Single(x=>x.Name=="SimulateSceneStartPhysics");
  var begin=callers.Body.Instructions.Single(x=>Call(x,"UnityEngine.Object","FindObjectsOfType") && x.Operand is GenericInstanceMethod g && g.GenericArguments.Single().FullName=="UnityEngine.MonoBehaviour");
  var of=begin.Next;var arr=of.Next;var anchor=arr.Next;
  N(Call(of,"System.Linq.Enumerable","OfType")&&Call(arr,"System.Linq.Enumerable","ToArray") &&
    ((GenericInstanceMethod)of.Operand).GenericArguments.Single().FullName==interfaceType.FullName &&
    ((GenericInstanceMethod)arr.Operand).GenericArguments.Single().FullName==interfaceType.FullName &&
    anchor.OpCode.Code.ToString().StartsWith("Stloc"),"exact stock filter sequence absent");
  if(!fixture){
    N(begin.Offset==0x94&&of.Offset==0x99&&arr.Offset==0x9e&&anchor.Offset==0xa3,"stock native call offsets");
    N(callers.Body.Instructions.Count(x=>Call(x,"UnityEngine.Object","FindObjectsOfType"))==2,"another stock lookup?");
  }
  var before=m.GetTypes().SelectMany(x=>x.Methods).GroupBy(x=>x.FullName).ToDictionary(x=>x.Key,x=>new Queue<string>(x.Select(f=>F(f))));
  TypeReference T(TypeReference x) {
    if(x.FullName==interfaceType.FullName)return interfaceType;
    if(x is ArrayType ar) return new ArrayType(T(ar.ElementType),ar.Rank);
    if(x is GenericInstanceType gt) {
      var g=new GenericInstanceType(T(gt.ElementType));foreach(var n in gt.GenericArguments)g.GenericArguments.Add(T(n));return g;
    }
    return m.ImportReference(x);
  }
  var mapField=new Dictionary<string,FieldDefinition>();
  foreach(var f in compiler.Fields) {
    N(f.Name.StartsWith("RgdsLookup",StringComparison.Ordinal)&& !target.Fields.Any(x=>x.Name==f.Name),"field conflict");
    var nf=new FieldDefinition(f.Name,f.Attributes,T(f.FieldType));target.Fields.Add(nf);mapField.Add(f.FullName,nf);
  }
  var mapMethod=new Dictionary<string,MethodDefinition>();
  foreach(var f in compiler.Methods){
    N(f.Name.StartsWith("RgdsLookup",StringComparison.Ordinal)&&f.IsStatic&&!f.HasGenericParameters&&!target.Methods.Any(x=>x.Name==f.Name),"method conflict");
    var nf=new MethodDefinition(f.Name,f.Attributes,T(f.ReturnType));target.Methods.Add(nf);mapMethod.Add(f.FullName,nf);
    foreach(var q in f.Parameters)nf.Parameters.Add(new ParameterDefinition(q.Name,q.Attributes,T(q.ParameterType)));
  }
  MethodReference M(MethodReference mr) {
    if(mapMethod.TryGetValue(mr.FullName,out var local))return local;
    if(mr is GenericInstanceMethod old) {
      var g=new GenericInstanceMethod(m.ImportReference(old.ElementMethod));foreach(var n in old.GenericArguments)g.GenericArguments.Add(T(n));return g;
    }
    if(mr.DeclaringType is GenericInstanceType gt && gt.GenericArguments.Any(x=>x.FullName==interfaceType.FullName)) {
      N(mr.Name==".ctor"&&mr.Parameters.Count==2&&!mr.HasGenericParameters,"unexpected internal-generic operand");
      var nr=new MethodReference(mr.Name,T(mr.ReturnType),T(mr.DeclaringType)){HasThis=mr.HasThis,ExplicitThis=mr.ExplicitThis,CallingConvention=mr.CallingConvention};
      foreach(var p in mr.Parameters)nr.Parameters.Add(new ParameterDefinition(T(p.ParameterType)));
      return nr;
    }
    return m.ImportReference(mr);
  }
  foreach(var src in compiler.Methods){
    var dst=mapMethod[src.FullName];dst.Body.InitLocals=src.Body.InitLocals;dst.Body.MaxStackSize=src.Body.MaxStackSize;
    foreach(var v in src.Body.Variables)dst.Body.Variables.Add(new VariableDefinition(T(v.VariableType)));
    var map=new Dictionary<Instruction,Instruction>();
    foreach(var i in src.Body.Instructions){var n=Instruction.Create(OpCodes.Nop);n.OpCode=i.OpCode;dst.Body.Instructions.Add(n);map.Add(i,n);}
    Instruction I(Instruction i)=>i==null?null:map[i];
    object Map(object op)=>op switch{
     null=>null,Instruction i=>I(i),Instruction[] aa=>aa.Select(I).ToArray(),MethodReference mr=>M(mr),
     FieldReference fr=>mapField.TryGetValue(fr.FullName,out var fr2)?fr2:m.ImportReference(fr),TypeReference tr=>T(tr),
     VariableDefinition v=>dst.Body.Variables[v.Index],ParameterDefinition q=>dst.Parameters[q.Index],string or int or long or sbyte or byte or float or double=>op,
     _=>throw new InvalidDataException(op.GetType().FullName)};
    foreach(var i in src.Body.Instructions)I(i).Operand=Map(i.Operand);
    foreach(var e in src.Body.ExceptionHandlers)dst.Body.ExceptionHandlers.Add(new ExceptionHandler(e.HandlerType){TryStart=I(e.TryStart),TryEnd=I(e.TryEnd),HandlerStart=I(e.HandlerStart),HandlerEnd=I(e.HandlerEnd),FilterStart=I(e.FilterStart),CatchType=e.CatchType==null?null:T(e.CatchType)});
    N(F(src)==F(dst),"transplant changed helper semantics "+src.Name);
  }
  var mode=mapMethod.Values.Single(x=>x.Name=="RgdsLookupMode");
  var measure=mapMethod.Values.Single(x=>x.Name=="RgdsLookupClean");
  var il=callers.Body.GetILProcessor();
  var added=new[]{Instruction.Create(OpCodes.Call,mode),Instruction.Create(OpCodes.Ldc_I4_1),Instruction.Create(OpCodes.Beq,begin),Instruction.Create(OpCodes.Call,measure),Instruction.Create(OpCodes.Br,anchor)};
  // Prior flow into the stock entry must also pass through the selection gate.
  foreach(var i in callers.Body.Instructions) {
    if(i.Operand==begin)i.Operand=added[0];
    if(i.Operand is Instruction[] sw){for(int j=0;j<sw.Length;j++)if(sw[j]==begin)sw[j]=added[0];}
  }
  N(!callers.Body.ExceptionHandlers.Any(h=>h.TryStart==begin||h.TryEnd==begin||h.HandlerStart==begin||h.HandlerEnd==begin||h.FilterStart==begin),"unexpected exception anchor");
  foreach(var i in added)il.InsertBefore(begin,i);
  m.Write(a[2]);
  using var last=ModuleDefinition.ReadModule(a[2],new ReaderParameters{InMemory=true});
  var allowed=mapMethod.Values.Select(v=>v.FullName).ToHashSet();int same=0,patched=0;
  N(!last.AssemblyReferences.Any(r=>r.Name==source.Assembly.Name.Name),"unexpected external helper assembly reference");
  foreach(var f in last.GetTypes().SelectMany(x=>x.Methods)){
   if(allowed.Remove(f.FullName))continue;
   N(before.TryGetValue(f.FullName,out var q)&&q.Count>0,"unexpected method "+f.FullName);
   if(f.FullName==callers.FullName){
     var first=f.Body.Instructions.Single(x=>Call(x,"GameManager","RgdsLookupMode"));
     var by=f.Body.Instructions.SkipWhile(x=>x!=first).Take(5).ToArray();
     var original=by.Last().Next;
     N(by[2].Operand==original&&by[4].Operand==original.Next.Next.Next&&by[1].OpCode==OpCodes.Ldc_I4_1 && Call(by[3],"GameManager","RgdsLookupClean"),"written gate wrong");
     N(F(f,by,original)==q.Dequeue(),"changed prior stock physics instructions");patched++;
   }else {N(F(f)==q.Dequeue(),"changed unrelated method "+f.FullName);same++;}
  }
  N(before.Values.All(x=>x.Count==0)&&allowed.Count==0&&patched==1,"method inventory");
  Console.WriteLine($"{same} exact unrelated methods. Only five gate instructions + three quiet helper methods. SHA {Hash(a[2])}");
 }
}