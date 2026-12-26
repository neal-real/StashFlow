using System;
using HarmonyLib;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using EFT.UI;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace StashFlow;
[BepInPlugin("local.spt5.stashflow","Neal-StashFlow","0.1.39")]
[BepInDependency("com.sptushonka.core", BepInDependency.DependencyFlags.HardDependency)]
public sealed class Entry:BasePlugin{
    public static ManualLogSource Logbook;
    public override void Load(){
        Logbook=Log;Options.Init(Config);Lobby.Install(AddComponent<Driver>());
        BepInEx.Logging.Logger.Listeners.Add(new MarketWatch());
        OfferGuard.Install();
        try{
            new Harmony("local.spt5.stashflow.menu").Patch(
                AccessTools.Method(typeof(ItemUiContext),"ShowContextMenu",new[]{typeof(ItemContext),typeof(Vector2)}),
                prefix:new HarmonyMethod(typeof(MenuTarget),nameof(MenuTarget.Capture)));
            Log.LogInfo("StashFlow context capture installed");
        }catch(Exception e){Log.LogWarning("StashFlow context fallback: "+e.Message);}
        try{
            new Harmony("local.spt5.stashflow.dialog").Patch(
                AccessTools.Method(typeof(InventoryScreen),"TranslateCommand",new[]{typeof(EFT.InputSystem.ECommand)}),
                prefix:new HarmonyMethod(typeof(DialogEscape),nameof(DialogEscape.Prefix)));
            Log.LogInfo("SF-DIALOG inventory Escape installed");
        }catch(Exception e){Log.LogError("SF-DIALOG inventory Escape unavailable "+e);}
        Log.LogInfo("StashFlow 0.1.39 ready | F12 settings registered");
    }
}
internal static class DialogEscape {
    public static bool Prefix(InventoryScreen __instance,EFT.InputSystem.ECommand __0,
            ref EFT.InputSystem.InputNode.ETranslateResult __result){
        if(__0!=EFT.InputSystem.ECommand.Escape)return true;
        try{
            if(!Lobby.Active||!Lobby.Host.RequestDismiss(__instance))return true;
            __result=EFT.InputSystem.InputNode.ETranslateResult.Block;
            return false;
        }catch(Exception e){Entry.Logbook.LogWarning("SF-DIALOG "+e.Message);return true;}
    }
}
internal static class MenuTarget{
    internal static Item Last;
    internal static float Stamp;
    internal static bool Quick;
    public static void Capture(ItemContext __0){
        if(Lobby.RaidBlocked)return;
        if(!Lobby.Active){Lobby.Recover("context menu");return;}
        try{Last=__0?.Item;Quick=Input.GetKey(KeyCode.Q)&&(Input.GetMouseButton(1)||Input.GetMouseButtonUp(1));Stamp=Time.unscaledTime;}catch{Last=null;}
    }
}
internal sealed class Shield{
    GameObject root;
    RectTransform panel;
    float retryAt;
    bool visible;Rect last;
    public bool Protect(Rect r){
        if(Time.unscaledTime<retryAt)return false;
        try{Set(r);return true;}
        catch(Exception e){
            Hide();Destroy();root=null;panel=null;retryAt=Time.unscaledTime+10;
            Entry.Logbook.LogError("StashFlow UI | input shield unavailable: "+e);
            return false;
        }
    }
    void Set(Rect r){
        if(!root){
            visible=false;root=new GameObject("StashFlow.Input");
            var c=root.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=32000;
            root.AddComponent<GraphicRaycaster>();
            var node=new GameObject("StashFlow.Area");
            node.transform.SetParent(root.transform,false);
            var img=node.AddComponent<Image>();
            img.color=new Color(0,0,0,.001f);img.raycastTarget=true;
            panel=img.rectTransform;panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(0,1);
        }
        if(visible&&last==r)return;
        if(!visible)root.SetActive(true);
        visible=true;last=r;
        panel.sizeDelta=new Vector2(r.width,r.height);
        panel.anchoredPosition=new Vector2(r.x,-r.y);
    }
    public void Hide(){if(visible&&root)root.SetActive(false);visible=false;}
    public void Destroy(){if(root)Object.Destroy(root);}
}
public sealed class Driver:MonoBehaviour{
    public Driver(IntPtr p):base(p){}
    readonly HashSet<string> ignore=new();
    readonly Shield block=new();
    readonly Shield menuBlock=new();
    readonly string[] actions={"仅入库","角色入库","仓库散件","仓库散件售卖","重设标签","大整理"};
    readonly string[] dockEnglish={"Move to Stash\n(No Sorting)","Move to Stash\n& Sort into Cases","Sort Loose\nStash Items","Sell Loose\nStash Items","Reset Case Tags","Organize All"};
    readonly int[] tabRows={0,1,2,4,5};
    readonly int[] commands={14,1,2,11,3,4};
    string anchor;
    GUIStyle dock;
    InventoryScreen screen;
    InventoryController ctl;
    Plan preview;
    Runner runner;
    Item context;
    string checkedId,marketHint;
    readonly MarketQuote quote=new();
    int reportPage,reportSeen,reportSize=6;
    bool reportOpen;
    GUIStyle reportText;
    [HideFromIl2Cpp]
    void ReportKeys(){
        if(offer.Busy)return;
        if(reportSeen!=offer.ReportVersion){
            reportSeen=offer.ReportVersion;
            reportOpen=false;reportPage=0;
        }
        if(open||menu||settings||runner!=null||offer.Report.Count==0)return;
        if(Input.GetKeyDown(KeyCode.End))reportOpen=!reportOpen;
        if(!reportOpen)return;
        if(Input.GetKeyDown(KeyCode.PageUp))reportPage--;
        if(Input.GetKeyDown(KeyCode.PageDown))reportPage++;
    }
    [HideFromIl2Cpp]
    void DrawReport(){
        if(!reportOpen||offer.Busy||open||menu||settings||runner!=null||offer.Report.Count==0)return;
        reportSize=Math.Clamp((Screen.height-210)/48,1,8);
        int pages=1+(offer.Report.Count-1)/reportSize;
        reportPage=Math.Clamp(reportPage,0,pages-1);
        int start=reportPage*reportSize,n=Math.Min(reportSize,offer.Report.Count-start);
        float width=Math.Min(Screen.width-28,1020),left=(Screen.width-width)/2,top=quoteMessage!=null&&Time.unscaledTime<quoteUntil?122:64;
        var prev=GUI.color;
        GUI.color=new Color(.035f,.085f,.09f,.97f);
        GUI.DrawTexture(new Rect(left,top,width,46+48*n),Texture2D.whiteTexture);
        GUI.color=new Color(.68f,1,.91f,1);
        GUI.Label(new Rect(left+14,top+6,width-28,30),Words.Show($"整枪售卖明细    {reportPage+1} / {pages}      PgUp / PgDn 翻页      End 收起或重看"),text);
        reportText??=new GUIStyle(text){wordWrap=true,fontSize=14};
        for(int j=0;j<n;j++){
            var line=offer.Report[start+j];
            GUI.color=line.Contains("跳过")?new Color(1,.78f,.48f,1):Color.white;
            GUI.Label(new Rect(left+14,top+38+48*j,width-28,47),Words.Show(line),reportText);
        }
        GUI.color=prev;
    }
    string quoteName,quoteMessage;
    Item pendingQuote;
    float quoteUntil;
    [HideFromIl2Cpp]
    void ReadPrice(Item target){
        MarketState.Tick(true);
        pendingQuote=MarketState.Pending?target:null;
        quote.Reset();
        if(pendingQuote==null)quote.Begin(target,ctl.Inventory.Stash,ignore);
        quoteName=target.ShortName;
        if(string.IsNullOrEmpty(quoteName)||quoteName==target.StringTemplateId)quoteName="物品 · "+target.Id[^5..];
        if(quoteName.Length>25)quoteName=quoteName.Substring(0,24)+"…";
        quoteMessage=null;
    }
    [HideFromIl2Cpp]
    void RefreshPrice(bool menuVisible){
        if(pendingQuote!=null){
            if(MarketState.Pending)return;
            var target=pendingQuote;pendingQuote=null;
            quote.Begin(target,ctl.Inventory.Stash,ignore);
        }
        quote.AdvanceDisplay(menuVisible);
        if(quote.Label==null||quote.Label==quoteMessage)return;
        quoteMessage=quote.Label;
        quoteUntil=Time.unscaledTime+15f;
    }
    [HideFromIl2Cpp]
    void CheckListing(Item item){
        if(item?.Id==checkedId)return;
        quote.Reset();checkedId=item?.Id;marketHint="跳蚤未就绪";
        if(item==null)return;
        try{
            var market=ItemUiContext.Instance?._ragfair;
            if(market==null||!market.Available)return;
            if(!item.CanSellOnRagfair){marketHint="跳蚤限制上架";return;}
            bool ok=market.CanBeSelectedAtRagfair(item,ctl,out var reason);
            marketHint=ok?"跳蚤允许选择":"跳蚤不可选择";
            if(!ok)Entry.Logbook.LogInfo("SF-OFFER check "+item.Id+" "+reason);
        }catch(Exception e){marketHint="跳蚤检查不可用";Entry.Logbook.LogWarning("SF-OFFER check "+e.Message);}
    }
    readonly QuickOffer offer=new();
    bool qDown;
    GUIStyle text,button;
    Font font;
    string msg="先选操作查看预览，确认后才提交。";
    string file;
    readonly Exclusions exclusions=new();
    bool ready,open,menu,settings,wasMenu,protectedInput,protectedMenu;
    SimpleStashPanel stash;
    string state;
    float openingUntil,clickedAt,nextCheck,nextPanel;
    Item clicked;
    [HideFromIl2Cpp]
    bool State(string value,bool valid=false){
        if(state!=value){state=value;Entry.Logbook.LogInfo("StashFlow UI | "+value);}
        return valid;
    }
    [HideFromIl2Cpp]
    static bool BoundsOf(Component node,out Rect bounds){
        bounds=default;
        try{
            if(!node||!node.gameObject.activeInHierarchy)return false;
            var rt=node.GetComponent<RectTransform>();
            var canvas=node.GetComponentInParent<Canvas>();
            if(!rt||!canvas)return false;
            var root=canvas.rootCanvas;
            var camera=root.renderMode==RenderMode.ScreenSpaceOverlay?null:root.worldCamera;
            var r=rt.rect;
            var a=RectTransformUtility.WorldToScreenPoint(camera,rt.TransformPoint(new Vector3(r.xMin,r.yMin,0)));
            var b=RectTransformUtility.WorldToScreenPoint(camera,rt.TransformPoint(new Vector3(r.xMax,r.yMax,0)));
            if(!(a.x>=-2&&b.x<=Screen.width+2&&a.y>=-2&&b.y<=Screen.height+2&&b.x-a.x>8&&b.y-a.y>8))return false;
            bounds=new Rect(a.x,Screen.height-b.y,b.x-a.x,b.y-a.y);
            return true;
        }catch{return false;}
    }
    int cmd,page,revision;

