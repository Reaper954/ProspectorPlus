// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Reaper954
using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using MelonLoader;
using HarmonyLib;
using Items.Model;
using Planets.Objects;
using Players;
using Players.Services;
using Players.Inventory;
using Players.Network;
using UnityEngine;
using UnityEngine.InputSystem;
using Ships.Interface.Settings;
using Ships.Parts.Common;
using Research.Interface.Values;
using SDModKit.Game;
using SDModKit.UI;

[assembly: AssemblyVersion("4.1.2.0")]
[assembly: AssemblyFileVersion("4.1.2.0")]
[assembly: AssemblyTitle("Prospector Plus")]
[assembly: AssemblyCompany("Reaper954")]
[assembly: MelonInfo(typeof(ProspectorPlus), "Prospector Plus", "4.1.2", "Reaper954")]

internal static class MiningTree
{
    internal static readonly string[] Names={"Laser speed","Material yield","Beam reach","Stack size"};
    internal static readonly int[] start={3,3,2,0}, max={10,20,10,12};
    internal static int[] unlocked=(int[])start.Clone(), active=(int[])start.Clone();
    static readonly HashSet<uint> halves=new HashSet<uint>();
    internal static int Capacity(int n){ return n==12?255:20*(n+1); }
    internal static string Label(int b,int n){
        if(b==3) return Capacity(n).ToString();
        if(b==2) return (n*5)+" m";
        return (n/2)+(n%2==0?"x":".5x");
    }
    internal static void EndSession(){ halves.Clear(); }
    internal static byte Drop(uint item,byte amount,bool recycling){
        return recycling || amount==0 ? amount : Yield(item,amount);
    }
    internal static float Speed(){return active[0]*0.5f;}
    internal static float Range(float baseLength){return baseLength>0f ? active[2]*5f/baseLength : 1f;}
    internal static string Effect(int b,int n){
        string value=Label(b,n);
        switch(b){
            case 0:return value+" cutting speed";
            case 1:return value+" ore per rock on average";
            case 2:return value+" handheld laser reach";
            default:return value+" items per material stack";
        }
    }
    internal static byte Yield(uint id,byte count){
        int units=count*active[1];
        if(units>=510) return 255;
        if((units&1)!=0 && !halves.Add(id)){ halves.Remove(id); units++; }
        return (byte)(units/2);
    }
    internal static ItemDrop[] Price(int b,int next){
        int step=next-start[b];
        var cost=new List<ItemDrop>();
        cost.Add(new ItemDrop{ItemId=101,Quantity=(byte)(5*step)});
        if(step>=6) cost.Add(new ItemDrop{ItemId=102,Quantity=(byte)((step-5)*2)});
        return cost.ToArray();
    }
    internal static string Material(uint id){return id==101?"iron":"glass";}
    internal static string Cost(int b,int next){
        string line="";
        foreach(var v in Price(b,next)) line+=(line==""?"":"  +  ")+v.Quantity+" "+Material(v.ItemId);
        return line;
    }
    internal static bool Buy(int b,int next,Func<uint,int> count,Action<IEnumerable<ItemDrop>> take,
        Action<IEnumerable<ItemDrop>> refund,out string message){
        message="Tier unavailable.";
        if(next>max[b] || next!=unlocked[b]+1) return false;
        ItemDrop[] cost=Price(b,next);
        int[] before=new int[cost.Length];
        for(int i=0;i<cost.Length;i++){
            before[i]=count(cost[i].ItemId);
            if(before[i]<cost[i].Quantity){
                message="Need "+(cost[i].Quantity-before[i])+" more "+Material(cost[i].ItemId)+".";
                return false;
            }
        }
        bool valid=true;
        try{take(cost);}catch(Exception ex){valid=false;MelonLogger.Error(ex.ToString());}
        string receipt="";
        var returned=new List<ItemDrop>();
        for(int i=0;i<cost.Length;i++){
            uint id=cost[i].ItemId;
            int after=count(id), spent=before[i]-after;
            valid &= spent==cost[i].Quantity;
            receipt+=(i==0?"":"    ")+Material(id)+" "+before[i]+" -> "+after+" (-"+spent+")";
            while(spent>0){
                int chunk=Math.Min(255,spent);
                returned.Add(new ItemDrop{ItemId=id,Quantity=(byte)chunk});spent-=chunk;
            }
        }
        if(!valid){
            if(returned.Count>0) refund(returned);
            message="Charge mismatch. Purchase cancelled.";
            for(int i=0;i<cost.Length;i++) if(count(cost[i].ItemId)!=before[i])
                message="Refund incomplete. Check your inventory and mod log.";
            return false;
        }
        unlocked[b]=active[b]=next;
        message=Names[b]+" "+Label(b,next)+"   |   "+receipt;
        return true;
    }
}

