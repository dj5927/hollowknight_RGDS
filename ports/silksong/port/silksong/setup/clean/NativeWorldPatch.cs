// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class NativeWorldPatch {
 const string Env="SILKSONG_WORLD_SIZE", Value="416x260";
 static void Need(bool b,string why){if(!b)throw new InvalidDataException(why);}
 static string Digest(byte[] a)=>Convert.ToHexString(SHA256.HashData(a));
 static string Fingerprint(MethodDefinition f,IEnumerable<Instruction> seq=null) {
   if(!f.HasBody) return "-";
   var list=(seq??f.Body.Instructions).ToArray();
   var idx=list.Select((i,k)=>(i,k)).ToDictionary(p=>p.i,p=>p.k);
   string Index(Instruction i)=>i==null?"end":idx[i].ToString(CultureInfo.InvariantCulture);
   string Op(object o)=>o switch {
      null=>"", Instruction i=>Index(i), Instruction[] aa=>string.Join(",",aa.Select(Index)),
      MemberReference r=>r.FullName, VariableDefinition v=>"V"+v.Index, ParameterDefinition p=>"P"+p.Index,
      _=>Convert.ToString(o,CultureInfo.InvariantCulture)
   };
   return string.Join("|",list.Select(i=>i.OpCode.Code.ToString()+":"+Op(i.Operand)))+
     "#" + string.Join(",",f.Body.Variables.Select(v=>v.VariableType.FullName))+"#"+
     string.Join("|",f.Body.ExceptionHandlers.Select(h=>h.HandlerType+":"+Index(h.TryStart)+":"+Index(h.TryEnd)+":"+Index(h.HandlerStart)+":"+Index(h.HandlerEnd)+":"+Index(h.FilterStart)+":"+h.CatchType?.FullName));
 }
 static MethodReference Ref(TypeReference type,string name,TypeReference result,params TypeReference[] args) {
   var f=new MethodReference(name,result,type){HasThis=false};
   foreach(var a in args) f.Parameters.Add(new ParameterDefinition(a));
   return f;
 }
 static int Main(string[] a) {
   Need(a.Length==2 || (a.Length==3 && a[2]=="--fixture"),"input output [--fixture]");
   var input=Path.GetFullPath(a[0]);var output=Path.GetFullPath(a[1]);Need(input!=output,"distinct files required");
   byte[] baseFile=File.ReadAllBytes(input);
   bool fixture=a.Length==3;
   using var m=ModuleDefinition.ReadModule(new MemoryStream(baseFile,false),new ReaderParameters{InMemory=true});
   var cam=m.GetType("CameraRenderScaled");
   var ap=m.GetType("CameraRenderScaledApply");
   Need(cam!=null && ap!=null,"native scaler or consumer absent");
   var dest=cam.Fields.Single(f=>f.IsStatic && f.Name=="Resolution" && f.FieldType.FullName=="TeamCherry.SharedUtils.ScreenRes");
   var clear=cam.Methods.Single(f=>f.Name=="Clear" && f.IsStatic && f.HasBody);
   var ctor=clear.Body.Instructions.Single(i=>i.OpCode==OpCodes.Newobj && i.Operand is MethodReference r && r.DeclaringType.FullName==dest.FieldType.FullName &&
       r.Parameters.Select(p=>p.ParameterType.MetadataType).SequenceEqual(new[]{MetadataType.Int32,MetadataType.Int32}));
   Need(ctor.Next.OpCode==OpCodes.Stsfld && ctor.Next.Operand==dest && !clear.CustomAttributes.Any(x=>x.AttributeType.Name=="RuntimeInitializeOnLoadMethodAttribute"),
       "unexpected reset route");
   var init=cam.Methods.Single(f=>f.Name==".cctor" && f.IsStatic && f.HasBody);
   var ret=init.Body.Instructions.Last();
   Need(ret.OpCode==OpCodes.Ret && init.Body.Instructions.Count(i=>i.OpCode==OpCodes.Ret)==1 &&
        !init.Body.Instructions.Any(i=>i.Operand is string s && s==Env || i.Operand==ret ||
        (i.Operand is Instruction[] arr && arr.Contains(ret))),"unexpected/previous static init");
   var all=m.GetTypes().SelectMany(x=>x.Methods).ToArray();
   if(!fixture) {
     var preCull=cam.Methods.Single(f=>f.Name=="OnPreCull");
     var consumer=ap.Methods.Single(f=>f.Name=="OnPreRender");
     Need(preCull.Body.Instructions.Any(i=>i.OpCode==OpCodes.Ldsfld && i.Operand==dest) &&
          preCull.Body.Instructions.Any(i=>i.Operand is MethodReference r && r.DeclaringType.FullName==ap.FullName && r.Name=="set_Texture") &&
          preCull.Body.Instructions.Any(i=>i.Operand is MethodReference r && r.DeclaringType.FullName=="UnityEngine.Camera" && r.Name=="set_targetTexture") &&
          consumer.Body.Instructions.Any(i=>i.Operand is MethodReference r && r.DeclaringType.FullName=="UnityEngine.Graphics" && r.Name=="Blit") &&
          consumer.Body.Instructions.Any(i=>i.Operand is MethodReference r && r.DeclaringType.FullName=="UnityEngine.Camera" && r.Name=="get_activeTexture"),
          "not native matched render/consumer route");
     Need(all.SelectMany(f=>f.HasBody?f.Body.Instructions.AsEnumerable():Enumerable.Empty<Instruction>()).Count(i=>i.OpCode==OpCodes.Stsfld && i.Operand is FieldReference r && r.FullName==dest.FullName)==1,"other static resolution writers found");
   }
   var signatures=all.GroupBy(f=>f.FullName).ToDictionary(g=>g.Key,g=>new Queue<string>(g.Select(f=>Fingerprint(f))));
   var ts=m.TypeSystem;
   var getEnv=Ref(new TypeReference("System","Environment",m,ts.CoreLibrary),"GetEnvironmentVariable",ts.String,ts.String);
   var equal=Ref(ts.String,"op_Equality",ts.Boolean,ts.String,ts.String);
   var il=init.Body.GetILProcessor();
   foreach(var inst in new[]{
      Instruction.Create(OpCodes.Ldstr,Env),Instruction.Create(OpCodes.Call,getEnv),
      Instruction.Create(OpCodes.Ldstr,Value),Instruction.Create(OpCodes.Call,equal),
      Instruction.Create(OpCodes.Brfalse,ret),Instruction.Create(OpCodes.Ldc_I4,416),
      Instruction.Create(OpCodes.Ldc_I4,260),Instruction.Create(OpCodes.Newobj,(MethodReference)ctor.Operand),
      Instruction.Create(OpCodes.Stsfld,dest)
   }) il.InsertBefore(ret,inst);
   m.Write(output);

   using var final=ModuleDefinition.ReadModule(output,new ReaderParameters{InMemory=true});
   var pi=final.GetType(cam.FullName).Methods.Single(f=>f.Name==".cctor");
   var guard=pi.Body.Instructions.Single(i=>i.OpCode==OpCodes.Ldstr && i.Operand is string s && s==Env);
   var patch=new List<Instruction>();
   for(Instruction n=guard;n!=null && n.OpCode!=OpCodes.Ret;n=n.Next)patch.Add(n);
   Need(patch.Count==9 && patch[1].Operand is MethodReference ge && ge.FullName=="System.String System.Environment::GetEnvironmentVariable(System.String)" &&
        patch[2].Operand is string mode && mode==Value && patch[3].Operand is MethodReference eq && eq.FullName=="System.Boolean System.String::op_Equality(System.String,System.String)" &&
        patch[4].Operand==pi.Body.Instructions.Last() && (int)patch[5].Operand==416 && (int)patch[6].Operand==260 &&
        patch[7].Operand is MethodReference cn && cn.FullName==((MethodReference)ctor.Operand).FullName && patch[8].Operand is FieldReference rd && rd.FullName==dest.FullName,"written init guard mismatch");
   foreach(var f in final.GetTypes().SelectMany(t=>t.Methods)) {
     Need(signatures.TryGetValue(f.FullName,out var queue) && queue.Count!=0,"extra method "+f.FullName);
     Need(Fingerprint(f, f.FullName==pi.FullName?f.Body.Instructions.Except(patch):null)==queue.Dequeue(),"changed other method "+f.FullName);
   }
   Need(signatures.Values.All(q=>q.Count==0),"missing original method");
   Console.WriteLine("Exact 9-instruction game-native camera initializer only. Stock OnPreCull, blit, font, lower UI and background-sharp unchanged.");
   Console.WriteLine("SHA256 "+Digest(File.ReadAllBytes(output)));
   return 0;
 }
}

