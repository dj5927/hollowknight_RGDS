// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Reflection;
using TeamCherry.Localization;
using TMProOld;
using UnityEngine;

internal sealed class HkLowerData
{
    internal sealed class Card
    {
        internal string Id,NameKey,DescriptionKey,NoteKey,Sheet;
        internal Sprite Icon;
        internal int Count=-1,Remaining=-1,Cost=-1;
        internal bool Equipped;
    }
    sealed class Stock
    {
        internal string Id,Path,Gate,Quantity,Name,Variant,VariantGate;
        internal Stock(string id,string path,string name,string gate=null,string quantity=null,string variant=null,string variantGate=null)
        {Id=id;Path=path;Name=name;Gate=gate;Quantity=quantity;Variant=variant;VariantGate=variantGate;}
    }
    const string I="Inv/Inv_Items/", E="Inv/Equipment/";
    static readonly Stock[] Equipment = {
      new Stock("nail",I+"Nail","NAIL1"),
      new Stock("geo",I+"Geo","GEO",null,"geo"),
      new Stock("focus",I+"Spell Focus","SPELL_FOCUS"),
      new Stock("fireball",I+"Spell Fireball","SPELL_FIREBALL",null,"fireballLevel","Inv_0025_spell_fireball_01_level2"),
      new Stock("quake",I+"Spell Quake","SPELL_QUAKE",null,"quakeLevel","Inv_0026_spell_quake_01_level2"),
      new Stock("scream",I+"Spell Scream","SPELL_SCREAM",null,"screamLevel","Inv_0024_spell_scream_01_level2"),
      new Stock("dream",I+"Dream Nail","DREAMNAIL_A","hasDreamNail","dreamOrbs",null,"dreamNailUpgraded"),
      new Stock("dreamgate",I+"Dream Gate","DREAMGATE","hasDreamGate"),
      new Stock("dashart",I+"Art Dash","ART_DASH","hasDashSlash"),
      new Stock("upperart",I+"Art Uppercut","ART_UPPER","hasUpwardSlash"),
      new Stock("cyclone",I+"Art Cyclone","ART_CYCLONE","hasCyclone"),
      new Stock("godfinder",I+"Godfinder","GODFINDER","hasGodfinder"),
      new Stock("dash",E+"Dash Cloak","DASH","hasDash",null,"SHADOWDASH","hasShadowDash"),
      new Stock("claw",E+"Mantis Claw","WALLJUMP","hasWalljump"),
      new Stock("superdash",E+"Super Dash","SUPERDASH","hasSuperDash"),
      new Stock("lantern",E+"Lantern","LANTERN","hasLantern"),
      new Stock("wings",E+"Double Jump","DOUBLEJUMP","hasDoubleJump"),
      new Stock("armour",E+"Acid Armour","ACIDARMOUR","hasAcidArmour"),
      new Stock("storekey",E+"Store Key","STOREKEY","hasSlykey"),
      new Stock("whitekey",E+"White Key","WHITEKEY","hasWhiteKey"),
      new Stock("waterkey",E+"Waterway Key","WATERWAYSKEY","hasWaterwaysKey"),
      new Stock("citykey",E+"City Key","CITYKEY","hasCityKey"),
      new Stock("lovekey",E+"Love Key","LOVEKEY","hasLoveKey"),
      new Stock("brand",E+"Kings Brand","KINGSBRAND","hasKingsBrand"),
      new Stock("tram",E+"Tram Pass","TRAM_PASS","hasTramPass"),
      new Stock("simplekey",E+"Simple Key","SIMPLEKEY",null,"simpleKeys"),
      new Stock("ore",E+"Ore","ORE",null,"ore"),
      new Stock("egg",E+"Rancid Egg","RANCIDEGG",null,"rancidEggs"),
      new Stock("flower",E+"Xun Flower","FLOWER","hasXunFlower",null,"FLOWER_BROKEN","xunFlowerBroken"),
      new Stock("relic1",E+"Trinket1","TRINKET1","foundTrinket1","trinket1"),
      new Stock("relic2",E+"Trinket2","TRINKET2","foundTrinket2","trinket2"),
      new Stock("relic3",E+"Trinket3","TRINKET3","foundTrinket3","trinket3"),
      new Stock("relic4",E+"Trinket4","TRINKET4","foundTrinket4","trinket4"),
    };
    const BindingFlags Instance=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    readonly Dictionary<string,Card> pool=new Dictionary<string,Card>(240);
    Card Fill(string id,string name,string desc,string sheet,Sprite icon,int count=-1,int remaining=-1,int cost=-1,bool equip=false,string note=null)
    {
        if(!pool.TryGetValue(id,out var c)){c=new Card{Id=id};pool[id]=c;}
        c.NameKey=name;c.DescriptionKey=desc;c.Sheet=sheet;c.Icon=icon;
        c.Count=count;c.Remaining=remaining;c.Cost=cost;c.Equipped=equip;c.NoteKey=note;
        return c;
    }
    readonly Dictionary<string,FieldInfo> pdFields=new Dictionary<string,FieldInfo>();
    readonly Dictionary<string,Sprite> namedVariants=new Dictionary<string,Sprite>();
    readonly Transform[] itemNodes=new Transform[Equipment.Length];
    Transform source;
    ChangeFontByLanguage fontSource;
    TextMeshPro defaultFontSource;
    CharmIconList charmSource;
    JournalEntryStats[] journal;
    bool triedVariants;
    readonly Dictionary<string,TMP_FontAsset> localeFonts=new Dictionary<string,TMP_FontAsset>();
    static readonly Dictionary<string,string> FontAssets=new Dictionary<string,string>() {
        ["KO"]="korean_body",["JA"]="japanese_body",["RU"]="russian_body",
        ["ZH"]="chinese_body",["ZH_TW"]="chinese_trad_body"
    };
    internal int JournalCount => journal==null ? 0 : journal.Length;
    internal bool Ready => source!=null&&defaultFontSource!=null&&itemNodes[0]!=null&&itemNodes[1]!=null&&charmSource!=null&&journal!=null;