public sealed class ProspectorPlus : MelonMod
{
    internal static ProspectorPlus Instance;
    internal const ushort StationId=4819;
    internal const string Asset="RichMiningStation";
    MelonPreferences_Category prefs;
    MelonPreferences_Entry<int>[] values=new MelonPreferences_Entry<int>[8];
    static readonly FieldInfo readerField=AccessTools.Field(typeof(TrackedPlayerServer),"_networkInventoryReader");
    PlayersServerTracker tracker;
    PartInteraction station;
    const string Owner="prospectorplus.station";
    bool inWorld,open;
    int hover=-1,iron=-1,glass=-1;
    float refresh;
    void Tune(){
        LaserTuning.SetRange(Owner,inWorld?MiningTree.Range(LaserTuning.BaseLength):1f);
        if(LaserTuning.SpeedAvailable)LaserTuning.SetSpeed(Owner,inWorld?MiningTree.Speed():1f);
    }
    void WorldChanged(bool entered){
        inWorld=entered;
        if(!entered){Close();tracker=null;MiningTree.EndSession();}
        Tune();
    }
    void RefreshInventory(){
        refresh=Time.unscaledTime+0.25f;
        iron=glass=-1;
        var p=LocalPlayer();
        if(p==null || readerField==null)return;
        var reader=readerField.GetValue(p) as PlayerNetworkInventoryReader;
        if(reader==null)return;
        iron=reader.GetItemQuantity(101);
        glass=reader.GetItemQuantity(102);
    }
    int selected;
    float nextBuy;
    string note="";
    public override void OnInitializeMelon(){
        Instance=this;
        prefs=MelonPreferences.CreateCategory("RichMiningTree");
        string[] names={"Speed","Yield","Reach","Stack"};
        for(int b=0;b<4;b++){
            values[b]=prefs.CreateEntry<int>(names[b]+"Unlocked",MiningTree.start[b]);
            values[b+4]=prefs.CreateEntry<int>(names[b]+"Selected",MiningTree.start[b]);
            MiningTree.unlocked[b]=Math.Max(MiningTree.start[b],Math.Min(MiningTree.max[b],values[b].Value));
            MiningTree.active[b]=b==3?MiningTree.unlocked[b]:Math.Max(MiningTree.start[b],Math.Min(MiningTree.unlocked[b],values[b+4].Value));
        }
        RecycleGuard.EnsurePatched();
        if(!LaserTuning.SpeedAvailable)LoggerInstance.Warning("SDModKit did not find the handheld mining laser.");
        CustomParts.Register(new CustomPartDefinition{Id=StationId,Name=Asset,Donor="ResearchTable",
            BuildMenuAfter="ResearchTable",AutoFinish=false,Configure=Configure});
        CustomParts.PartsReady+=Unlock;
        LoggerInstance.Msg("Mining station registered. Use the station in the Parts build menu.");
    }
    static void Configure(PartSettings settings,GameObject obj){
        settings.fullLabel="Mining Upgrade Station";
        settings.description="Interact to improve laser speed, yield, beam reach and material stacks.";
        settings.localizedDescription=null;
        var iron=ItemCatalog.ById(101);
        if(iron!=null) AccessTools.Field(typeof(PartSettings),"buildingCost").SetValue(settings,
            new List<ItemInstance>{new ItemInstance(iron,10)});
        else MelonLogger.Warning("Station uses the research table build cost. Iron settings unavailable.");
        foreach(var part in obj.GetComponentsInChildren<PartInteraction>(true))
            part.gameObject.AddComponent<MiningStationMarker>();
        try{ReplaceVisual(obj);}catch(Exception ex){MelonLogger.Error(ex.ToString());}
        MelonLogger.Msg("Mining station prepared with "+obj.GetComponentsInChildren<MiningStationMarker>(true).Length+" interaction points.");
    }
    static Mesh model;
    static Material surface;
    static Mesh ReadModel(){
        using(var stream=typeof(ProspectorPlus).Assembly.GetManifestResourceStream("mesh.bin"))
        using(var reader=new System.IO.BinaryReader(stream)){
            int n=reader.ReadInt32(),m=reader.ReadInt32();
            var v=new Vector3[n];var normals=new Vector3[n];var uv=new Vector2[n];var indices=new int[m];
            for(int j=0;j<n;j++)v[j]=new Vector3(-reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int j=0;j<n;j++)normals[j]=new Vector3(-reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int j=0;j<n;j++)uv[j]=new Vector2(reader.ReadSingle(),1-reader.ReadSingle());
            for(int j=0;j<m;j+=3){
                indices[j]=reader.ReadInt32();indices[j+2]=reader.ReadInt32();indices[j+1]=reader.ReadInt32();
            }
            var mesh=new Mesh();
            mesh.name="Prospector Plus console";mesh.hideFlags=HideFlags.HideAndDontSave;
            mesh.vertices=v;mesh.normals=normals;mesh.uv=uv;mesh.triangles=indices;
            mesh.RecalculateBounds();mesh.RecalculateTangents();return mesh;
        }
    }
    static void ReplaceVisual(GameObject obj){
        // The game clones just IShipPartVisual.GameObject, not the whole interactive prefab.
        var visual=obj.GetComponentInChildren<Ships.Parts.Common.Model.Reactions.IShipPartVisual>(true);
        if(visual==null || visual.GameObject==null)throw new Exception("Using native model: missing station visual");
        var mount=visual.GameObject.transform;
        var old=mount.GetComponentsInChildren<MeshRenderer>(true);
        Bounds bounds=new Bounds();bool started=false;
        Material fallback=null;
        foreach(var r in old){
            var filter=r.GetComponent<MeshFilter>();
            if(filter==null || filter.sharedMesh==null)continue;
            if(fallback==null && r.sharedMaterial!=null)fallback=r.sharedMaterial;
            var box=filter.sharedMesh.bounds;
            var local=obj.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;
            for(int i=0;i<8;i++){
                var p=local.MultiplyPoint3x4(new Vector3((i&1)==0?box.min.x:box.max.x,(i&2)==0?box.min.y:box.max.y,(i&4)==0?box.min.z:box.max.z));
                if(!started){bounds=new Bounds(p,Vector3.zero);started=true;}else bounds.Encapsulate(p);
            }
        }
        if(!started || bounds.size.x<=0 || bounds.size.z<=0)throw new Exception("No station footprint");
        if(model==null)model=ReadModel();
        if(surface==null){
            var shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if(shader!=null && !shader.isSupported)shader=null;
            if(shader==null && fallback==null)throw new Exception("Missing station material");
            var mat=shader!=null?new Material(shader):new Material(fallback);
            var tex=Texture("console.jpg");
            mat.name="Prospector Plus enamel";mat.hideFlags=HideFlags.HideAndDontSave;
            mat.mainTexture=tex;
            if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",tex);
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",Color.white);
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",0.37f);
            if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",0.18f);
            if(mat.HasProperty("_Cull"))mat.SetFloat("_Cull",0);
            if(mat.HasProperty("_EmissionMap")){
                mat.SetTexture("_EmissionMap",tex);mat.SetColor("_EmissionColor",Color.white*0.18f);
                mat.EnableKeyword("_EMISSION");
            }
            surface=mat;
        }
        var root=new GameObject("Ore analysis console");
        root.transform.SetParent(obj.transform,false);
        root.layer=mount.gameObject.layer;
        var size=model.bounds.size;
        float scale=Math.Min(bounds.size.x/size.x,bounds.size.z/size.z);
        root.transform.localScale=Vector3.one*scale;
        root.transform.localPosition=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)-
            new Vector3(model.bounds.center.x,model.bounds.min.y,model.bounds.center.z)*scale;
        // Preserve the placement computed in part space, including the base height.
        if(mount!=obj.transform) root.transform.SetParent(mount,true);
        if(root.transform.parent!=mount || !(scale>0f) || float.IsInfinity(scale))
            throw new Exception("Using native model: invalid console transform");
        root.AddComponent<MeshFilter>().sharedMesh=model;
        var renderer=root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=surface;
        if(surface.shader==null || !surface.shader.isSupported){
            renderer.enabled=false;
            throw new Exception("Using native model: unsupported console shader");
        }
        renderer.renderingLayerMask=old[0].renderingLayerMask;
        root.layer=old[0].gameObject.layer;
        foreach(var r in old){r.enabled=false;r.forceRenderingOff=true;}
        MelonLogger.Msg("Console attached to "+mount.name+" at scale "+scale);
    }
    static readonly Color[] accent={new Color32(57,231,255,255),new Color32(255,191,57,255),new Color32(207,151,255,255),new Color32(85,243,178,255)};
    static readonly Color line=new Color32(54,75,95,255);
    static Texture2D atlas;
    static byte[] ReadAsset(string name){
        using(var stream=typeof(ProspectorPlus).Assembly.GetManifestResourceStream(name))
        using(var reader=new System.IO.BinaryReader(stream))return reader.ReadBytes((int)stream.Length);
    }
    static Texture2D Texture(string name){
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,true);
        if(!ImageConversion.LoadImage(tex,ReadAsset(name),true))throw new Exception("Invalid texture "+name);
        tex.name=name;tex.hideFlags=HideFlags.HideAndDontSave;
        tex.filterMode=FilterMode.Trilinear;
        return tex;
    }
    void BranchCard(int i){
        if(atlas==null)atlas=Texture("icons.png");
        float x=24+i*169;
        Rect r=new Rect(x,67,164,88);
        Color c=accent[i];
        bool selectedCard=i==selected;
        Fill(r,selectedCard?c:line);
        Fill(new Rect(x+2,69,160,84),Color.Lerp(panel,c,selectedCard?.13f:r.Contains(Event.current.mousePosition)?.08f:0));
        GUI.DrawTextureWithTexCoords(new Rect(x+6,79,48,48),atlas,new Rect(i%2*.5f,i<2?.5f:0,.5f,.5f));
        Print(new Rect(x+58,77,102,21),MiningTree.Names[i],14,text);
        Print(new Rect(x+58,98,102,29),MiningTree.Label(i,MiningTree.active[i]),21,c);
        int total=MiningTree.max[i]-MiningTree.start[i]+1;
        int count=MiningTree.unlocked[i]-MiningTree.start[i]+1;
        for(int t=0;t<total;t++)Fill(new Rect(x+11+t*142f/total,137,142f/total-1.5f,6),t<count?c:line);
        if(GUI.Button(r,GUIContent.none,GUIStyle.none))Tab(i);
    }
    Rect Node(int j,int cols){
        int row=j/cols,col=row%2==0?j%cols:cols-1-j%cols;
        float pitch=672f/cols;
        return new Rect(24+col*pitch+9,205+row*51,pitch-18,37);
    }
    void Tree(int b,int level,int first,int last){
        int count=last-first+1;
        int cols=count<=10?(count+1)/2:6;
        Color c=accent[b];
        Print(new Rect(25,163,440,29),MiningTree.Names[b]+"   /   "+(level-first+1)+" of "+count+" tiers unlocked",16,text);
        Print(new Rect(491,163,220,29),"Maximum   "+MiningTree.Label(b,last),15,c,true);
        for(int j=1;j<count;j++){
            var a=Node(j-1,cols).center;var z=Node(j,cols).center;
            Fill(new Rect(Math.Min(a.x,z.x)-1,Math.Min(a.y,z.y)-1,Math.Abs(a.x-z.x)+3,Math.Abs(a.y-z.y)+3),first+j<=level?c:line);
        }
        for(int n=first;n<=last;n++){
            Rect r=Node(n-first,cols);
            if(r.Contains(Event.current.mousePosition))hover=n;
            bool locked=n>level,on=n==MiningTree.active[b],next=n==level+1;
            Fill(r,on||next?c:line);
            Fill(new Rect(r.x+1,r.y+1,r.width-2,r.height-2),on?c:locked?panel:Color.Lerp(panel,c,r.Contains(Event.current.mousePosition)?.38f:.18f));
            Color fg=on?ink:locked&&!next?muted:next?c:text;
            if(locked){
                float x=r.x+11,y=r.y+11;
                Fill(new Rect(x+2,y,8,8),fg);Fill(new Rect(x+4,y+2,4,6),panel);
                Fill(new Rect(x,y+6,12,9),fg);Fill(new Rect(x+5,y+9,2,4),panel);
            }
            Print(new Rect(r.x+(locked?9:0),r.y,r.width,r.height),MiningTree.Label(b,n),16,fg,true);
            if(!locked && b!=3 && GUI.Button(r,GUIContent.none,GUIStyle.none))Choose(n);
        }
        if(count<=10) Print(new Rect(26,303,660,34),b==2?"Select an unlocked range for your handheld mining laser.":"Select an unlocked speed to change how fast your laser cuts.",15,muted);
    }
    static void Unlock(){
        var part=CustomParts.Get(StationId);
        if(part==null) return;
        foreach(var r in Resources.FindObjectsOfTypeAll<ResearchSettings>()){
            if(r.id!=0 || r.unlockedParts==null || !Array.Exists(r.unlockedParts,x=>x!=null && x.id==22)) continue;
            if(Array.Exists(r.unlockedParts,x=>x!=null && x.id==StationId)) continue;
            var list=new List<PartSettings>(r.unlockedParts);
            list.Add(part); r.unlockedParts=list.ToArray();
            MelonLogger.Msg("Mining station added to Starting Parts.");
        }
    }
    void Save(){
        for(int b=0;b<4;b++){
            values[b].Value=MiningTree.unlocked[b]; values[b+4].Value=MiningTree.active[b];
        }
        Tune();
        try{prefs.SaveToFile(false);}catch(Exception ex){note="Could not save upgrades. See log."; LoggerInstance.Error(ex.ToString());}
    }
    internal void Open(PartInteraction source){
        if(open || ModalInput.Held) return;
        station=source; note=""; tracker=UnityEngine.Object.FindAnyObjectByType<PlayersServerTracker>();
        ModalInput.Capture(); open=true; refresh=0; iron=glass=-1;
    }
    void Close(){if(open){open=false;station=null;ModalInput.Release();}}
    public override void OnLateUpdate(){if(open) ModalInput.Hold();}
    public override void OnUpdate(){
        bool now=GameRefs.InWorld;
        if(now!=inWorld)WorldChanged(now);
        if(!open)return;
        if(Time.unscaledTime>=refresh)RefreshInventory();
        if(station==null || !station.gameObject.activeInHierarchy){Close();return;}
        var k=Keyboard.current;
        if(k==null)return;
        if(k.escapeKey.wasPressedThisFrame){Close();return;}
        if(k.upArrowKey.wasPressedThisFrame) Tab((selected+3)%4);
        if(k.downArrowKey.wasPressedThisFrame) Tab((selected+1)%4);
        if(k.leftArrowKey.wasPressedThisFrame) Choose(MiningTree.active[selected]-1);
        if(k.rightArrowKey.wasPressedThisFrame) Choose(MiningTree.active[selected]+1);
    }
    void Tab(int b){selected=b;note="";}
    void Choose(int n){
        if(selected==3 || n<MiningTree.start[selected] || n>MiningTree.unlocked[selected])return;
        MiningTree.active[selected]=n;note="";Save();
    }
    TrackedPlayerServer LocalPlayer(){
        if(!FishNet.InstanceFinder.IsHostStarted || tracker==null)return null;
        var conn=FishNet.InstanceFinder.ClientManager.Connection;
        if(conn!=null)foreach(var player in tracker.ActivePlayers) if(player.ConnectionId==conn.ClientId)return player;
        return null;
    }
    void Purchase(int b){
        if(Time.unscaledTime<nextBuy)return;
        nextBuy=Time.unscaledTime+0.7f;
        var p=LocalPlayer();
        if(p==null){note="Only the local host can purchase upgrades.";return;}
        var reader=readerField==null?null:readerField.GetValue(p) as PlayerNetworkInventoryReader;
        if(reader==null){note="Inventory unavailable. No payment taken.";return;}
        if(MiningTree.Buy(b,MiningTree.unlocked[b]+1,reader.GetItemQuantity,p.RemoveItemsFromInventory,p.AddItemsToInventory,out note)) Save();
        refresh=0; LoggerInstance.Msg(note);
    }
    static readonly Color ink=new Color32(12,21,32,255), panel=new Color32(23,37,51,255),
        muted=new Color32(165,185,203,255), text=new Color32(238,246,255,255),
        cyan=new Color32(80,225,211,255), gold=new Color32(255,191,99,255);
    GUIStyle style;
    void Fill(Rect r,Color c){ GUI.color=c; GUI.DrawTexture(r,Texture2D.whiteTexture); GUI.color=Color.white; }
    void Print(Rect r,string s,int size,Color c,bool middle=false)
    {
        style.fontSize=size; style.normal.textColor=c;
        style.alignment=middle?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        GUI.Label(r,s,style);
    }
    bool Button(Rect r,string s,Color bg,Color fg,bool enabled=true)
    {
        bool hover=enabled && r.Contains(Event.current.mousePosition);
        Fill(r,hover?Color.Lerp(bg,Color.white,0.18f):bg);
        Print(r,s,15,fg,true);
        return enabled && GUI.Button(r,GUIContent.none,GUIStyle.none);
    }

    public override void OnGUI()
    {
        if(!open) return;
        if(style==null) style=new GUIStyle(GUI.skin.label);
        Matrix4x4 old=GUI.matrix; Color oldColor=GUI.color; int depth=GUI.depth;
        float scale=Math.Min(1.35f,Math.Min(Screen.width/748f,Screen.height/566f));
        GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-720*scale)/2,(Screen.height-542*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
        GUI.depth=-900;

        try{
            Fill(new Rect(0,0,720,542),ink);
            Print(new Rect(26,15,535,40),"Prospector Plus  /  Mining Upgrade Station",23,text);
            if(Button(new Rect(577,19,116,33),"Close   Esc",panel,text)){Close();return;}
            for(int i=0;i<4;i++)BranchCard(i);
            int b=selected,level=MiningTree.unlocked[b],last=MiningTree.max[b];
            hover=-1; Tree(b,level,MiningTree.start[b],last);
            Fill(new Rect(24,352,670,77),panel);
            if(level<last){
                int next=level+1;
                Print(new Rect(40,355,433,27),"Next   /   "+MiningTree.Effect(b,next),15,accent[b]);
                int x=40;
                foreach(var cost in MiningTree.Price(b,next)){
                    int have=cost.ItemId==101?iron:glass;
                    string resource=cost.ItemId==101?"Iron":"Glass";
                    string amount=have<0?"?":have.ToString();
                    Print(new Rect(x,383,215,35),resource+"   "+amount+" / "+cost.Quantity,17,have<0?muted:have<cost.Quantity?gold:text);
                    x+=212;
                }
                if(Button(new Rect(489,367,188,46),"Buy "+MiningTree.Label(b,next),accent[b],ink))Purchase(b);
            }else Print(new Rect(42,370,620,36),"Fully upgraded   /   "+MiningTree.Effect(b,last),19,accent[b]);
            string help=iron<0?"Only the local host can buy upgrades.": "Materials shown as owned / required, including the toolbar.";
            Print(new Rect(25,438,670,34),note==""?help:note,16,note==""?muted:gold);
            if(hover>=0){
                string state=hover==MiningTree.active[b]?"Active":hover<=level?"Unlocked":hover==level+1?"Next":"Locked";
                string price=hover>level?"    /    Tier cost   "+MiningTree.Cost(b,hover):"";
                Print(new Rect(25,481,674,38),state+"   /   "+MiningTree.Effect(b,hover)+price,15,accent[b]);
            }else Print(new Rect(25,481,674,38),"Hover over a tier to preview it. Arrow keys switch branches and unlocked levels.",15,muted);
        }finally{GUI.matrix=old;GUI.color=oldColor;GUI.depth=depth;}
    }
}

