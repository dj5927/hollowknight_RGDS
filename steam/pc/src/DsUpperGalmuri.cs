using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using TMProOld;
using UnityEngine;
internal static class DsUpperGalmuri {
    static readonly ConditionalWeakTable<TextMeshPro,DialogueBox> Dialogue = new ConditionalWeakTable<TextMeshPro,DialogueBox>();
    sealed class WorldRoute { public string Role; public Transform Parent; }
    static readonly ConditionalWeakTable<TextMeshPro,WorldRoute> World = new ConditionalWeakTable<TextMeshPro,WorldRoute>();
    static readonly FieldInfo BoxTextField = typeof(DialogueBox).GetField("textMesh",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    internal static TextMeshPro BoxText(DialogueBox box)
    {
        if (box==null || BoxTextField==null) return null;
        return BoxTextField.GetValue(box) as TextMeshPro;
    }

    internal static void Track(DialogueBox box)
    {
        if (box == null) return;
        var text=BoxText(box);
        if (text==null) return;
        Dialogue.Remove(text);
        Dialogue.Add(text,box);
    }

    internal static bool IsDialogue(TextMeshPro text)
    {
        if (text==null) return false;
        if (Dialogue.TryGetValue(text,out var box)) return box!=null && BoxText(box)==text;
        box=text.GetComponentInParent<DialogueBox>(true);
        if (box==null || BoxText(box)!=text) return false;
        Track(box);
        return true;
    }

    static string TargetAncestor(Component text)
    {
        if (text.GetComponentInParent<AreaTitle>(true) != null)
            return "area/boss title";
        if (text.GetComponentInParent<InventoryPane>(true) != null ||
            text.GetComponentInParent<InventoryPaneList>(true) != null ||
            text.GetComponentInParent<InventoryItemExtraDescription>(true) != null ||
            text.GetComponentInParent<QuestItemDescription>(true) != null)
            return "inventory/item description";
        return null;
    }

    internal static string WorldRole(TextMeshPro text)
    {
        if (text==null || text.gameObject.layer==DsPresentation.LAYER) return null;
        if (World.TryGetValue(text,out var found) && found.Parent==text.transform.parent) return found.Role;
        var role=IsDialogue(text) ? "dialogue" : TargetAncestor(text);
        World.Remove(text);
        World.Add(text,new WorldRoute { Role=role, Parent=text.transform.parent });
        return role;
    }

    // Scope title, pause and option labels to actual MenuScreen roots.
    // Upper gameplay and lower screen rendering keep their own routes.
    internal static bool IsFrontMenu(Component text)
    {
        if (text==null || text.gameObject.layer==DsPresentation.LAYER ||
            text.name==DsKoreanMenuMesh.ChildName) return false;
        for (var p=text.transform; p!=null; p=p.parent)
            if (p.GetComponent<MenuScreen>()!=null) return true;
        return false;
    }

    internal static bool IsGameMenu(TextMeshProUGUI text)
    {
        if (text==null || text.gameObject.layer==DsPresentation.LAYER ||
            text.name==DsKoreanMenuMesh.ChildName) return false;
        if (TargetAncestor(text)!=null || IsFrontMenu(text)) return true;
        if (text.canvas==null || text.canvas.renderMode==RenderMode.WorldSpace) return false;
        var gm=GameManager.instance;
        if (gm==null || !gm.IsGameplayScene()) return false;
        var ui=UIManager.instance;
        return ui!=null && text.transform.IsChildOf(ui.transform);
    }

}