    static T Read<T>(object target,string name) where T:class =>
      target==null ? null : target.GetType().GetField(name,Instance)?.GetValue(target) as T;

    internal bool Bind(Camera hud)
    {
        if(hud==null)return false;
        var inv=hud.transform.Find("Inventory");
        if(inv==source&&Ready)return true;
        source=inv; journal=null; charmSource=null; defaultFontSource=null; fontSource=null;
        if(inv==null||inv.parent!=hud.transform)return false;
        var label=inv.Find("Inv/Text Desc");
        if(label!=null){fontSource=label.GetComponent<ChangeFontByLanguage>();defaultFontSource=label.GetComponent<TextMeshPro>();}
        for(int i=0;i<Equipment.Length;++i)itemNodes[i]=inv.Find(Equipment[i].Path);
        var stockCharm=hud.transform.Find("Charm Icons");
        if(stockCharm!=null)charmSource=stockCharm.GetComponent<CharmIconList>();
        var monsterList=inv.Find("Journal/Enemy List");
        if(monsterList!=null)
        {
            var prefabs=Read<GameObject[]>(monsterList.GetComponent<JournalList>(),"list");
            if(prefabs!=null&&prefabs.Length>=80&&prefabs.Length<=240)
            {
                var records=new List<JournalEntryStats>(prefabs.Length);
                foreach(var g in prefabs)
                {
                    if(g==null)continue;
                    var t=g.GetComponent<JournalEntryStats>();
                    if(t!=null&&Read<string>(t,"playerDataName")!=null&&Read<string>(t,"convoName")!=null)
                        records.Add(t);
                }
                if(records.Count>=80)journal=records.ToArray();
            }
        }
        return Ready;
    }
    FieldInfo Pd(string key)
    {
        if(string.IsNullOrEmpty(key))return null;
        if(!pdFields.TryGetValue(key,out var f)){f=typeof(PlayerData).GetField(key,Instance);pdFields[key]=f;}
        return f;
    }
    bool Owned(PlayerData pd,string key) => Pd(key)?.GetValue(pd) is bool b && b;
    int Number(PlayerData pd,string key,int def=-1) => Pd(key)?.GetValue(pd) is int n?n:def;
    static Sprite Icon(Transform t) => t==null ? null : t.GetComponent<SpriteRenderer>()?.sprite;
    // Presentation only. Reuse the exact two stock decorations without
    // enabling/copying the upper inventory or borrowing its material.
    Sprite Ornament(string path,string expected)
    {
        var a=source==null?null:Icon(source.Find(path));
        return a!=null&&a.name==expected?a:null;
    }
    internal Sprite DividerArt()=>Ornament("Inv/Divider L","Inv_0017_divider");
    internal Sprite CursorArt()=>Ornament("Inv/Cursor/TL/TL Sprite","Inv_0014_selection_cursor");