[HarmonyPatch]
internal static class StationVisualCheck
{
    static bool seenPreview,seenPlaced;
    static IEnumerable<MethodBase> TargetMethods(){
        yield return AccessTools.Method(typeof(Ships.Visuals.ShipPartInstancer),"InstantiatePartVisuals");
        yield return AccessTools.Method(typeof(Ships.Visuals.ShipPartInstancer),"InstantiatePartPreview");
    }
    static void Postfix(PartSettings __0,GameObject __result,MethodBase __originalMethod){
        if(__0==null || __0.id!=ProspectorPlus.StationId || __result==null)return;
        var child=__result.transform.Find("Ore analysis console");
        var mesh=child==null?null:child.GetComponent<MeshFilter>();
        var renderer=child==null?null:child.GetComponent<MeshRenderer>();
        bool preview=__originalMethod.Name=="InstantiatePartPreview";
        bool valid=mesh!=null && mesh.sharedMesh!=null && renderer!=null && renderer.sharedMaterial!=null &&
            renderer.sharedMaterial.shader!=null && renderer.sharedMaterial.shader.isSupported;
        if(valid){
            child.gameObject.SetActive(true);
            renderer.forceRenderingOff=false;
            renderer.enabled=true;
        }else{
            if(renderer!=null)renderer.enabled=false;
            foreach(var native in __result.GetComponentsInChildren<MeshRenderer>(true)){
                if(native==renderer)continue;
                native.forceRenderingOff=false;
                native.enabled=true;
            }
        }
        if(preview?seenPreview:seenPlaced)return;
        if(preview)seenPreview=true;else seenPlaced=true;
        MelonLogger.Msg((preview?"Station preview":"Placed station")+
            (valid?" contains console mesh, vertices "+mesh.sharedMesh.vertexCount:" using native model fallback"));
    }
}

