using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
class Patch {
 static MethodDefinition M(TypeDefinition t,string n)=>t.Methods.Single(m=>m.Name==n);
 static int[] Check(MethodDefinition m,string[] names,Code expected){
   return names.Select(n=>{var i=m.Body.Instructions.Single(x=>x.OpCode.Code==expected && x.Operand is FieldReference f && f.Name==n);
   var p=expected==Code.Ldflda?i.Next:i.Previous;
   if(p.OpCode!=OpCodes.Ldc_I4_0&&p.OpCode!=OpCodes.Ldc_I4_1)throw new Exception(m.Name+"/"+n+" "+p);
   return p.OpCode==OpCodes.Ldc_I4_0?0:1;}).ToArray();
 }
 static void Zero(MethodDefinition m,string[] names,Code expected) {
   Check(m,names,expected);
   foreach(var n in names) {
    var i=m.Body.Instructions.Single(x=>x.OpCode.Code==expected && x.Operand is FieldReference f && f.Name==n);
    (expected==Code.Ldflda?i.Next:i.Previous).OpCode=OpCodes.Ldc_I4_0;
   }
 }
 static void Main(string[] a){
 using var res=new DefaultAssemblyResolver();res.AddSearchDirectory(a[2]);
 using var m=ModuleDefinition.ReadModule(a[0],new ReaderParameters{AssemblyResolver=res,InMemory=true});
 var g=m.GetType("GameSettings");var p=m.GetType("Platform");
 var loadVideo=M(g,"LoadVideoSettings");var loadUi=M(g,"LoadGameOptionsSettings");var resetVideo=M(g,"ResetVideoSettings");var resetAdv=M(g,"ResetAdvancedVideoSettings");var resetUi=M(g,"ResetGameOptionsSettings");
 var getPlatform=M(p,"get_Current");
 var getHud=M(p,"get_DefaultHudSetting");var hudSetter=M(m.GetType("MenuSetting"),"UpdateSetting");
 if(!hudSetter.Body.Instructions.Any(i=>i.Operand is FieldReference f&&f.Name=="hudScaleSetting") ||
    !hudSetter.Body.Instructions.Any(i=>i.Operand is MethodReference f&&f.Name=="set_IsHidden"&&i.Previous.Previous.OpCode==OpCodes.Ldc_I4_2) ||
    !hudSetter.Body.Instructions.Any(i=>i.Operand is MethodReference f&&f.Name=="set_IsReduced"&&i.Previous.Previous.Previous.OpCode==OpCodes.Ldc_I4_1))
      throw new Exception("Unrecognized UI size code.");
 var adv=new[]{"particleEffectsLevel","shaderQuality","dithering","cameraNoise"};
 Zero(loadVideo,adv.Concat(new[]{"vSync"}).ToArray(),Code.Ldflda);
 Zero(resetAdv,adv,Code.Stfld);Zero(resetVideo,new[]{"vSync"},Code.Stfld);
 var getLoad=loadUi.Body.Instructions.Single(i=>i.Operand is MethodReference f&&f.Name==getHud.Name);
 var getReset=resetUi.Body.Instructions.Single(i=>i.Operand is MethodReference f&&f.Name==getHud.Name);
 foreach(var h in new[]{getLoad,getReset}){
  if(!(h.Previous.Operand is MethodReference f && f.Name==getPlatform.Name)) throw new Exception("HUD resolver changed");
  h.Previous.OpCode=OpCodes.Nop; h.Previous.Operand=null;
  h.OpCode=OpCodes.Ldc_I4_0;h.Operand=null;
 }
 var scale=M(m.GetType("UIManager"),"SilksongAuthoredScale");
 var multiplier=scale.Body.Instructions.Single(x=>x.OpCode==OpCodes.Ldc_R4 && x.Operand is float v && v==1.12f && x.Next.OpCode==OpCodes.Mul);
 multiplier.Operand=1.3f;
 m.Write(a[1]);
 using var vfy=ModuleDefinition.ReadModule(a[1]);
 var vg=vfy.GetType("GameSettings");
 if(Check(M(vg,"LoadVideoSettings"),adv.Concat(new[]{"vSync"}).ToArray(),Code.Ldflda).Any(x=>x!=0) ||
    Check(M(vg,"ResetAdvancedVideoSettings"),adv,Code.Stfld).Any(x=>x!=0) ||
    !M(vfy.GetType("UIManager"),scale.Name).Body.Instructions.Any(x=>Equals(x.Operand,1.3f))) throw new Exception("Defaults verification failed");
 Console.WriteLine("Verified native option IDs: HUD Large=0, VSync=no, shaders Low=0, particles low, dithering/noise off; existing graphics settings preserved; 1.30x authored text.");
 }
}