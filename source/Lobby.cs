using System;
using System.Linq;
using System.Reflection;
using EFT.UI;
using EFT.UI.Screens;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using Il2CppInterop.Runtime;
using Controller=EFT.UI.InventoryScreen.InventoryScreenController;
namespace StashFlow;

internal static class Lobby {
    internal static Driver Host;
    static InventoryScreen current;
    static SimpleStashPanel recent;
    static EftScreenManager manager;
    static readonly Action<EEftScreenType> changed=Changed;
    internal static bool RaidBlocked{get;private set;}
    static void Raid(string reason){
        if(!RaidBlocked)Log("raid lock "+reason);
        RaidBlocked=true;Leave();
    }
    static void MainMenu(){
        Guard("main menu",()=>{
            Listen();
            if(RaidBlocked){RaidBlocked=false;Log("raid unlock main menu");}
            Leave();
        });
    }
    internal static bool Active=>!RaidBlocked&&Options.Enabled.Value&&Host&&Host.enabled&&Host.Ready;
    static void Log(string s)=>Entry.Logbook.LogInfo("SF-GATE "+s);
    static void Guard(string name,Action run){
        try{run();}catch(Exception e){Entry.Logbook.LogWarning("SF-GATE "+name+" "+e);}
    }
    internal static void Install(Driver d){
        Host=d;d.enabled=false;
        Options.Operation.SettingChanged+=(_,_)=>{
            if(!Active&&Options.Operation.Value!=Options.Choices[0])Options.Operation.Value=Options.Choices[0];
        };
        Options.Enabled.SettingChanged+=(_,_)=>{
            if(!Options.Enabled.Value){Leave();Log("master off");}
            else Recover("master on");
        };
        var h=new Harmony("local.spt5.stashflow.lobby");
        void Patch(Type t,string method,string callback,int count,bool before=false){
            var key=t.Name+"."+method+"/"+count;
            Guard("hook failed "+key,()=>{
                var original=t.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly)
                    .Single(m=>m.Name==method&&m.GetParameters().Length==count);
                var hook=new HarmonyMethod(typeof(Lobby),callback);
                if(before)h.Patch(original,prefix:hook);else h.Patch(original,postfix:hook);
                Log("hook OK "+key);
            });
        }
        Patch(typeof(MenuScreen.MainMenuScreenController),"ShowAction",nameof(MainMenu),1);
        Patch(typeof(InventoryScreen),"Awake",nameof(AwakeScreen),0);
        Patch(typeof(InventoryScreen),"Show",nameof(Enter),1);
        Patch(typeof(InventoryScreen),"Show",nameof(Shown),10);
        Patch(typeof(Controller),"ShowAction",nameof(ActionShown),1);
        Patch(typeof(InventoryScreen),"ShowWithTab",nameof(Shown),2);
        Patch(typeof(InventoryScreen),"ShowTab",nameof(Shown),1);
        Patch(typeof(InventoryScreen),"TrySwitchTab",nameof(Shown),1);
        Patch(typeof(SimpleStashPanel),"Show",nameof(Panel),7);
        Patch(typeof(InventoryScreen),"Close",nameof(Exit),0,true);
        Patch(typeof(TradingScreen),"Show",nameof(Leave),1,true);
        Patch(typeof(GridItemView),"OnClick",nameof(Click),3,true);
        Listen();
        Log("installed enabled="+Options.Enabled.Value);
    }
    static void Listen()=>Guard("screen subscription",()=>{
        var m=EftScreenManager._instance;
        if(m==null||manager?.Pointer==m.Pointer)return;
        m.OnScreenChanged+=changed;
        manager=m;Log("screen listener OK");
    });
    static void Changed(EEftScreenType type){
        Guard("screen changed",()=>{
            if(type==EEftScreenType.BattleUI){Raid("BattleUI");return;}
            if(type==EEftScreenType.MainMenu){MainMenu();return;}
            if(RaidBlocked)return;
            if(type==EEftScreenType.Inventory)Recover("screen event");
            else if(Host&&Host.enabled)Leave();
        });
    }
    static void AwakeScreen(InventoryScreen __instance){if(!RaidBlocked)Listen();}
    static void Enter(InventoryScreen __instance,Controller __0)=>Open(__instance,__0,"Show");
    static void ActionShown(Controller __instance,InventoryScreen __0)=>Open(__0,__instance,"ShowAction");
    static void Shown(InventoryScreen __instance)=>Open(__instance,null,"inventory");
    static void Panel(SimpleStashPanel __instance){
        if(RaidBlocked||!Options.Enabled.Value)return;
        Guard("panel",()=>{
            var owner=__instance.GetComponentInParent<InventoryScreen>();
            if(!owner&&!__instance._lobbyMode)return;
            recent=__instance;
            if(owner)Open(owner,null,"panel");else Recover("panel");
        });
    }
    static void Exit(InventoryScreen __instance){if(!RaidBlocked&&current==__instance)Leave();}
    static void Stop(){if(Host&&Host.enabled)Host.enabled=false;}
    static void Leave(){Stop();current=null;recent=null;}
    static InventoryScreen Lookup(){
        var m=EftScreenManager._instance;
        InventoryScreen s=null;
        Guard("registered inventory",()=>{
            if(m!=null&&m.TryGetScreen(EEftScreenType.Inventory,out var raw)&&raw!=null)
                s=raw.TryCast<InventoryScreen>();
        });
        if(s)return s;
        var ui=CommonUI.Instance;
        return ui?ui.InventoryScreen:null;
    }
    internal static void Recover(string why){
        if(RaidBlocked||!Options.Enabled.Value||Active)return;
        Guard(why,()=>{
            Listen();
            var ctrl=EftScreenManager._instance?.CurrentScreenController;
            if(ctrl!=null&&ctrl.ScreenType!=EEftScreenType.Inventory)return;
            var s=current&&current.gameObject.activeInHierarchy?current:Lookup();
            if(s)Open(s,ctrl?.TryCast<Controller>(),why);
            else Log(why+" waiting for screen");
        });
    }
    static void Open(InventoryScreen s,Controller ctl,string why){
        if(RaidBlocked||!Options.Enabled.Value||!s)return;
        Guard(why,()=>{
            Listen();
            if(ctl!=null&&ctl.InRaid){Raid("Show.InRaid");return;}
            var managerNow=EftScreenManager._instance;
            var top=managerNow?.CurrentScreenController;
            if(top!=null&&(top.ScreenType==EEftScreenType.BattleUI||managerNow.RootScreenType==EEftScreenType.BattleUI||
                top.TryCast<Controller>()?.InRaid==true)){Raid("opening inventory");return;}
            if(current!=s){Stop();current=s;}
            if(Host.enabled)return;
            Log("wake "+why);
            Host.Attach(s,null);Host.enabled=true;
        });
    }
    internal static bool Personal(InventoryScreen s,out bool confirmed,out string reason){
        confirmed=false;reason=null;
        var m=EftScreenManager._instance;
        var top=m?.CurrentScreenController;
        if(RaidBlocked){reason="raid locked";return false;}
        if(top==null){reason="waiting for screen controller";return false;}
        if(top.ScreenType==EEftScreenType.BattleUI||m.RootScreenType==EEftScreenType.BattleUI){
            reason="raid root";Raid(reason);return false;
        }
        if(top.ScreenType!=EEftScreenType.Inventory){reason="screen "+top.ScreenType;return false;}
        var ctl=top.TryCast<Controller>();
        if(ctl!=null){
            if(ctl.InRaid){reason="in raid";Raid(reason);return false;}
            confirmed=true;
        }
        return s==current;
    }
    internal static SimpleStashPanel Candidate(InventoryScreen screen){
        if(recent&&recent.gameObject.activeInHierarchy&&
           (recent._lobbyMode||recent.GetComponentInParent<InventoryScreen>()==screen))return recent;
        return screen.GetComponentInChildren<SimpleStashPanel>();
    }
    static bool Click(GridItemView __instance,PointerEventData.InputButton __0){
        try{
            if(__0!=PointerEventData.InputButton.Middle||!Active||!Options.Quick.Value||!Input.GetKey(KeyCode.Q))return true;
            return !Host.Middle(__instance.Item);
        }catch(Exception e){Entry.Logbook.LogWarning("SF-TRADER "+e);return true;}
    }
}
