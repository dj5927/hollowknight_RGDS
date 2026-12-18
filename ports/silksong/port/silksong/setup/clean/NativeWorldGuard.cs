// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
class NativeWorldGuard {
 static void N(bool v,string s){if(!v)throw new InvalidDataException(s);}
 static string H(byte[] a)=>Convert.ToHexString(SHA256.HashData(a));
 static bool Is(Instruction i,string t,string n)=>i.Operand is MethodReference r&&r.DeclaringType.FullName==t&&r.Name==n;
 static string Finger(MethodDefinition f,IEnumerable<Instruction> seq=null) {
  if(!f.HasBody)return "-";
  var l=(seq??f.Body.Instructions).ToArray();var map=l.Select((x,i)=>(x,i)).ToDictionary(p=>p.x,p=>p.i);
  string A(Instruction i)=>i==null?"end":map[i].ToString(CultureInfo.InvariantCulture);
  string Op(object o)=>o switch { null=>"",Instruction i=>A(i),Instruction[] a=>string.Join(",",a.Select(A)),
   MemberReference m=>m.FullName,VariableDefinition v=>"V"+v.Index,ParameterDefinition p=>"P"+p.Index,_=>Convert.ToString(o,CultureInfo.InvariantCulture)};
  return string.Join("|",l.Select(i=>i.OpCode.Code.ToString()+":"+Op(i.Operand)))+"#"+
   string.Join(",",f.Body.Variables.Select(v=>v.VariableType.FullName))+"#"+
   string.Join("|",f.Body.ExceptionHandlers.Select(h=>h.HandlerType+":"+A(h.TryStart)+":"+A(h.TryEnd)+":"+A(h.HandlerStart)+":"+A(h.HandlerEnd)+":"+A(h.FilterStart)+":"+h.CatchType?.FullName));
 }
 static void Main(string[] a) {
  N(a.Length==2||(a.Length==3&&a[2]=="--fixture"),"input output [--fixture]");
  var input=Path.GetFullPath(a[0]);var output=Path.GetFullPath(a[1]);N(input!=output,"distinct paths required");
  byte[] bytes=File.ReadAllBytes(input);bool fixture=a.Length==3;
  using var m=ModuleDefinition.ReadModule(new MemoryStream(bytes,false),new ReaderParameters{InMemory=true});
  var cam=m.GetType("CameraRenderScaled");var ap=m.GetType("CameraRenderScaledApply");var frozen=m.GetType("DisplayFrozenCamera");
  N(cam!=null&&ap!=null&&frozen!=null,"native camera/consumer/freeze absent");
  var first=cam.Methods.Single(f=>f.Name=="OnPreCull");
  var pre=ap.Methods.Single(f=>f.Name=="OnPreRender");
  var cctor=cam.Methods.Single(f=>f.Name==".cctor");var clear=cam.Methods.Single(f=>f.Name=="Clear");
  var source=cam.Fields.Single(f=>f.Name=="camera"&&f.FieldType.FullName=="UnityEngine.Camera");
  var own=cam.Fields.Single(f=>f.Name=="renderTex"&&f.FieldType.FullName=="UnityEngine.RenderTexture");
  var apply=cam.Fields.Single(f=>f.Name=="applyTo"&&f.FieldType.FullName=="CameraRenderScaledApply");
  var forced=cam.Fields.Single(f=>f.Name=="forceFullResolutionV2"&&f.FieldType.MetadataType==MetadataType.Boolean);
  var forceOwn=cam.Methods.Single(f=>f.Name=="get_ForceFullResolution");
  var isFrozen=frozen.Methods.Single(f=>f.IsStatic&&f.Name=="get_IsRendering");
  var active=ap.Methods.Single(f=>f.Name=="get_IsActive");
  var original=pre.Body.Instructions.Single(i=>Is(i,"UnityEngine.Graphics","Blit")&&((MethodReference)i.Operand).Parameters.Count==2);
  N(original.Previous!=null&&Is(original.Previous,"UnityEngine.Camera","get_activeTexture")&&
    !pre.Body.Instructions.Any(i=>i.Operand==original||(i.Operand is Instruction[] arr&&arr.Contains(original))),"unexpected native Blit call");
  var blit=(MethodReference)original.Operand;
  var all=m.GetTypes().SelectMany(t=>t.Methods).ToArray();
  var originalCode=all.GroupBy(f=>f.FullName).ToDictionary(g=>g.Key,g=>new Queue<string>(g.Select(f=>Finger(f))));
  var calls=all.Where(f=>f.HasBody).SelectMany(f=>f.Body.Instructions).Select(i=>i.Operand).OfType<MethodReference>().ToArray();
  MethodReference Find(string t,string n,int k=0)=>calls.First(r=>r.DeclaringType.FullName==t&&r.Name==n&&r.Parameters.Count==k);
  var playing=Find("UnityEngine.Application","get_isPlaying");
  var getTarget=Find("UnityEngine.Camera","get_targetTexture");
  var getMain=Find("UnityEngine.Camera","get_main");
  var alive=Find("UnityEngine.Object","op_Implicit",1);
  var equal=Find("UnityEngine.Object","op_Equality",2);
  var sw=Find("UnityEngine.Screen","get_width");
  var sh=Find("UnityEngine.Screen","get_height");
  var tw=Find("UnityEngine.Texture","get_width");
  var th=Find("UnityEngine.Texture","get_height");
  var warn=Find("UnityEngine.Debug","LogWarning",1);
  var log=Find("UnityEngine.Debug","Log",1);
  var getEnv=(MethodReference)cctor.Body.Instructions.Single(i=>Is(i,"System.Environment","GetEnvironmentVariable")).Operand;
  var equals=(MethodReference)cctor.Body.Instructions.Single(i=>Is(i,"System.String","op_Equality")).Operand;
  var ts=m.TypeSystem;
  var modeField=new FieldDefinition("RgdsNativeWorldMode",FieldAttributes.Private|FieldAttributes.Static,ts.Int32);cam.Fields.Add(modeField);
  var seen=new FieldDefinition("RgdsCheckedBlitLogged",FieldAttributes.Private|FieldAttributes.Static,ts.Boolean);ap.Fields.Add(seen);
  MethodDefinition Add(TypeDefinition t,string n,Mono.Cecil.MethodAttributes v,TypeReference res,params TypeReference[] args) {
   var f=new MethodDefinition(n,v|Mono.Cecil.MethodAttributes.HideBySig,res);
   foreach(var arg in args)f.Parameters.Add(new ParameterDefinition(arg));
   t.Methods.Add(f);return f;
  }
  var mode=Add(cam,"RgdsGetNativeWorldMode",Mono.Cecil.MethodAttributes.Assembly|Mono.Cecil.MethodAttributes.Static,ts.Int32);
  var fail=Add(cam,"RgdsFallbackNativeWorld",Mono.Cecil.MethodAttributes.Assembly|Mono.Cecil.MethodAttributes.Static,ts.Void,ts.String);
  var skip=Add(cam,"RgdsShouldSkipWorldCull",Mono.Cecil.MethodAttributes.Private,ts.Boolean);
  var safe=Add(ap,"RgdsTryNativeBlit",Mono.Cecil.MethodAttributes.Private|Mono.Cecil.MethodAttributes.Static,ts.Void,own.FieldType,own.FieldType);
  Instruction I(OpCode oc)=>Instruction.Create(oc);
  Instruction F(OpCode oc,FieldReference f)=>Instruction.Create(oc,f);
  Instruction C(MethodReference f)=>Instruction.Create(OpCodes.Call,f);
  Instruction V(MethodReference f)=>Instruction.Create(OpCodes.Callvirt,f);
  Instruction J(OpCode oc,Instruction target)=>Instruction.Create(oc,target);
  Instruction S(string s)=>Instruction.Create(OpCodes.Ldstr,s);
  Instruction K(int k)=>Instruction.Create(OpCodes.Ldc_I4,k);
  void Put(MethodDefinition f,params Instruction[] xs){var x=f.Body.GetILProcessor();foreach(var i in xs)x.Append(i);}
  var retMode=F(OpCodes.Ldsfld,modeField);
  var localOff=I(OpCodes.Ldc_I4_1);
  Put(mode,F(OpCodes.Ldsfld,modeField),J(OpCodes.Brtrue,retMode),S("SILKSONG_WORLD_SIZE"),C(getEnv),S("416x260"),C(equals),J(OpCodes.Brfalse,localOff),
   I(OpCodes.Ldc_I4_2),F(OpCodes.Stsfld,modeField),J(OpCodes.Br,retMode),localOff,F(OpCodes.Stsfld,modeField),retMode,I(OpCodes.Ret));
  var failDone=I(OpCodes.Ret);
  Put(fail,F(OpCodes.Ldsfld,modeField),I(OpCodes.Ldc_I4_3),J(OpCodes.Beq,failDone),I(OpCodes.Ldc_I4_3),F(OpCodes.Stsfld,modeField),
   C(clear),I(OpCodes.Ldarg_0),C(warn),failDone);
  skip.Body.InitLocals=true;
  skip.Body.Variables.Add(new VariableDefinition(own.FieldType));
  var keep=I(OpCodes.Ldc_I4_1); var pass=I(OpCodes.Ldc_I4_0);
  var sizeStart=C(mode);var sizeBad=S("[r36-scale] fallback=logical-ui-size (expected 640x400)");
  Put(skip,C(mode),I(OpCodes.Ldc_I4_1),J(OpCodes.Beq,pass),
   C(playing),J(OpCodes.Brfalse,pass),
   C(isFrozen),J(OpCodes.Brtrue,keep),
   I(OpCodes.Ldarg_0),F(OpCodes.Ldfld,source),C(alive),J(OpCodes.Brfalse,pass),
   I(OpCodes.Ldarg_0),F(OpCodes.Ldfld,source),V(getTarget),I(OpCodes.Stloc_0),
   I(OpCodes.Ldloc_0),C(alive),J(OpCodes.Brfalse,sizeStart),
   I(OpCodes.Ldloc_0),I(OpCodes.Ldarg_0),F(OpCodes.Ldfld,own),C(equal),J(OpCodes.Brfalse,keep),
   sizeStart,I(OpCodes.Ldc_I4_3),J(OpCodes.Beq,pass),
   I(OpCodes.Ldarg_0),F(OpCodes.Ldfld,apply),C(alive),J(OpCodes.Brfalse,pass),
   I(OpCodes.Ldarg_0),F(OpCodes.Ldfld,apply),V(active),J(OpCodes.Brfalse,pass),
   I(OpCodes.Ldarg_0),C(forceOwn),J(OpCodes.Brtrue,pass),F(OpCodes.Ldsfld,forced),J(OpCodes.Brtrue,pass),
   C(sw),K(640),J(OpCodes.Bne_Un,sizeBad),C(sh),K(400),J(OpCodes.Beq,pass),
   sizeBad,C(fail),pass,I(OpCodes.Ret),keep,I(OpCodes.Ret));

  safe.Body.InitLocals=true;safe.Body.Variables.Add(new VariableDefinition(source.FieldType));
  var safeStop=I(OpCodes.Ret);var stock=I(OpCodes.Ldarg_0);var direct=C(getMain);var validated=I(OpCodes.Ldarg_0);
  var alias=S("[r36-scale] fallback=aliased-target");var implicitBad=S("[r36-scale] fallback=implicit-main-target");
  var worldBad=S("[r36-scale] fallback=unexpected-world-size");var combined=C(fail);
  Put(safe,C(mode),I(OpCodes.Ldc_I4_1),J(OpCodes.Beq,stock),C(mode),I(OpCodes.Ldc_I4_3),J(OpCodes.Beq,safeStop),
   C(isFrozen),J(OpCodes.Brtrue,safeStop),
   I(OpCodes.Ldarg_1),C(alive),J(OpCodes.Brfalse,direct),
   I(OpCodes.Ldarg_0),I(OpCodes.Ldarg_1),C(equal),J(OpCodes.Brtrue,alias),J(OpCodes.Br,validated),
   direct,I(OpCodes.Stloc_0),I(OpCodes.Ldloc_0),C(alive),J(OpCodes.Brfalse,validated),
   I(OpCodes.Ldloc_0),V(getTarget),C(alive),J(OpCodes.Brtrue,implicitBad),
   validated,V(tw),K(416),J(OpCodes.Bne_Un,worldBad),I(OpCodes.Ldarg_0),V(th),K(260),J(OpCodes.Bne_Un,worldBad),
   I(OpCodes.Ldarg_0),I(OpCodes.Ldarg_1),C(blit),
   F(OpCodes.Ldsfld,seen),J(OpCodes.Brtrue,safeStop),I(OpCodes.Ldc_I4_1),F(OpCodes.Stsfld,seen),
   S("[r36-scale] active world=416x260 ui=640x400"),C(log),J(OpCodes.Br,safeStop),
   alias,J(OpCodes.Br,combined),implicitBad,J(OpCodes.Br,combined),worldBad,combined,J(OpCodes.Br,safeStop),
   stock,I(OpCodes.Ldarg_1),C(blit),safeStop);
  var entrance=first.Body.Instructions[0];var il=first.Body.GetILProcessor();
  foreach(var i in new[]{I(OpCodes.Ldarg_0),C(skip),J(OpCodes.Brfalse,entrance),I(OpCodes.Ret)})il.InsertBefore(entrance,i);
  original.Operand=safe;
  m.Write(output);
  using var v=ModuleDefinition.ReadModule(output,new ReaderParameters{InMemory=true});
  var omit=new HashSet<string>{mode.FullName,fail.FullName,skip.FullName,safe.FullName};
  foreach(var f in v.GetTypes().SelectMany(t=>t.Methods)){
   if(omit.Remove(f.FullName))continue;
   N(originalCode.TryGetValue(f.FullName,out var q)&&q.Count!=0,"unexpected method "+f.FullName);
   IEnumerable<Instruction> seq=null;
   if(f.FullName==first.FullName) {
     var ip=f.Body.Instructions;
     N(ip[0].OpCode==OpCodes.Ldarg_0 && Is(ip[1],cam.FullName,skip.Name) && ip[2].Operand==ip[4] && ip[3].OpCode==OpCodes.Ret,"guard insertion broken");
     seq=ip.Skip(4);
   }
   if(f.FullName==pre.FullName) {
     var ip=f.Body.Instructions;
     var hook=ip.Single(x=>Is(x,ap.FullName,safe.Name));
     N(Is(hook.Previous,"UnityEngine.Camera","get_activeTexture"),"blit injection moved");
     hook.Operand=blit; // restore in-memory for exact proof only
   }
   N(Finger(f,seq)==q.Dequeue(),"unrelated IL changed: "+f.FullName);
  }
  N(omit.Count==0&&originalCode.Values.All(x=>x.Count==0),"method comparison failed");
  Console.WriteLine("Native blit and cull guard verified; all unrelated IL instructions unchanged.");
  Console.WriteLine("SHA256 "+H(File.ReadAllBytes(output)));
 }
}