    bool dismiss;
    internal bool Ready=>ready;
    [HideFromIl2Cpp]
    internal bool RequestDismiss(InventoryScreen origin){
        if(!open&&!offer.Reviewing)return false;
        var action=DialogInput.Resolve(ready&&enabled&&!Lobby.RaidBlocked,
            screen&&origin&&screen.Pointer==origin.Pointer&&screen.gameObject.activeInHierarchy&&screen.CurrentTab==EInventoryTab.Gear,
            settings||Options.Visible()==true,open,offer.Reviewing,runner!=null);
        if(action==DismissAction.Pass)return false;
        dismiss=true;cmd=0;
        if(action==DismissAction.StopAndClose)runner.Stop=true;
        return true;
    }
    [HideFromIl2Cpp]
    void Outside(Rect bounds){
        var e=Event.current;
        if(e.type==EventType.MouseDown&&!bounds.Contains(e.mousePosition)&&RequestDismiss(screen))e.Use();
    }
    [HideFromIl2Cpp]
    internal void Attach(InventoryScreen s,SimpleStashPanel p){
        screen=s;stash=p;openingUntil=Time.unscaledTime+12;layoutAt=0;nextCheck=0;nextPanel=0;
    }
    [HideFromIl2Cpp]
    bool IdleUi(){
        var ui=ItemUiContext.Instance;
        return ui&&!ui.MessageWindowActive&&!ui.ScrolledMessageWindowActive&&ui._dragItemContext==null&&
            (!ui.ContextMenu||!ui.ContextMenu.gameObject.activeInHierarchy)&&
            (!ui._addOfferWindow||!ui._addOfferWindow.gameObject.activeInHierarchy)&&
            !screen._isInventoryBlocked&&stash._gridSortPanel?._inProgress!=true;
    }
    [HideFromIl2Cpp]
    internal bool Middle(Item target){
        if(offer.Busy)return true;
        if(!ready||!Available()||settings||Options.Visible()==true||open||!IdleUi())return false;
        if(offer.Busy||runner!=null||ctl.Locked||cmd!=0)return true;
        var hover=ItemUiContext.Instance.CurrentItemContext?.Item;
        if(target==null||hover?.Id!=target.Id)return false;
        if(Items.Grids(target).Length>0){
            preview=null;offer.Start(ctl.Inventory,ignore,null,target);
            block.Hide();menuBlock.Hide();return true;
        }
        preview=null;offer.Start(ctl.Inventory,ignore,target.Id);block.Hide();menuBlock.Hide();return true;
    }
    bool movingDock;
    float grabX,grabY,originX,originY;
    Rect rect,extra,docked;int dockCount=6;int sw,sh;float layoutAt;
    [HideFromIl2Cpp]
    void Note(string s){msg=s;Entry.Logbook.LogInfo(s);}
    [HideFromIl2Cpp]
    void Toggle(Item i){
        if(i==null)return;
        bool added=ignore.Add(i.Id);
        if(!added)ignore.Remove(i.Id);
        exclusions.Save(file,ignore.ToArray());
        preview=null;
        Note((added?"不参与整理   ":"已恢复   ")+i.ShortName);
    }
    [HideFromIl2Cpp]
    bool Available(){
        if(!Options.Enabled.Value||!screen||!screen.gameObject.activeInHierarchy)return State("screen inactive");
        if(!Lobby.Personal(screen,out var confirmed,out var why))return State(why??"screen replaced");
        var ui=ItemUiContext.Instance;
        if(!ui)return State("waiting for ItemUiContext");
        if(ui.ContextType!=EItemUiContextType.InventoryScreen)return State("context "+ui.ContextType);
        if(screen.CurrentTab!=EInventoryTab.Gear)return State("tab "+screen.CurrentTab);
        var panel=screen._simpleStashPanel;
        if(!panel||!panel.gameObject.activeInHierarchy){
            panel=stash;
            if(!panel||!panel.gameObject.activeInHierarchy){
                if(Time.unscaledTime<nextPanel)return false;
                nextPanel=Time.unscaledTime+.4f;
                panel=Lobby.Candidate(screen);
            }
        }
        if(!panel||!panel.gameObject.activeInHierarchy)return State("waiting for active stash panel");
        if(ready&&stash!=panel)return State("panel changed");
        if(!confirmed&&!panel._lobbyMode)return State("unconfirmed lobby");
        var sort=panel._gridSortPanel;
        var item=panel._item??sort?._item;
        if(item==null)return State("waiting for stash item");
        var c=panel._inventoryController??sort?._controller??screen._inventoryController;
        if(c?.Inventory?.Stash==null||c.Inventory.Stash.Id!=item.Id)return State("not personal stash");
        if(screen._inventoryController!=null&&screen._inventoryController.Inventory?.Stash?.Id!=item.Id)
            return State("different inventory");
        if(!panel._lobbyMode&&screen._inventoryController==null)return State("missing lobby controller");
        if(ctl!=null&&ctl.Pointer!=c.Pointer)return State("controller changed");
        stash=panel;
        if(ctl?.Pointer!=c.Pointer){
            if(runner!=null)return false;
            preview=null;open=false;
            ctl=c;
            file=Path.Combine(BepInEx.Paths.ConfigPath,"StashFlow-"+c.Inventory.Stash.Id+".txt");
            ignore.Clear();exclusions.Load(file);
            Note("StashFlow  |  F12 设置    Q + 右键跳蚤   Q + 中键上架容器散件");
        }
        exclusions.Check();
        if(!exclusions.Loaded(out var values))return false;
        if(values!=null)ignore.UnionWith(values);
        return State("personal stash ready",true);
    }
    [HideFromIl2Cpp]
    void Preview(int mode){
        preview=null;page=0;
        var p=new Plan(ctl.Inventory,mode,ignore);
        preview=p;
        Entry.Logbook.LogInfo($"SF-TRACE preview mode={mode} grids={p.Root.Length} boxes={p.Boxes.Count} tags={p.Writes.Count} jobs={p.Jobs.Count} left={p.Jobs.Count(w=>w.Left)} inside={p.Jobs.Count(w=>w.InCase)} excluded={ignore.Count}");
        Note($"待检查 {p.Jobs.Count} 件   箱子 {p.Boxes.Count+p.Spares.Count}   改标签 {p.Writes.Count}   已排除 {ignore.Count}");
        if(mode==14&&p.Jobs.Count>0)Note($"仅入库 {p.Jobs.Count} 件，放入仓库空位，不归类、不合并、不改标签。");
        if(p.Jobs.Count==0&&p.Writes.Count==0)
            Note(mode==3?"没有需要更新的标签，已有手写标签会保留。":"没有可处理的物品，请检查来源、锁定和排除设置。");
        else if(p.Boxes.Count+p.Spares.Count==0&&mode==2)Note($"散件 {p.Jobs.Count} 件，无箱模式，合并后按尺寸和类别排列，需临时空位。");
        else if(p.Boxes.Count+p.Spares.Count==0&&mode==4)Note($"候选 {p.Jobs.Count} 件，无箱模式，角色入库、合并、前移和同尺寸分组。");
        foreach(var x in p.Examples.Take(p.Boxes.Count))Entry.Logbook.LogInfo(x);
    }
    [HideFromIl2Cpp]
    void Execute(){
        if(preview==null)return;
        var p=new Plan(ctl.Inventory,preview.Mode,ignore);
        Entry.Logbook.LogInfo($"SF-TRACE confirm mode={preview.Mode} jobs={p.Jobs.Count} drag={ItemUiContext.Instance?._dragItemContext!=null} locked={ctl.Locked} blocked={screen._isInventoryBlocked} sorting={stash._gridSortPanel?._inProgress}");
        if(ItemUiContext.Instance?._dragItemContext!=null||ctl.Locked||screen._isInventoryBlocked||stash._gridSortPanel?._inProgress==true){
            Note("库存正在操作，请稍后再试");return;
        }
        if(p.Signature!=preview.Signature||p.StashId!=preview.StashId||!p.Jobs.Select(w=>(w.Item.Id,w.Parent)).SequenceEqual(preview.Jobs.Select(w=>(w.Item.Id,w.Parent)))||
           !p.Labels.OrderBy(k=>k.Key).SequenceEqual(preview.Labels.OrderBy(k=>k.Key))||
           !p.Writes.Select(b=>b.Item.Id).SequenceEqual(preview.Writes.Select(b=>b.Item.Id))){
            preview=null;Note("库存已变化，请重新预览");return;
        }
        runner=new Runner(ctl,p);preview=null;Note("开始整理，请勿操作库存");
    }
    void Update(){

        try{

            if(Lobby.RaidBlocked){enabled=false;return;}
            if(!ready&&Time.unscaledTime<nextCheck)return;
            bool ok=Options.Enabled.Value && Available();
            if(!ok){
                nextCheck=Time.unscaledTime+.10f;
                if(ready||Lobby.RaidBlocked||!Options.Enabled.Value||Time.unscaledTime>=openingUntil||state=="in raid"||state=="raid root"){
                    if(!ready)Entry.Logbook.LogInfo("SF-GATE personal stash unavailable");
                    bool rebind=ready&&(state=="panel changed"||state=="controller changed");
                    enabled=false;
                    if(rebind)Lobby.Recover("rebind");
                }
                return;
            }
            ReportKeys();
            if(!offer.Busy&&runner==null&&(MarketState.Pending||Options.RefreshPrices.Value))MarketState.Tick();
            if(offer.Busy){
                pendingQuote=null;quoteMessage=null;
                if(offer.Reviewing){
                    bool safe=Options.Visible()!=true&&IdleUi()&&!ctl.Locked&&
                        block.Protect(new Rect(0,0,Screen.width,Screen.height));
                    offer.Tick(ctl,ok&&safe);
                    if(dismiss||!safe||Input.GetKeyDown(KeyCode.N)||cmd==16)offer.Decide(false);
                    else if(Input.GetKeyDown(KeyCode.Y)||cmd==15)offer.Decide(true);
                    cmd=0;menu=false;context=clicked=MenuTarget.Last=null;menuBlock.Hide();
                    if(!offer.Reviewing){dismiss=false;block.Hide();}
                    return;
                }
                offer.Tick(ctl,ok);
                cmd=0;menu=false;context=null;MenuTarget.Last=null;clicked=null;
                ready=true;protectedInput=false;block.Hide();menuBlock.Hide();
                return;
            }
            if(revision!=Options.Revision){
                revision=Options.Revision;
                preview=null;cmd=0;
                if(runner!=null)runner.Stop=true;
                else if(open)Note("设置已变化，请重新预览");
            }
            bool? showing=Options.Visible();
            int requested=Array.IndexOf(Options.Choices,Options.Operation.Value);
            if(requested>0 && (!ok||runner!=null)){
                Options.Operation.Value=Options.Choices[0];requested=0;
                Entry.Logbook.LogInfo("Preview ignored outside idle Gear stash");
            }
            if(runner!=null){
                if(cmd==7||!ok||dismiss)runner.Stop=true;
                runner.Tick(ok);
                msg=runner.Status;
                if(runner.Done)runner=null;
                cmd=0;
            }
            if(dismiss&&runner==null){
                dismiss=open=false;preview=null;cmd=0;page=0;layoutAt=0;
                clicked=context=MenuTarget.Last=null;qDown=false;
            }
            ready=true;
            // Only observe the host's window. Never claim its shortcut or open a second F12 menu.
            settings=showing==true || (requested>0&&showing==null&&!Input.GetKeyUp(KeyCode.F12));
            if(settings)cmd=0;
            if(!settings && requested>0 && runner==null){
                Options.Operation.Value=Options.Choices[0];
                cmd=requested==5?14:requested;open=true;
            }
            var ui=ItemUiContext.Instance;
            bool menuOpen=ui && ui.ContextMenu && ui.ContextMenu.gameObject.activeInHierarchy;
            // Unity may dismiss the native menu before GUI.Button receives MouseUp.
            // Hit-test the last rendered row while its original target is still available.
            if(menu&&protectedMenu&&!settings&&!open&&runner==null&&Options.Menu.Value&&
               context!=null&&checkedId==context.Id&&cmd==0&&Input.GetMouseButtonDown(0)){
                var mouse=Input.mousePosition;
                if(new Rect(extra.x,extra.y+73,180,36).Contains(new Vector2(mouse.x,Screen.height-mouse.y))){
                    ReadPrice(context);
                }
            }
            var hover=ui?ui.CurrentItemContext?.Item:null;
            if(runner==null){
                if(cmd==11&&!settings&&!open&&!menuOpen&&Options.Quick.Value){
                    cmd=0;
                    if(ui&&ui._dragItemContext==null&&!ctl.Locked&&!screen._isInventoryBlocked&&stash._gridSortPanel?._inProgress!=true){
                        preview=null;offer.Start(ctl.Inventory,ignore,null);block.Hide();return;
                    }
                }
                if(cmd==8&&context!=null&&Options.Menu.Value){Toggle(context);}
                if(cmd==5){open=!open;preview=null;}
                if(cmd==14||cmd>=1&&cmd<=4){open=true;Preview(cmd);}
                if(cmd==6)Execute();
                if(cmd==9)page--;
                if(cmd==10)page++;

                if(!open&&Input.GetMouseButtonDown(1)&&!menuOpen){
                    clicked=hover;qDown=Input.GetKey(KeyCode.Q);clickedAt=Time.unscaledTime;
                    context=null;
                }
                if(menuOpen){
                    bool quick=false;
                    if(MenuTarget.Last!=null&&Time.unscaledTime-MenuTarget.Stamp<.5f){
                        context=MenuTarget.Last;MenuTarget.Last=null;
                        quick=MenuTarget.Quick||(qDown&&Time.unscaledTime-clickedAt<.5f&&clicked?.Id==context.Id);
                    }else if(!wasMenu&&context==null&&Time.unscaledTime-clickedAt<.5f){
                        context=clicked;quick=qDown;
                    }
                    clicked=null;qDown=false;
                    if(quick&&!string.IsNullOrEmpty(context?.Id)&&!open&&!settings&&Options.Quick.Value&&ui._dragItemContext==null&&
                       !ctl.Locked&&!screen._isInventoryBlocked&&stash._gridSortPanel?._inProgress!=true){
                        string id=context.Id;quote.Reset();ui.ContextMenu.Close();context=null;menu=false;wasMenu=false;cmd=0;
                        preview=null;offer.Start(ctl.Inventory,ignore,id);block.Hide();menuBlock.Hide();return;
                    }
                }else context=null;
            }
            if(cmd==17&&menuOpen&&context!=null&&checkedId==context.Id&&Items.Grids(context).Length>0&&
               runner==null&&!settings&&!open&&Options.Menu.Value&&Options.Quick.Value&&ui._dragItemContext==null&&
               !ctl.Locked&&!screen._isInventoryBlocked&&stash._gridSortPanel?._inProgress!=true){
                var target=context;
                cmd=0;menu=wasMenu=false;context=null;quote.Reset();ui.ContextMenu.Close();
                preview=null;offer.Start(ctl.Inventory,ignore,null,target);
                block.Hide();menuBlock.Hide();return;
            }
            if(cmd==13&&quote.Plan is {} plan&&menuOpen&&context?.Id==plan.Target&&checkedId==plan.Target&&
               runner==null&&!settings&&!open&&Options.Menu.Value&&Options.Quick.Value&&ui._dragItemContext==null&&
               !ctl.Locked&&!screen._isInventoryBlocked&&stash._gridSortPanel?._inProgress!=true){
                var target=context;
                cmd=0;menu=wasMenu=false;context=null;quote.Reset();ui.ContextMenu.Close();
                preview=null;offer.Start(ctl.Inventory,ignore,plan.Container?null:target.Id,plan.Container?target:null,plan);
                block.Hide();menuBlock.Hide();return;
            }
            RefreshPrice(menuOpen);
            wasMenu=menuOpen;
            cmd=0;
            menu=Options.Menu.Value&&!open&&menuOpen&&context!=null&&runner==null;
            if(movingDock && (open||settings||menuOpen||!Options.Button.Value||sw!=Screen.width||sh!=Screen.height)){
                movingDock=false;layoutAt=0;
            }
            if(movingDock){
                var cursor=Input.mousePosition;
                var point=Rules.ClampDock(sw,sh,cursor.x-grabX,sh-cursor.y-grabY,docked.width,docked.height);
                rect=new Rect(point.x,point.y,docked.width,docked.height);
                if(!Input.GetMouseButton(0)){
                    movingDock=false;
                    Options.DockOffset.Value=(int)MathF.Round(point.x-originX);
                    Options.DockY.Value=(int)MathF.Round(point.y-originY);
                    layoutAt=0;
                }
            }
            else if(open){
                float factor=Rules.PanelScale(Screen.width,Screen.height);
                rect=new Rect((Screen.width-880*factor)*.5f,(Screen.height-552*factor)*.5f,880*factor,552*factor);
            }
            else if(dockCount==(Options.Quick.Value?6:5)&&Time.unscaledTime<layoutAt&&sw==Screen.width&&sh==Screen.height)rect=docked;
            else{
                var sort=stash._gridSortPanel;
                float cx=Screen.width*.49f, bottom=Screen.height-216, width=72;
                string source="fallback";
                if(BoundsOf(stash._pinModeButton,out var pin)&&pin.width<160){
                    cx=pin.center.x;bottom=pin.yMin-6;width=pin.width;source="pin";
                }else if(BoundsOf(sort?._button,out var sr)||BoundsOf(sort,out sr)){
                    cx=sr.center.x;bottom=sr.yMin-2.18f*sr.height-8;width=sr.width;source="sort";
                }
                dockCount=Options.Quick.Value?6:5;
                var pos=Rules.Dock(Screen.width,Screen.height,cx,bottom,width,0,Options.DockScale.Value,dockCount);
                originX=pos.x;originY=pos.y;
                var adjusted=Rules.ClampDock(Screen.width,Screen.height,originX+Options.DockOffset.Value,originY+Options.DockY.Value,pos.w,pos.h);
                pos.x=adjusted.x;pos.y=adjusted.y;
                rect=new Rect(pos.x,pos.y,pos.w,pos.h);
                sw=Screen.width;sh=Screen.height;docked=rect;layoutAt=Time.unscaledTime+.25f;
                if(anchor!=source){
                    anchor=source;Entry.Logbook.LogInfo($"StashFlow UI | dock {source} at {pos.x},{pos.y} {pos.w}x{pos.h}");
                }
            }
            protectedInput=protectedMenu=false;
            if(settings||(!open&&(!Options.Button.Value||menuOpen)))block.Hide();
            else {protectedInput=block.Protect((open||movingDock)?new Rect(0,0,Screen.width,Screen.height):rect);if(!protectedInput){open=false;preview=null;}}
            if(!menu){checkedId=null;}
            if(menu){

                CheckListing(context);

                var cm=ui.ContextMenu;
                float mx=Screen.width*.5f,my=Screen.height*.6f;
                if(BoundsOf(cm._interactionButtonsContainer?._buttonsContainer,out var m)||BoundsOf(cm,out m)){
                    mx=m.xMax+184<Screen.width?m.xMax+2:m.xMin-182;
                    my=m.yMax-40;
                }else{
                    var point=RectTransformUtility.WorldToScreenPoint(null,cm.transform.position);
                    mx=point.x-182;my=Screen.height-point.y;
                }
                int mh=quote.Available?(quote.Plan!=null&&Options.Quick.Value?148:109):72;
                if(Options.Quick.Value&&Items.Grids(context).Length>0)mh+=40;
                extra=new Rect(Mathf.Clamp(mx,2,Screen.width-183),Mathf.Clamp(my,4,Screen.height-mh-4),180,mh);
                if(!settings){protectedMenu=menuBlock.Protect(extra);}else menuBlock.Hide();
            }else menuBlock.Hide();
        }catch(Exception e){
            Entry.Logbook.LogError("StashFlow UI | "+e);runner=null;preview=null;cmd=0;
            msg="操作中止，请查看 LogOutput.log 中的 StashFlow";
            enabled=false;
        }
    }
    [HideFromIl2Cpp]
    static void FramedPanel(Rect panel,float edge){
        Color saved=GUI.color;
        GUI.color=new Color(0,0,0,.85f);
        GUI.DrawTexture(new Rect(panel.x-2,panel.y-2,panel.width+4,panel.height+4),Texture2D.whiteTexture);
        GUI.color=new Color(1f,.79f,.32f,1f);
        GUI.DrawTexture(panel,Texture2D.whiteTexture);
        GUI.color=new Color(.055f,.075f,.086f,1f);
        GUI.DrawTexture(new Rect(panel.x+edge,panel.y+edge,panel.width-2*edge,panel.height-2*edge),Texture2D.whiteTexture);
        GUI.color=saved;
    }
    [HideFromIl2Cpp]
    void Draw(){
        if(!ready||Lobby.RaidBlocked)return;
        Language.Update();
        if(text==null){
            try{font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",16);}catch{font=null;}
            text=new GUIStyle(GUI.skin.label);button=new GUIStyle(GUI.skin.button);
            if(font){text.font=font;button.font=font;}
            button.wordWrap=true;
            text.normal.textColor=Color.white;
        }
        text.wordWrap=true;
        text.fontSize=Words.English?13:15;
        button.fontSize=Words.English?13:15;
        GUI.depth=-3000;
        if(offer.Reviewing){
            float x=(Screen.width-510)*.5f,y=(Screen.height-194)*.5f;
            Outside(new Rect(x,y,510,194));
            FramedPanel(new Rect(x,y,510,194),3);
            GUI.Label(new Rect(x+22,y+14,470,30),Words.Show("确认将容器第一层散件上架跳蚤市场？"),text);
            GUI.Label(new Rect(x+22,y+45,470,24),offer.PromptName,text);
            GUI.Label(new Rect(x+22,y+69,470,24),Words.English?
                $"{offer.PromptCount} lots · Guns may sell to traders below flea value.":
                $"{offer.PromptCount} 组 · 整枪优先跳蚤，受限时可能低价卖给商人。",text);
            GUI.Label(new Rect(x+22,y+95,470,30),Words.Show("保留容器本体和子容器。已提交的报价无法通过取消撤回。"),text);
            if(GUI.Button(new Rect(x+22,y+132,222,40),Words.English?"Cancel (N)":"不同意 (N)",button))cmd=16;
            if(GUI.Button(new Rect(x+266,y+132,222,40),Words.English?"Confirm (Y)":"同意 (Y)",button))cmd=15;
            return;
        }
        string banner=Words.Show(offer.Banner);
        if(banner!="")GUI.Box(new Rect((Screen.width-700)*.5f,12,700,42),banner,button);
        if(offer.Busy)return;
        DrawReport();
        if(!open&&!settings&&quoteMessage!=null&&Time.unscaledTime<quoteUntil){
            var area=new Rect((Screen.width-620)*.5f,banner==""?24:62,620,52);
            var tint=GUI.color;
            GUI.color=new Color(.035f,.09f,.1f,.98f);
            GUI.DrawTexture(area,Texture2D.whiteTexture);
            GUI.color=new Color(.65f,1f,.89f,1f);
            GUI.Box(area,Words.Show("仅估值    "+quoteMessage)+"    |    "+quoteName,button);
            GUI.color=tint;
        }
        if(!open){
            if(Options.Button.Value){
                dock??=new GUIStyle(button);
                dock.wordWrap=false;
                dock.fontSize=(int)MathF.Round(rect.width*(Words.English ? .098f : .12f));
                if(dock.padding.left!=0||dock.padding.top!=0)dock.padding=new RectOffset(0,0,0,0);
                dock.alignment=TextAnchor.MiddleCenter;
                var saved=GUI.color;
                float head=Rules.Handle(rect.width);
                float gap=Rules.Gap(rect.width),stride=(rect.height-head)/dockCount;
                var handle=new Rect(rect.x,rect.y,rect.width,head-2);
                var evt=Event.current;
                bool over=handle.Contains(evt.mousePosition);
                if(!movingDock&&over&&protectedInput&&!settings&&!menu&&evt.type==EventType.MouseDown&&evt.button==0){
                    movingDock=true;cmd=0;
                    grabX=evt.mousePosition.x-rect.x;grabY=evt.mousePosition.y-rect.y;
                    evt.Use();
                }
                GUI.color=new Color(.075f,.08f,.085f,.98f);
                GUI.DrawTexture(handle,Texture2D.whiteTexture);
                GUI.color=over||movingDock?new Color(1,.85f,.44f,1):new Color(.83f,.65f,.31f,1);
                for(int k=-1;k<=1;k++)GUI.DrawTexture(new Rect(rect.x+rect.width*.33f,handle.center.y+3*k-1,rect.width*.34f,1.5f),Texture2D.whiteTexture);
                if(movingDock && (evt.type==EventType.MouseDrag || evt.type==EventType.MouseUp))evt.Use();
                int rowIndex=0;
                for(int j=0;j<actions.Length;j++){
                    bool sale=commands[j]==11;
                    if(sale&&dockCount==5)continue;
                    var row=new Rect(rect.x,rect.y+head+rowIndex++*stride,rect.width,stride-gap);
                    GUI.color=sale?new Color(.42f,.13f,.06f,1):new Color(.11f,.17f,.19f,1);
                    GUI.DrawTexture(row,Texture2D.whiteTexture);
                    GUI.color=sale?new Color(1,.86f,.58f,1):new Color(.55f,.91f,.98f,1);
                    var caption=Words.English?dockEnglish[j]:actions[j];
                    if(protectedInput&&!settings&&!movingDock){
                        if(GUI.Button(row,caption,dock))cmd=commands[j];
                    }else GUI.Box(row,caption,dock);
                }
                GUI.color=saved;
            }
            if(menu){
                var label=(ignore.Contains(context.Id)?"恢复整理":"不参与整理")+"  · "+context.Id[^5..];
                var row=new Rect(extra.x,extra.y,180,40);
                if(Options.Menu.Value){
                    if(protectedMenu&&!settings){if(GUI.Button(row,Words.Show(label),button))cmd=8;}
                    else GUI.Box(row,Words.Show(label),button);
                    GUI.Box(new Rect(extra.x,extra.y+41,180,30),Words.Show(marketHint??""),text);
                    if(protectedMenu&&!settings&&Options.Quick.Value&&Items.Grids(context).Length>0&&
                        GUI.Button(new Rect(extra.x,extra.yMax-38,180,36),Words.Show("上架内部散件…"),button))cmd=17;
                    if(quote.Available){
                        var q=new Rect(extra.x,extra.y+73,180,36);
                        string status=quote.Label??"查看估值（不出售）";
                        if(protectedMenu&&!settings){GUI.Button(q,Words.Show(status),button);}
                        else GUI.Box(q,Words.Show(status),button);
                        if(quote.Plan is {} plan&&Options.Quick.Value&&protectedMenu&&!settings){
                            if(GUI.Button(new Rect(extra.x,extra.y+111,180,36),Words.Show($"均价保底上架 ({plan.Rows.Count})"),button))cmd=13;
                        }
                    }

                }

            }
            return;
        }
        if(settings||!protectedInput)return;
        Outside(rect);
        var prev=GUI.color;
        float scale=rect.width/880f;
        FramedPanel(rect,MathF.Round(3*scale));
        Rect R(float x,float y,float w,float h)=>new Rect(rect.x+x*scale,rect.y+y*scale,w*scale,h*scale);
        text.fontSize=(int)MathF.Round(17*scale);
        button.fontSize=(int)MathF.Round((Words.English?16:19)*scale);
        GUI.color=new Color(1f,.84f,.49f,1);
        GUI.Label(R(22,19,707,34),Words.English?"StashFlow 0.1.39    /    Esc or click outside to stop and close":"StashFlow 0.1.39     /     Esc 或点外部关闭，执行中会先停止",text);
        GUI.color=prev;
        if(runner==null&&GUI.Button(R(750,12,110,42),Words.Show("关闭"),button))cmd=5;
        for(int n=0;n<tabRows.Length;n++){
            int index=tabRows[n],mode=commands[index];
            if(preview?.Mode==mode)GUI.color=new Color(1,.82f,.37f);
            if(GUI.Button(R(20+n*169,64,163,60),Words.English?dockEnglish[index]:actions[index],button)&&runner==null)cmd=mode;
            GUI.color=prev;
        }
        string hint=preview?.Mode switch{
            14=>Words.English?"Move carried items to empty stash slots without sorting.":"仅入库：物品放入仓库空位，不分类。",
            1=>Words.English?"Sort carried items into matching stash cases.":"角色入库：将角色携带的物品分类放入仓库。",
            2=>Words.English?"Sort loose stash items. Items in cases stay put.":"仓库散件：整理仓库里的散件，不取出箱内物品。",
            _=>null
        };
        if(hint!=null&&!dismiss){
            GUI.Label(R(22,128,836,27),hint,text);
            GUI.Label(R(22,155,836,33),Words.Show(msg),text);
        }else GUI.Label(R(22,133,836,54),Words.Show(dismiss?"正在停止，等待当前操作完成…":msg),text);
        if(preview!=null){
            var rows=preview.Examples;
            int last=Math.Max(0,(rows.Count-1)/8);page=Math.Clamp(page,0,last);
            for(int n=0;n<8 && page*8+n<rows.Count;n++)
                GUI.Label(R(22,190+n*35,836,34),preview.DisplayExample(page*8+n),text);
            if(GUI.Button(R(20,482,94,50),"<",button))cmd=9;
            GUI.Label(R(130,492,94,36),$"{page+1} / {last+1}",text);
            if(GUI.Button(R(224,482,94,50),">",button))cmd=10;
            GUI.Label(R(338,492,290,36),Words.Show("预览最多列出 100 件"),text);
            if(preview.Jobs.Count+preview.Writes.Count>0){
                if(GUI.Button(R(650,478,210,54),Words.Show("确认执行"),button))cmd=6;
            }else GUI.Label(R(650,492,210,36),Words.Show("无操作"),text);
        }else if(runner!=null){
            GUI.Label(R(22,210,836,64),Words.English?"Esc or click outside to stop. Completed moves remain.":"正在逐项提交。按 Esc 或点外部停止并关闭，保留已完成的操作。",text);
            if(GUI.Button(R(650,478,210,54),Words.Show("停止"),button))cmd=7;
        }else{
            string[] lines=Words.English?new[]{
                "Move to Stash — Move carried items to empty slots without sorting or merging.",
                "Move to Stash & Sort — Put carried items into matching stash cases.",
                "Sort Loose Stash Items — Leave items inside cases in place.",
                "Reset Case Tags — Recalculate case tags without moving items.",
                "Organize All — Update tags, unload gear and sort loose stash items.",
                "Q + RMB lists an item. Q + MMB previews a container sale.",
                "Back up your profile first. Stopping does not undo completed actions."
            }:new[]{
                "仅入库：将角色携带的物品移到仓库空位，不分类、不合并、不改标签。",
                "角色入库：将角色携带的物品按类别放入仓库中匹配的箱子。",
                "仓库散件：只整理仓库里的散件，不取出箱内已有物品。",
                "重设标签：更新专用箱标签，给未命名的混装箱补标签，不移动物品。",
                "大整理：更新标签、分类入库并整理仓库散件。",
                "Q + 右键直接上架单件，Q + 中键预览容器散件售卖。",
                "执行前请备份存档。中途停止不会撤销已完成的操作。"
            };
            for(int i=0;i<lines.Length;i++)GUI.Label(R(22,192+i*46,834,44),lines[i],text);
        }
    }
    void OnGUI(){
        if(!ready||Lobby.RaidBlocked)return;
        var old=GUI.color;int depth=GUI.depth;
        try{Draw();}catch(Exception e){enabled=false;Entry.Logbook.LogError("StashFlow UI | "+e);}
        finally{GUI.color=old;GUI.depth=depth;}
    }
    void OnDisable(){
        movingDock=false;
        if(ready)Entry.Logbook.LogInfo("SF-GATE suspended");
        pendingQuote=null;quoteName=quoteMessage=null;quote.Reset();checkedId=marketHint=null;state=null;
        dismiss=ready=open=menu=wasMenu=settings=protectedInput=protectedMenu=qDown=false;
        preview=null;cmd=0;runner=null;context=clicked=MenuTarget.Last=null;

        if(offer.Busy)offer.Stop("已停止");
        block.Hide();menuBlock.Hide();
        ctl=null;screen=null;stash=null;
        if(Options.Operation!=null&&Options.Operation.Value!=Options.Choices[0])Options.Operation.Value=Options.Choices[0];
    }
    void OnDestroy(){block.Destroy();menuBlock.Destroy();if(font)Object.Destroy(font);}
}