    internal static string Locale() => Language.CurrentLanguage().ToString();
    internal static string Localize(string key,string sheet)
    {
        if(string.IsNullOrEmpty(key))return "";
        if(Language.Has(key,sheet))return Language.Get(key,sheet);
        var sheets=Language.GetSheets();
        if(sheets!=null)foreach(var actual in sheets)
            if(actual!=sheet&&Language.Has(key,actual))return Language.Get(key,actual);
        return "";
    }
    internal TMP_FontAsset Font(string lang)
    {
        string field=lang=="KO"?"fontKO":lang=="JA"?"fontJA":lang=="RU"?"fontRU":lang=="ZH"?"fontZH":lang=="ZH_TW"?"fontZH_TW":null;
        var ready=field==null?null:Read<TMP_FontAsset>(fontSource,field);
        if(ready!=null)return ready;
        if(!FontAssets.TryGetValue(lang,out var wanted))
        {
            var stockLatin=Read<TMP_FontAsset>(fontSource,"defaultFont");
            return stockLatin!=null?stockLatin:defaultFontSource?.font;
        }
        if(!localeFonts.TryGetValue(lang,out var available)||available==null)
        {
            foreach(var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if(f!=null&&f.name==wanted){available=f;localeFonts[lang]=f;break;}
        }
        return available; // never silently render Korean, Chinese or Japanese with a Latin font
    }
    static bool Spell(string id) => id=="fireball"||id=="quake"||id=="scream";
    Sprite Variant(string name)
    {
        if(string.IsNullOrEmpty(name))return null;
        if(!triedVariants)
        {
            triedVariants=true;
            foreach(var s in Resources.FindObjectsOfTypeAll<Sprite>())
                if(s!=null&&(s.name=="Inv_0024_spell_scream_01_level2"||s.name=="Inv_0025_spell_fireball_01_level2"||s.name=="Inv_0026_spell_quake_01_level2"))
                    namedVariants[s.name]=s;
        }
        return namedVariants.TryGetValue(name,out var r)?r:null;
    }
    internal void Items(PlayerData pd,List<Card> into)
    {
        into.Clear();
        for(int i=0;i<Equipment.Length;++i)
        {
            var a=Equipment[i];var obj=itemNodes[i];
            if(obj==null||(a.Gate!=null&&!Owned(pd,a.Gate))||(a.Id=="whitekey"&&Owned(pd,"usedWhiteKey")))continue;
            int count=Number(pd,a.Quantity);
            if(a.Quantity!=null&&(count<0||(a.Id!="geo"&&a.Id!="dream"&&count==0)))continue;
            var art=Icon(obj);string key=a.Name;
            if(a.Id=="nail")
            {
                int n=Math.Max(1,Math.Min(5,1+Number(pd,"nailSmithUpgrades",0)));
                key="NAIL"+n;
                art=Read<Sprite>(obj.GetComponent<InvNailSprite>(),"level"+n)??art;
            }
            else if(a.Id=="dream"||a.Id=="dreamgate"||a.Id=="dashart"||a.Id=="upperart"||a.Id=="cyclone"||a.Id=="flower")
            {
                var v=obj.GetComponent<InvItemDisplay>();
                bool upgraded=a.Id=="dream"?Owned(pd,"dreamNailUpgraded"):a.Id=="flower"?Owned(pd,"xunFlowerBroken"):true;
                art=Read<Sprite>(v,upgraded?"activeSprite":"inactiveSprite")??art;
                if(a.Id=="dream"&&upgraded)key="DREAMNAIL_B";
                if(a.Id=="flower"&&upgraded)key="FLOWER_BROKEN";
            }
            else if(a.Id=="dash"&&Owned(pd,"hasShadowDash"))key="SHADOWDASH";
            else if(a.Id=="godfinder")art=Read<Sprite>(obj.GetComponent<GodfinderInvIcon>(),"normalSprite")??art;
            else if(Spell(a.Id)&&count>1)art=Variant(a.Variant)??art;
            if(art==null)continue;
            into.Add(Fill(a.Id,"INV_NAME_"+key,"INV_DESC_"+key,"UI",art,count:Spell(a.Id)?-1:count));
        }
    }
    Sprite CharmArt(PlayerData pd,int id,Sprite[] table)
    {
        string variant=null;
        if(id==23&&Owned(pd,"fragileHealth_unbreakable"))variant="unbreakableHeart";
        if(id==24&&Owned(pd,"fragileGreed_unbreakable"))variant="unbreakableGreed";
        if(id==25&&Owned(pd,"fragileStrength_unbreakable"))variant="unbreakableStrength";
        if(id==40)
        {
            int level=Number(pd,"grimmChildLevel",0);
            if(level>=1&&level<=4)variant="grimmchildLevel"+level;
            else if(level==5)variant="nymmCharm";
        }
        return (variant==null?null:Read<Sprite>(charmSource,variant))??(id<table.Length?table[id]:null);
    }
    internal void Charms(PlayerData pd,List<Card> into)
    {
        into.Clear();
        var sprites=Read<Sprite[]>(charmSource,"spriteList");
        if(sprites==null||sprites.Length<41)return;
        for(int i=1;i<=40;++i)
        {
            if(!Owned(pd,"gotCharm_"+i))continue;
            var icon=CharmArt(pd,i,sprites);
            if(icon==null)continue;
            string n=i.ToString(),d=n;
            if((i==23&&Owned(pd,"fragileHealth_unbreakable"))||(i==24&&Owned(pd,"fragileGreed_unbreakable"))||(i==25&&Owned(pd,"fragileStrength_unbreakable")))n=d=n+"_G";
            else if(i>=23&&i<=25&&Owned(pd,"brokenCharm_"+i))d+="_BROKEN";
            else if(i==36){int v=Math.Max(0,Math.Min(2,Number(pd,"royalCharmState",0)));n=d=n+"_"+("ABC"[v]);}
            else if(i==40)
            {
                int v=Number(pd,"grimmChildLevel",0);
                if(v==4)d+="_F";else if(v==5)n=d=n+"_N";
            }
            into.Add(Fill("charm"+i,"CHARM_NAME_"+n,"CHARM_DESC_"+d,"UI",icon,
               cost:Number(pd,"charmCost_"+i),equip:Owned(pd,"equippedCharm_"+i)));
        }
    }
    internal void Monsters(PlayerData pd,List<Card> into)
    {
        into.Clear();
        if(journal==null||!Owned(pd,"hasJournal"))return;
        foreach(var enemy in journal)
        {
            if(enemy==null)continue;
            var id=Read<string>(enemy,"playerDataName");var loc=Read<string>(enemy,"convoName");
            if(string.IsNullOrEmpty(id)||string.IsNullOrEmpty(loc)||!Owned(pd,"killed"+id))continue;
            int remaining=Number(pd,"kills"+id);
            into.Add(Fill(id,"NAME_"+loc,"DESC_"+loc,"Journal",Read<Sprite>(enemy,"sprite"),
               remaining:remaining,note:remaining==0?"NOTE_"+loc:null));
        }
    }
}