public sealed class MiningStationMarker : MonoBehaviour {}
[HarmonyPatch(typeof(PartInteraction),"Interact")]
internal static class StationInteraction
{
    static bool Prefix(PartInteraction __instance,Players.Interface.Model.InteractionType __0,ref bool __result){
        if((int)__0!=0 || __instance.GetComponent<MiningStationMarker>()==null)return true;
        ProspectorPlus.Instance.Open(__instance); __result=true;return false;
    }
}

[HarmonyPatch]
internal static class StackPatch
{
    static readonly Type tx=AccessTools.Inner(typeof(PlayerInventoryTransactions),"InventoryTransaction");
    static readonly FieldInfo accessor=AccessTools.Field(tx,"_accessor");
    static readonly FieldInfo bag=AccessTools.Field(AccessTools.Inner(typeof(PlayerInventoryTransactions),"InventoryAccessor"),"_state");
    static readonly FieldInfo bar=AccessTools.Field(AccessTools.Inner(typeof(PlayerInventoryTransactions),"ToolBarAccessor"),"_state");
    static IEnumerable<MethodBase> TargetMethods(){
        yield return AccessTools.Method(tx,"TryAddItem");
        yield return AccessTools.Method(typeof(PlayerInventoryTransactions),"MoveItem");
        yield return AccessTools.Method(typeof(PlayerInventoryTransactions),"MoveSplitItem");
    }
    static byte Limit(ItemSettings item,object destination){
        byte original=item.maxStackSize;
        if(original<=1 || item.isGas || item.isFluid || item.toolSettings!=null || MiningTree.active[3]==0)return original;
        object slots=accessor.GetValue(destination);
        FieldInfo field=bag.DeclaringType.IsInstanceOfType(slots)?bag:bar.DeclaringType.IsInstanceOfType(slots)?bar:null;
        if(field==null)return original;
        var owner=field.GetValue(slots) as PlayerNetworkState;
        if(owner==null || !owner.IsHost)return original;
        return (byte)Math.Max((int)original,MiningTree.Capacity(MiningTree.active[3]));
    }
    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod){
        bool add=__originalMethod.Name=="TryAddItem";
        bool subtract=false;
        foreach(var ins in instructions){
            FieldInfo f=ins.operand as FieldInfo;
            if(ins.opcode==OpCodes.Ldfld && f!=null && f.Name=="maxStackSize" && f.DeclaringType==typeof(ItemSettings)){
                // Destination transaction is local 1 in the two move methods.
                ins.opcode=add?OpCodes.Ldarg_0:OpCodes.Ldloc_1;ins.operand=null;
                yield return ins;
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(StackPatch),"Limit"));
                continue;
            }
            // Avoid a negative free-space count wrapping to a byte on an oversized stack.
            if(add && subtract && ins.opcode==OpCodes.Conv_U1){
                yield return new CodeInstruction(OpCodes.Ldc_I4_0);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Math),"Max",new Type[]{typeof(int),typeof(int)}));
            }
            subtract=ins.opcode==OpCodes.Sub;
            yield return ins;
        }
    }
}
[HarmonyPatch(typeof(MinablePlanetObject),"GetItemDrop")]
internal static class ProspectorPlusPatch
{
    static void Postfix(ref ItemDrop __result)
    {
        __result.Quantity=MiningTree.Drop(__result.ItemId,__result.Quantity,RecycleGuard.Recycling);
    }
}

