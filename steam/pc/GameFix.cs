// SPDX-License-Identifier: MIT
using System;
using System.Linq;
using System.IO;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class GameFix
{
    // TMProOld calls OnEnable while AddSubTextObject is still initializing
    // its owner and renderer. Only skip material updates for an absent renderer.
    static bool GuardSubMeshRenderer(ModuleDefinition module)
    {
        var type = module.GetType("TMProOld.TMP_SubMeshUI") ??
            throw new InvalidOperationException("TMProOld.TMP_SubMeshUI not found");
        var method = type.Methods.Single(m => m.Name == "UpdateMaterial" && !m.HasParameters);
        var renderer = type.Fields.Single(f => f.Name == "m_canvasRenderer");
        var instructions = method.Body.Instructions;
        var countSetter = instructions.Single(i => i.Operand is MethodReference m &&
            m.DeclaringType.FullName == "UnityEngine.CanvasRenderer" && m.Name == "set_materialCount");
        var before = countSetter.Previous.Previous.Previous;
        if (before.OpCode != OpCodes.Ldarg_0 || before.Next.OpCode != OpCodes.Ldfld ||
            !ReferenceEquals(before.Next.Operand, renderer))
            throw new InvalidOperationException("Unexpected CanvasRenderer call structure");
        if (before.Previous?.OpCode == OpCodes.Brtrue && before.Previous.Previous.Operand is MethodReference op &&
            op.Name == "op_Equality") return false;
        var equal = instructions.Select(i => i.Operand).OfType<MethodReference>().First(m =>
            m.DeclaringType.FullName == "UnityEngine.Object" && m.Name == "op_Equality");
        var ret = instructions.Last();
        if (ret.OpCode != OpCodes.Ret) throw new InvalidOperationException("Missing return");
        var il = method.Body.GetILProcessor();
        var first = Instruction.Create(OpCodes.Ldarg_0);
        foreach (var ins in instructions)
            if (ReferenceEquals(ins.Operand, before)) ins.Operand = first;
        il.InsertBefore(before, first);
        il.InsertBefore(before, Instruction.Create(OpCodes.Ldfld, renderer));
        il.InsertBefore(before, Instruction.Create(OpCodes.Ldnull));
        il.InsertBefore(before, Instruction.Create(OpCodes.Call, equal));
        il.InsertBefore(before, Instruction.Create(OpCodes.Brtrue, ret));
        return true;
    }

    static MethodDefinition Method(TypeDefinition type, string name) =>
        type.Methods.Single(m => m.Name == name);

    static void ReplaceBody(MethodDefinition method, params Instruction[] code)
    {
        method.Body.Instructions.Clear();
        method.Body.ExceptionHandlers.Clear();
        method.Body.Variables.Clear();
        foreach (var ins in code) method.Body.Instructions.Add(ins);
    }

    static void LockDisplay(ModuleDefinition module)
    {
        var res = module.GetType("UnityEngine.UI.MenuResolutionSetting");
        foreach (var name in new [] { "ApplySettings", "ResetToDefaultResolution", "RollbackResolution" })
        {
            var m = Method(res, name);
            if (m.ReturnType.MetadataType != MetadataType.Void)
                throw new InvalidOperationException("Unexpected return type: " + m.FullName);
            ReplaceBody(m, Instruction.Create(OpCodes.Ret));
        }
        var renew = Method(res, "RefreshAvailableResolutions");
        var oldList = renew.Body.Instructions.SingleOrDefault(i => i.Operand is MethodReference m &&
            m.DeclaringType.FullName == "UnityEngine.Screen" && m.Name == "get_resolutions");
        if (oldList != null)
        {
            var current = Method(res, "get_currentRes");
            if (oldList.Next.OpCode != OpCodes.Stfld)
                throw new InvalidOperationException("Unexpected resolution list structure");
            var il = renew.Body.GetILProcessor();
            oldList.OpCode = OpCodes.Ldc_I4_1;
            oldList.Operand = null;
            var pos = oldList.Next;
            il.InsertBefore(pos, Instruction.Create(OpCodes.Newarr, current.ReturnType));
            il.InsertBefore(pos, Instruction.Create(OpCodes.Dup));
            il.InsertBefore(pos, Instruction.Create(OpCodes.Ldc_I4_0));
            il.InsertBefore(pos, Instruction.Create(OpCodes.Ldarg_0));
            il.InsertBefore(pos, Instruction.Create(OpCodes.Call, current));
            il.InsertBefore(pos, Instruction.Create(OpCodes.Stelem_Any, current.ReturnType));
        }
        var gs = module.GetType("GameSettings");
        var adjust = gs.Fields.Single(f => f.Name == "overScanAdjustment");
        ReplaceBody(Method(gs, "LoadOverscanSettings"), Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Ldc_R4, 0f), Instruction.Create(OpCodes.Stfld, adjust),
            Instruction.Create(OpCodes.Ret));
        var widget = module.GetType("OverscanSetting");
        var slider = widget.Fields.Single(f => f.Name == "slider");
        var start = Method(widget, "Start");
        if (!start.Body.Instructions.Any(i => i.Operand is MethodReference m &&
                m.Name == "SetValueWithoutNotify"))
        {
            var sliderType = slider.FieldType.Resolve();
            var setValue = module.ImportReference(sliderType.Methods.Single(m =>
                m.Name == "SetValueWithoutNotify" && m.Parameters.Count == 1));
            var selectable = sliderType.BaseType.Resolve();
            var interact = module.ImportReference(selectable.Methods.Single(m =>
                m.Name == "set_interactable" && m.Parameters.Count == 1));
            var first = start.Body.Instructions[0];
            var si = start.Body.GetILProcessor();
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldarg_0));
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldfld, slider));
            si.InsertBefore(first, Instruction.Create(OpCodes.Brfalse, first));
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldarg_0));
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldfld, slider));
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldc_R4, 0f));
            si.InsertBefore(first, Instruction.Create(OpCodes.Callvirt, setValue));
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldarg_0));
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldfld, slider));
            si.InsertBefore(first, Instruction.Create(OpCodes.Ldc_I4_0));
            si.InsertBefore(first, Instruction.Create(OpCodes.Callvirt, interact));
        }
        var overscan = Method(module.GetType("GameCameras"), "SetOverscan");
        var body = overscan.Body.Instructions;
        if (body.Count < 2 || body[0].OpCode != OpCodes.Ldc_R4 || body[1].OpCode != OpCodes.Starg)
        {
            var nativeUi = body.Where(i => i.OpCode == OpCodes.Ldc_R4 &&
                i.Operand is float f && (f == 1920f || f == 1080f)).ToArray();
            if (nativeUi.Length != 2 || !body.Any(i => i.Operand is MethodReference m &&
                m.Name == "set_referenceResolution")) throw new InvalidOperationException("Unexpected upper UI scaler");
            var il = overscan.Body.GetILProcessor();
            var first = body[0];
            il.InsertBefore(first, Instruction.Create(OpCodes.Ldc_R4, 0f));
            il.InsertBefore(first, Instruction.Create(OpCodes.Starg, overscan.Parameters.Single()));
        }
    }

    // Use the game's authored Low background blur without changing saved
    // preferences or particle systems (some interact with damage logic).
    static void AddLightFx(ModuleDefinition module)
    {
        const string helperName = "SilksongPortLightFx";
        var helper = module.GetType(helperName);
        MethodDefinition resolve;
        if (helper == null)
        {
            helper = new TypeDefinition("", helperName,
                TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed,
                module.TypeSystem.Object);
            module.Types.Add(helper);
            var enabled = new FieldDefinition("Enabled",
                FieldAttributes.Private | FieldAttributes.Static | FieldAttributes.InitOnly,
                module.TypeSystem.Boolean);
            helper.Fields.Add(enabled);
            var ctor = new MethodDefinition(".cctor", MethodAttributes.Private | MethodAttributes.Static |
                MethodAttributes.SpecialName | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
            helper.Methods.Add(ctor);
            var envType = new TypeReference("System", "Environment", module, module.TypeSystem.CoreLibrary);
            var getenv = new MethodReference("GetEnvironmentVariable", module.TypeSystem.String, envType);
            getenv.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
            var eq = new MethodReference("op_Equality", module.TypeSystem.Boolean, module.TypeSystem.String);
            eq.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
            eq.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
            ReplaceBody(ctor, Instruction.Create(OpCodes.Ldstr, "SILKSONG_FX_PROFILE"),
                Instruction.Create(OpCodes.Call, getenv),
                Instruction.Create(OpCodes.Ldstr, "blur"),
                Instruction.Create(OpCodes.Call, eq), Instruction.Create(OpCodes.Stsfld, enabled),
                Instruction.Create(OpCodes.Ret));
            resolve = new MethodDefinition("Resolve", MethodAttributes.Assembly | MethodAttributes.Static,
                module.TypeSystem.Int32);
            helper.Methods.Add(resolve);
            resolve.Parameters.Add(new ParameterDefinition(module.TypeSystem.Int32));
            var stock = Instruction.Create(OpCodes.Ldarg_0);
            ReplaceBody(resolve, Instruction.Create(OpCodes.Ldsfld, enabled), Instruction.Create(OpCodes.Brfalse, stock),
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldc_I4_1),
                Instruction.Create(OpCodes.Bne_Un, stock), Instruction.Create(OpCodes.Ldc_I4_0),
                Instruction.Create(OpCodes.Ret), stock, Instruction.Create(OpCodes.Ret));
        }
        else resolve = Method(helper, "Resolve");

        // Scale the dedicated blurred-background render texture only. The
        // setter feeds both width (derived from aspect) and height. Small
        // authored textures are kept at their original dimensions.
        var height = helper.Methods.SingleOrDefault(m => m.Name == "BackgroundHeight");
        if (height == null)
        {
            var flag = helper.Fields.Single(f => f.Name == "Enabled");
            height = new MethodDefinition("BackgroundHeight", MethodAttributes.Assembly | MethodAttributes.Static,
                module.TypeSystem.Int32);
            height.Parameters.Add(new ParameterDefinition(module.TypeSystem.Int32));
            helper.Methods.Add(height);
            var original = Instruction.Create(OpCodes.Ldarg_0);
            var loadHeight = Instruction.Create(OpCodes.Ldloc_0);
            ReplaceBody(height, Instruction.Create(OpCodes.Ldsfld, flag), Instruction.Create(OpCodes.Brfalse, original),
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldc_I4, 192),
                Instruction.Create(OpCodes.Blt, original),
                Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldarg_0),
                Instruction.Create(OpCodes.Ldc_I4_4), Instruction.Create(OpCodes.Div),
                Instruction.Create(OpCodes.Sub), Instruction.Create(OpCodes.Stloc_0),
                Instruction.Create(OpCodes.Ldloc_0), Instruction.Create(OpCodes.Ldc_I4, 160),
                Instruction.Create(OpCodes.Bge, loadHeight), Instruction.Create(OpCodes.Ldc_I4, 160),
                Instruction.Create(OpCodes.Ret), loadHeight, Instruction.Create(OpCodes.Ret),
                original, Instruction.Create(OpCodes.Ret));
            height.Body.InitLocals = true;
            height.Body.Variables.Add(new VariableDefinition(module.TypeSystem.Int32));
        }
        var awake = Method(module.GetType("BlurManager"), "Awake");
        var baseHeight = awake.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldfld &&
            i.Operand is FieldReference f && f.Name == "baseHeight" && f.DeclaringType.FullName == "BlurManager");
        if (!(baseHeight.Next.Operand is MethodReference prior && prior.Name == height.Name))
        {
            if (!(baseHeight.Next.Operand is MethodReference setter && setter.Name == "set_RenderTextureHeight"))
                throw new InvalidOperationException("Unexpected background blur target setter");
            awake.Body.GetILProcessor().InsertAfter(baseHeight, Instruction.Create(OpCodes.Call, height));
        }

        var quality = Method(module.GetType("BlurManager"), "Update");
        var read = quality.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldfld &&
            i.Operand is FieldReference f && f.DeclaringType.FullName == "GameSettings" && f.Name == "shaderQuality");
        if (!(read.Next.Operand is MethodReference applied && applied.DeclaringType.Name == helperName))
            quality.Body.GetILProcessor().InsertAfter(read, Instruction.Create(OpCodes.Call, resolve));

        // Built-in Low bloom uses a smaller scratch texture and a matching
        // blur kernel. Keep region/script enablement, thresholds and intensity.
        var bloom = Method(module.GetType("BloomOptimized"), "OnRenderImage");
        var reads = bloom.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldfld &&
            i.Operand is FieldReference f && f.Name == "resolution" && f.DeclaringType.FullName == "BloomOptimized").ToArray();
        if (reads.Length != 2) throw new InvalidOperationException("Unexpected bloom sampling layout");
        foreach (var sample in reads)
            if (!(sample.Next.Operand is MethodReference already && already.DeclaringType.Name == helperName))
                bloom.Body.GetILProcessor().InsertAfter(sample, Instruction.Create(OpCodes.Call, resolve));
    }

    // Game/Audio settings use tightly authored rows. Leave them at shipped
    // typography while retaining the larger Korean text elsewhere.
    static void PreserveSettingsFontScale(ModuleDefinition module)
    {
        var ui = module.GetType("UIManager");
        if (ui.Methods.Any(m => m.Name == "SilksongAuthoredScale")) return;
        var instance = ui.Fields.Single(f => f.IsStatic && f.Name == "_instance");
        var menus = new [] { "gameOptionsMenuScreen", "audioMenuScreen" }
            .Select(name => ui.Fields.Single(f => f.Name == name)).ToArray();
        var component = module.GetTypeReferences().First(t => t.FullName == "UnityEngine.Component");
        var transform = module.ImportReference(Method(component.Resolve(), "get_transform"));
        var child = module.ImportReference(transform.ReturnType.Resolve().Methods.Single(m => m.Name == "IsChildOf" && m.Parameters.Count == 1));
        var unityEq = module.GetType("TMProOld.TMP_SubMeshUI").Methods
            .Single(m => m.Name == "SilksongEnsureCanvas").Body.Instructions.Select(i => i.Operand)
            .OfType<MethodReference>().First(m => m.Name == "op_Equality");
        var scale = new MethodDefinition("SilksongAuthoredScale", MethodAttributes.Assembly | MethodAttributes.Static,
            module.TypeSystem.Single);
        scale.Parameters.Add(new ParameterDefinition(module.TypeSystem.Single));
        scale.Parameters.Add(new ParameterDefinition(component));
        ui.Methods.Add(scale);
        var ordinary = Instruction.Create(OpCodes.Ldarg_0);
        var stock = Instruction.Create(OpCodes.Ldarg_0);
        var il = scale.Body.GetILProcessor();
        void Put(Instruction i) => il.Append(i);
        Put(Instruction.Create(OpCodes.Ldsfld, instance));
        Put(Instruction.Create(OpCodes.Stloc_0));
        Put(Instruction.Create(OpCodes.Ldloc_0));
        Put(Instruction.Create(OpCodes.Ldnull));
        Put(Instruction.Create(OpCodes.Call, unityEq));
        Put(Instruction.Create(OpCodes.Brtrue, stock));
        foreach (var menu in menus)
        {
            var next = Instruction.Create(OpCodes.Nop);
            Put(Instruction.Create(OpCodes.Ldloc_0));
            Put(Instruction.Create(OpCodes.Ldfld, menu));
            Put(Instruction.Create(OpCodes.Stloc_1));
            Put(Instruction.Create(OpCodes.Ldloc_1));
            Put(Instruction.Create(OpCodes.Ldnull));
            Put(Instruction.Create(OpCodes.Call, unityEq));
            Put(Instruction.Create(OpCodes.Brtrue, next));
            Put(Instruction.Create(OpCodes.Ldarg_1));
            Put(Instruction.Create(OpCodes.Callvirt, transform));
            Put(Instruction.Create(OpCodes.Ldloc_1));
            Put(Instruction.Create(OpCodes.Callvirt, transform));
            Put(Instruction.Create(OpCodes.Callvirt, child));
            Put(Instruction.Create(OpCodes.Brtrue, stock));
            Put(next);
        }
        Put(ordinary);
        Put(Instruction.Create(OpCodes.Ldc_R4, 1.5f));
        Put(Instruction.Create(OpCodes.Mul));
        Put(Instruction.Create(OpCodes.Ret));
        Put(stock);
        Put(Instruction.Create(OpCodes.Ret));
        scale.Body.Variables.Add(new VariableDefinition(ui));
        scale.Body.Variables.Add(new VariableDefinition(menus[0].FieldType));
        scale.Body.InitLocals = true;

        foreach (var method in new [] {
            module.GetType("ChangeTextFontScaleOnHandHeld").Methods.Single(m =>
                m.Name == "SetScale" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.Boolean),
            module.GetType("ChangeFontByLanguage").Methods.Single(m => m.Name == "SetFont" && !m.HasParameters)
        })
        {
            var multiplier = method.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldc_R4 &&
                (float)i.Operand == 1.5f && i.Next.OpCode == OpCodes.Mul);
            multiplier.Next.OpCode = OpCodes.Call;
            multiplier.Next.Operand = scale;
            multiplier.OpCode = OpCodes.Ldarg_0;
            multiplier.Operand = null;
        }
    }

    static void EnlargeKoreanAuthoredText(ModuleDefinition module)
    {
        if (module.GetType("UIManager").Methods.Any(m => m.Name == "SilksongAuthoredScale")) return;
        const int korean = 117; // Game's LanguageCode.KO in the supported build.
        var hand = module.GetType("ChangeTextFontScaleOnHandHeld").Methods.Single(m =>
            m.Name == "SetScale" && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.MetadataType == MetadataType.Boolean);
        if (!hand.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == 1.5f))
        {
            var body = hand.Body.Instructions;
            var lang = body.Select(i => i.Operand).OfType<MethodReference>()
                .Single(m => m.Name == "CurrentLanguage" && m.DeclaringType.Name == "Language");
            var legacyFlag = body.Single(i => i.Operand is FieldReference f && f.Name == "hasText");
            var join = legacyFlag.Previous;
            if (join.OpCode != OpCodes.Ldarg_0 || hand.Body.Variables[0].VariableType.MetadataType != MetadataType.Single)
                throw new InvalidOperationException("Unexpected authored font scale");
            var first = Instruction.Create(OpCodes.Call, lang);
            foreach (var branch in body)
                if (ReferenceEquals(branch.Operand, join)) branch.Operand = first;
            var il = hand.Body.GetILProcessor();
            il.InsertBefore(join, first);
            il.InsertBefore(join, Instruction.Create(OpCodes.Ldc_I4, korean));
            il.InsertBefore(join, Instruction.Create(OpCodes.Bne_Un, join));
            il.InsertBefore(join, Instruction.Create(OpCodes.Ldloc_0));
            il.InsertBefore(join, Instruction.Create(OpCodes.Ldc_R4, 1.5f));
            il.InsertBefore(join, Instruction.Create(OpCodes.Mul));
            il.InsertBefore(join, Instruction.Create(OpCodes.Stloc_0));
        }

        var localized = module.GetType("ChangeFontByLanguage").Methods.Single(m => m.Name == "SetFont" && !m.HasParameters);
        var koAsset = localized.Body.Instructions.Single(i => i.Operand is FieldReference f && f.Name == "fontKO");
        var size = koAsset.Previous;
        while (size != null && !(size.Operand is MethodReference api && api.Name == "GetFontScale"))
            size = size.Previous;
        if (size == null) throw new InvalidOperationException("Korean TMP font setter not found");
        if (size.Next.OpCode != OpCodes.Ldc_R4)
        {
            if (!(size.Next.Operand is MethodReference setter && setter.Name == "set_fontSize"))
                throw new InvalidOperationException("Unexpected Korean font size setter");
            var il = localized.Body.GetILProcessor();
            var two = Instruction.Create(OpCodes.Ldc_R4, 1.5f);
            il.InsertAfter(size, two);
            il.InsertAfter(two, Instruction.Create(OpCodes.Mul));
        }
    }

    static void ForwardGamepadRumble(ModuleDefinition module)
    {
        const string helperName = "SilksongPortRumble";
        var helper = module.GetType(helperName);
        if (helper != null) return;
        var mixer = module.GetType("PlatformVibrationHelper");
        var update = Method(mixer, "UpdateVibration");
        var calls = update.Body.Instructions;
        var vibrate = calls.Single(i => i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference v &&
            v.DeclaringType.FullName == "InControl.InputDevice" && v.Name == "Vibrate" &&
            v.Parameters.Count == 2 && v.Parameters.All(pa => pa.ParameterType.MetadataType == MetadataType.Single));

        helper = new TypeDefinition("", helperName,
            TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, module.TypeSystem.Object);
        module.Types.Add(helper);
        var from = new ModuleReference("__Internal");
        module.ModuleReferences.Add(from);
        var native = new MethodDefinition("Native", MethodAttributes.Private | MethodAttributes.Static |
            MethodAttributes.PInvokeImpl, module.TypeSystem.Void);
        native.ImplAttributes = MethodImplAttributes.PreserveSig;
        for (int n = 0; n < 2; ++n) native.Parameters.Add(new ParameterDefinition(module.TypeSystem.Single));
        native.PInvokeInfo = new PInvokeInfo(PInvokeAttributes.CallConvCdecl, "silk_rumble", from);
        helper.Methods.Add(native);

        var disabled = new FieldDefinition("Disabled", FieldAttributes.Private | FieldAttributes.Static,
            module.TypeSystem.Boolean);
        helper.Fields.Add(disabled);
        var send = new MethodDefinition("Send", MethodAttributes.Assembly | MethodAttributes.Static,
            module.TypeSystem.Void);
        for (int n = 0; n < 2; ++n) send.Parameters.Add(new ParameterDefinition(module.TypeSystem.Single));
        helper.Methods.Add(send);
        var ret = Instruction.Create(OpCodes.Ret);
        var begin = Instruction.Create(OpCodes.Ldarg_0);
        var handler = Instruction.Create(OpCodes.Pop);
        ReplaceBody(send, Instruction.Create(OpCodes.Ldsfld, disabled), Instruction.Create(OpCodes.Brtrue, ret),
            begin, Instruction.Create(OpCodes.Ldarg_1), Instruction.Create(OpCodes.Call, native),
            Instruction.Create(OpCodes.Leave, ret),
            handler, Instruction.Create(OpCodes.Ldc_I4_1), Instruction.Create(OpCodes.Stsfld, disabled),
            Instruction.Create(OpCodes.Leave, ret), ret);
        send.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch) {
            CatchType = new TypeReference("System", "Exception", module, module.TypeSystem.CoreLibrary),
            TryStart = begin, TryEnd = handler, HandlerStart = handler, HandlerEnd = ret,
        });

        var small = new VariableDefinition(module.TypeSystem.Single);
        var large = new VariableDefinition(module.TypeSystem.Single);
        update.Body.Variables.Add(small); update.Body.Variables.Add(large);
        // Leave the existing pad reference on the stack; retain the original
        // two amplitudes and normal InputSystem call exactly as they were.
        var il = update.Body.GetILProcessor();
        foreach (var ins in new [] {
            Instruction.Create(OpCodes.Stloc, large), Instruction.Create(OpCodes.Stloc, small),
            Instruction.Create(OpCodes.Ldloc, small), Instruction.Create(OpCodes.Ldloc, large),
            Instruction.Create(OpCodes.Call, send), Instruction.Create(OpCodes.Ldloc, small),
            Instruction.Create(OpCodes.Ldloc, large),
        }) il.InsertBefore(vibrate, ins);

        foreach (var method in mixer.Methods.Where(m => m.HasBody))
        {
            var stop = method.Body.Instructions.Where(i => i.OpCode == OpCodes.Callvirt &&
                i.Operand is MethodReference v && v.DeclaringType.FullName == "InControl.InputDevice" &&
                v.Name == "StopVibration").ToArray();
            var mil = method.Body.GetILProcessor();
            foreach (var item in stop)
            {
                mil.InsertBefore(item, Instruction.Create(OpCodes.Ldc_R4, 0f));
                mil.InsertBefore(item, Instruction.Create(OpCodes.Ldc_R4, 0f));
                mil.InsertBefore(item, Instruction.Create(OpCodes.Call, send));
            }
        }

        // New instructions may now push formerly short branches past the sbyte range.
        var widen = new System.Collections.Generic.Dictionary<Code, OpCode> {
            [Code.Br_S]=OpCodes.Br, [Code.Brtrue_S]=OpCodes.Brtrue, [Code.Brfalse_S]=OpCodes.Brfalse,
            [Code.Beq_S]=OpCodes.Beq, [Code.Bne_Un_S]=OpCodes.Bne_Un,
            [Code.Bge_S]=OpCodes.Bge, [Code.Bge_Un_S]=OpCodes.Bge_Un,
            [Code.Bgt_S]=OpCodes.Bgt, [Code.Bgt_Un_S]=OpCodes.Bgt_Un,
            [Code.Ble_S]=OpCodes.Ble, [Code.Ble_Un_S]=OpCodes.Ble_Un,
            [Code.Blt_S]=OpCodes.Blt, [Code.Blt_Un_S]=OpCodes.Blt_Un, [Code.Leave_S]=OpCodes.Leave,
        };
        foreach (var method in mixer.Methods.Where(m => m.HasBody))
            foreach (var ins in method.Body.Instructions)
                if (widen.TryGetValue(ins.OpCode.Code, out var full)) ins.OpCode = full;
    }

    // TMP's localized fallback glyphs use a dynamic child submesh. The
    // imported Android player does not reliably add its CanvasRenderer.
    static void EnsureFallbackCanvas(ModuleDefinition module)
    {
        var sub = module.GetType("TMProOld.TMP_SubMeshUI");
        var create = Method(sub, "AddSubTextObject");
        var canvas = sub.Fields.Single(f => f.Name == "m_canvasRenderer");
        var prior = sub.Methods.SingleOrDefault(m => m.Name == "SilksongEnsureCanvas");
        if (prior != null)
        {
            // Repair existing prepared APKs as well as fresh installs.
            if (prior.Body.Variables.Count == 0)
            {
                if (!prior.Body.Instructions.Any(i => i.OpCode == OpCodes.Stloc_0) ||
                    !prior.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldloc_0))
                    throw new InvalidOperationException("Unexpected fallback renderer helper");
                prior.Body.Variables.Add(new VariableDefinition(canvas.FieldType));
                prior.Body.InitLocals = true;
            }
            return;
        }
        var getter = Method(sub, "get_canvasRenderer");
        var unityEq = getter.Body.Instructions.Select(x => x.Operand).OfType<MethodReference>()
            .Single(m => m.Name == "op_Equality" && m.DeclaringType.FullName == "UnityEngine.Object");
        var addSub = create.Body.Instructions.Single(x => x.Operand is GenericInstanceMethod m &&
            m.Name == "AddComponent" && m.GenericArguments.Count == 1 &&
            m.GenericArguments[0].FullName == sub.FullName);
        var addGeneric = ((GenericInstanceMethod)addSub.Operand).ElementMethod;
        var go = addGeneric.DeclaringType;
        var getGeneric = go.Resolve().Methods.Single(m => m.Name == "GetComponent" &&
            m.HasGenericParameters && m.GenericParameters.Count == 1 && !m.HasParameters);
        var getCanvas = new GenericInstanceMethod(module.ImportReference(getGeneric));
        getCanvas.GenericArguments.Add(canvas.FieldType);
        var addCanvas = new GenericInstanceMethod(addGeneric);
        addCanvas.GenericArguments.Add(canvas.FieldType);
        var unityComponent = module.GetTypeReferences().First(t => t.FullName == "UnityEngine.Component").Resolve();
        var getObject = module.ImportReference(Method(unityComponent, "get_gameObject"));

        var ensure = new MethodDefinition("SilksongEnsureCanvas", MethodAttributes.Assembly | MethodAttributes.Static,
            canvas.FieldType);
        ensure.Parameters.Add(new ParameterDefinition(go));
        sub.Methods.Add(ensure);
        var absent = Instruction.Create(OpCodes.Ldnull);
        var existing = Instruction.Create(OpCodes.Ldloc_0);
        ReplaceBody(ensure, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldnull),
            Instruction.Create(OpCodes.Call, unityEq), Instruction.Create(OpCodes.Brtrue, absent),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Callvirt, getCanvas),
            Instruction.Create(OpCodes.Stloc_0), Instruction.Create(OpCodes.Ldloc_0), Instruction.Create(OpCodes.Ldnull),
            Instruction.Create(OpCodes.Call, unityEq), Instruction.Create(OpCodes.Brfalse, existing),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Callvirt, addCanvas),
            Instruction.Create(OpCodes.Ret), existing, Instruction.Create(OpCodes.Ret), absent, Instruction.Create(OpCodes.Ret));

        // ReplaceBody clears the old local signature. Declare loc.0 afterwards.
        ensure.Body.Variables.Add(new VariableDefinition(canvas.FieldType));
        ensure.Body.InitLocals = true;

        var ctor = create.Body.GetILProcessor();
        ctor.InsertBefore(addSub, Instruction.Create(OpCodes.Dup));
        ctor.InsertBefore(addSub, Instruction.Create(OpCodes.Call, ensure));
        ctor.InsertBefore(addSub, Instruction.Create(OpCodes.Pop));

        var retCanvas = Instruction.Create(OpCodes.Ldarg_0);
        ReplaceBody(getter, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldfld, canvas),
            Instruction.Create(OpCodes.Ldnull), Instruction.Create(OpCodes.Call, unityEq),
            Instruction.Create(OpCodes.Brfalse, retCanvas),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldarg_0),
            Instruction.Create(OpCodes.Call, getObject), Instruction.Create(OpCodes.Call, ensure),
            Instruction.Create(OpCodes.Stfld, canvas), retCanvas, Instruction.Create(OpCodes.Ldfld, canvas),
            Instruction.Create(OpCodes.Ret));

        var render = Method(module.GetType("TMProOld.TextMeshProUGUI"), "GenerateTextMesh");
        var subMesh = render.Body.Instructions.Single(x => x.Offset == 0x59a4 &&
            x.Operand is MethodReference m && m.Name == "SetMesh" && m.DeclaringType.FullName == "UnityEngine.CanvasRenderer");
        var setMesh = (MethodReference)subMesh.Operand;
        var safe = new MethodDefinition("SilksongFallbackMesh", MethodAttributes.Assembly | MethodAttributes.Static,
            module.TypeSystem.Void);
        safe.Parameters.Add(new ParameterDefinition(canvas.FieldType));
        safe.Parameters.Add(new ParameterDefinition(setMesh.Parameters[0].ParameterType));
        sub.Methods.Add(safe);
        var done = Instruction.Create(OpCodes.Ret);
        ReplaceBody(safe, Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldnull),
            Instruction.Create(OpCodes.Call, unityEq), Instruction.Create(OpCodes.Brtrue, done),
            Instruction.Create(OpCodes.Ldarg_0), Instruction.Create(OpCodes.Ldarg_1),
            Instruction.Create(OpCodes.Callvirt, setMesh), done);
        subMesh.OpCode = OpCodes.Call;
        subMesh.Operand = safe;
    }

    // A failed fallback mesh might not reach TMPro's post-render event.
    // Let the companion see a changed string before that first mesh build.
    static void NotifyTextAssignments(ModuleDefinition module)
    {
        var tmp = module.GetType("TMProOld.TMP_Text");
        if (tmp.Fields.Any(f => f.Name == "SilksongTextAssigned")) return;
        var action = new TypeReference("System", "Action`1", module, module.TypeSystem.CoreLibrary);
        var arg = new GenericParameter("T", action);
        action.GenericParameters.Add(arg);
        var typed = new GenericInstanceType(action);
        typed.GenericArguments.Add(tmp);
        var invoke = new MethodReference("Invoke", module.TypeSystem.Void, typed) { HasThis = true };
        invoke.Parameters.Add(new ParameterDefinition(arg));
        var field = new FieldDefinition("SilksongTextAssigned", FieldAttributes.Public | FieldAttributes.Static, typed);
        tmp.Fields.Add(field);
        var setter = Method(tmp, "set_text");
        var ret = setter.Body.Instructions.Last();
        if (ret.OpCode != OpCodes.Ret || !(ret.Previous.Operand is MethodReference m && m.Name == "SetLayoutDirty"))
            throw new InvalidOperationException("Unexpected TMP setter shape");
        var il = setter.Body.GetILProcessor();
        var call = Instruction.Create(OpCodes.Ldarg_0);
        foreach (var ins in new [] { Instruction.Create(OpCodes.Ldsfld, field), Instruction.Create(OpCodes.Dup),
            Instruction.Create(OpCodes.Brtrue, call), Instruction.Create(OpCodes.Pop),
            Instruction.Create(OpCodes.Br, ret), call, Instruction.Create(OpCodes.Callvirt, invoke) })
            il.InsertBefore(ret, ins);
    }

    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: GameFix SOURCE_ASSEMBLY OUTPUT_ASSEMBLY [REFERENCE_DIR...]");
            return 64;
        }
        using (var resolver = new DefaultAssemblyResolver())
        {
        foreach (var dir in args.Skip(2)) resolver.AddSearchDirectory(dir);
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[0])));
        using (var module = ModuleDefinition.ReadModule(args[0],
            new ReaderParameters { InMemory = true, AssemblyResolver = resolver }))
        {
            bool changed = GuardSubMeshRenderer(module);
            EnsureFallbackCanvas(module);
            NotifyTextAssignments(module);
            LockDisplay(module);
            AddLightFx(module);
            EnlargeKoreanAuthoredText(module);
            PreserveSettingsFontScale(module);
            // Also update already prepared assemblies containing the older 1.5x helper.
            var koScale = module.GetType("UIManager").Methods.Single(m => m.Name == "SilksongAuthoredScale");
            var koMultiplier = koScale.Body.Instructions.Single(i => i.OpCode == OpCodes.Ldc_R4 &&
                ((float)i.Operand == 1.5f || (float)i.Operand == 1.2f || (float)i.Operand == 1.1f) && i.Next.OpCode == OpCodes.Mul);
            koMultiplier.Operand = 1f;
            ForwardGamepadRumble(module);
            module.Write(args[1]);
            Console.WriteLine("TMProOld canvas renderer guard: " + (changed ? "installed" : "already installed"));
        }
        }
        return 0;
    }
}
