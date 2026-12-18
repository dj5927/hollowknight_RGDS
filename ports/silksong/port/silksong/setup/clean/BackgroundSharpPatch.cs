// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class BackgroundSharpPatch {
 const string Env="SILKSONG_FX_PROFILE", Mode="background-sharp", Hook="SilksongDisableDynamicBackgroundBlur", Once="SilksongBackgroundSharpLogged";
 static void Need(bool v,string message){if(!v) throw new InvalidDataException(message);}
 static string Hex(byte[] v)=>Convert.ToHexString(SHA256.HashData(v));
 static bool Call(Instruction i,string type,string name)=>i.Operand is MethodReference r && r.DeclaringType.FullName==type && r.Name==name;
 static bool AddComponent(Instruction i,string arg)=>i.Operand is GenericInstanceMethod r && r.ElementMethod.DeclaringType.FullName=="UnityEngine.GameObject" && r.ElementMethod.Name=="AddComponent" && r.ElementMethod.Parameters.Count==0 && r.GenericArguments.Count==1 && r.GenericArguments[0].FullName==arg;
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
 static MethodReference Ref(TypeReference type,string name,TypeReference result,bool instance,params TypeReference[] args) {
   var f=new MethodReference(name,result,type){HasThis=instance};
   foreach(var a in args)f.Parameters.Add(new ParameterDefinition(a));
   return f;
 }
 static int Main(string[] args) {
   Need(args.Length==2 || (args.Length==3 && args[2]=="--fixture"),"input output [--fixture]");
   var src=Path.GetFullPath(args[0]);var dst=Path.GetFullPath(args[1]);Need(src!=dst,"distinct paths required");
   byte[] before=File.ReadAllBytes(src);
   bool fixture=args.Length==3;
   using var m=ModuleDefinition.ReadModule(new MemoryStream(before,false),new ReaderParameters{InMemory=true});
   var t=m.GetType("LightBlurredBackground");
   var effect=m.GetType("LightBlur");
   Need(t!=null && effect!=null && !t.Methods.Any(f=>f.Name==Hook) && !t.Fields.Any(f=>f.Name==Once),"wrong type or already patched");
   var method=t.Methods.Single(f=>f.Name=="OnEnable");
   var p=method.Body.Instructions;
   var light=t.Fields.Single(f=>f.Name=="lightBlur" && f.IsPrivate && f.FieldType.FullName=="LightBlur");
   var cam=t.Fields.Single(f=>f.Name=="backgroundCamera" && f.IsPrivate && f.FieldType.FullName=="UnityEngine.Camera");
   var bgAdd=p.Single(i=>AddComponent(i,"LightBlur"));
   var camAdd=p.Single(i=>AddComponent(i,"UnityEngine.Camera"));
   var freshGo=p.Single(i=>i.OpCode==OpCodes.Ldstr && (string)i.Operand=="BlurCamera");
   var setter=p.Single(i=>Call(i,"LightBlur","set_PassGroupCount"));
   Need(bgAdd.Next.OpCode==OpCodes.Stfld && bgAdd.Next.Operand==light &&
         camAdd.Next.OpCode==OpCodes.Stfld && camAdd.Next.Operand==cam &&
         bgAdd.Previous.OpCode==OpCodes.Ldloc_0 && camAdd.Previous.OpCode==OpCodes.Ldloc_0 &&
         freshGo.Next.OpCode==OpCodes.Newobj && freshGo.Next.Next.OpCode==OpCodes.Stloc_0 &&
         setter.Previous.Previous.Previous.OpCode==OpCodes.Ldfld && setter.Previous.Previous.Previous.Operand==light &&
         p.IndexOf(setter)>p.IndexOf(bgAdd) && p.Any(i=>Call(i,"LightBlurredBackground","OnBlurPlanesChanged")),
         "no verified private dynamic light effect ownership");
   var all=m.GetTypes().SelectMany(x=>x.Methods).ToArray();
   var signatures=all.GroupBy(f=>f.FullName).ToDictionary(g=>g.Key,g=>new Queue<string>(g.Select(f=>Fingerprint(f))));
   var setEnabled=(MethodReference)effect.Methods.Single(f=>f.Name=="OnRenderImage").Body.Instructions.First(i=>Call(i,"UnityEngine.Behaviour","set_enabled")).Operand;
   var getEnabled=Ref(setEnabled.DeclaringType,"get_enabled",m.TypeSystem.Boolean,true);
   var envType=new TypeReference("System","Environment",m,m.TypeSystem.CoreLibrary);
   var getEnv=Ref(envType,"GetEnvironmentVariable",m.TypeSystem.String,false,m.TypeSystem.String);
   var equals=Ref(m.TypeSystem.String,"op_Equality",m.TypeSystem.Boolean,false,m.TypeSystem.String,m.TypeSystem.String);
   var hook=new MethodDefinition(Hook,MethodAttributes.Private|MethodAttributes.Static|MethodAttributes.HideBySig,m.TypeSystem.Void);
   hook.Parameters.Add(new ParameterDefinition("blur",ParameterAttributes.None,effect));
   t.Methods.Add(hook);
   var il=hook.Body.GetILProcessor();
   var stop=Instruction.Create(OpCodes.Ret);
   foreach(var i in new[] {
     Instruction.Create(OpCodes.Ldstr,Env),Instruction.Create(OpCodes.Call,getEnv),Instruction.Create(OpCodes.Ldstr,Mode),Instruction.Create(OpCodes.Call,equals),Instruction.Create(OpCodes.Brfalse,stop),
     Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Brfalse,stop),
     Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Callvirt,getEnabled),Instruction.Create(OpCodes.Brfalse,stop),
     Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldc_I4_0),Instruction.Create(OpCodes.Callvirt,setEnabled),
     stop
   }) il.Append(i);
   var body=method.Body.GetILProcessor();
   var target=setter.Next;
   foreach(var i in new[]{Instruction.Create(OpCodes.Ldarg_0),Instruction.Create(OpCodes.Ldfld,light),Instruction.Create(OpCodes.Call,hook)})
      body.InsertBefore(target,i);
   m.Write(dst);

   using var verify=ModuleDefinition.ReadModule(dst,new ReaderParameters{InMemory=true});
   var vt=verify.GetType(t.Name);
   var fresh=vt.Methods.Single(f=>f.Name==Hook);
   var ve=vt.Methods.Single(f=>f.Name=="OnEnable");
   var vc=ve.Body.Instructions.Single(i=>Call(i,t.Name,Hook));
   Need(vc.Previous.OpCode==OpCodes.Ldfld && vc.Previous.Operand is FieldReference b && b.Name==light.Name &&
      vc.Previous.Previous.OpCode==OpCodes.Ldarg_0 && Call(vc.Previous.Previous.Previous,"LightBlur","set_PassGroupCount"),"written hook not adjacent to exact LightBlur assignment");
   var hookBody=fresh.Body.Instructions;
   Need(hookBody.Count==14 && hookBody[0].Operand is string env && env==Env && hookBody[2].Operand is string mode && mode==Mode &&
      Call(hookBody[12],"UnityEngine.Behaviour","set_enabled") && hookBody[11].OpCode==OpCodes.Ldc_I4_0 ,"unexpected helper");
   var skip=new[]{vc.Previous.Previous,vc.Previous,vc};
   foreach(var f in verify.GetTypes().SelectMany(x=>x.Methods).Where(f=>f.FullName!=fresh.FullName)){
     Need(signatures.TryGetValue(f.FullName,out var matching) && matching.Count!=0,"unexpected extra method "+f.FullName);
     var old=matching.Dequeue();
     Need(Fingerprint(f,f.FullName==ve.FullName?f.Body.Instructions.Except(skip):null)==old,"other method differed "+f.FullName);
   }
   Need(signatures.Values.All(q=>q.Count==0),"method removal");
   Console.WriteLine("Exact OnEnable insertion verified; every original method otherwise unchanged, one quiet helper added.");
   Console.WriteLine("SHA256 "+Hex(File.ReadAllBytes(dst)));
   return 0;
 }
}



