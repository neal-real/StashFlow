using System;
using System.Reflection;
using EFT.UI;
using EFT.UI.Screens;
using StashFlow;
using UnityEngine;
using HarmonyLib;
using C=EFT.UI.InventoryScreen.InventoryScreenController;
using E=EFT.UI.Screens.EEftScreenType;
var m=EftScreenManager._instance;
var d=new Driver();var s=m.s;int n=0;
void Check(bool yes){if(!yes)throw new Exception("gate "+(n+1));n++;}
void Call(string name,params object[] args)=>typeof(Lobby).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,args);
Lobby.Install(d);
Check(!d.enabled&&Harmony.hooks==11); // one simulated failure out of 12
m.Fire(E.Inventory);Check(d.enabled&&d.s==s);
Check(Lobby.Personal(s,out var confirmed,out _)&&confirmed);
d.Ready=true;Check(Lobby.Active);
Call("Shown",s);Check(d.attached==1);
m.Fire(E.Trader);Check(!d.enabled&&!Lobby.Active);
Lobby.Recover("context");Check(!d.enabled);
m.RootScreenType=E.BattleUI;m.Fire(E.Inventory);Check(!d.enabled);
m.RootScreenType=E.MainMenu;m.Fire(E.Inventory);Check(!d.enabled&&Lobby.RaidBlocked);
m.Fire(E.MainMenu);Check(!Lobby.RaidBlocked);
m.c.InRaid=true;m.Fire(E.Inventory);Check(!d.enabled);
m.c.InRaid=false;Call("Shown",s);Check(!d.enabled);
m.Fire(E.MainMenu);m.Fire(E.Inventory);Call("Shown",s);Check(d.enabled);
Options.Enabled.Value=false;Check(!d.enabled);
Call("Shown",s);Check(!d.enabled);
Options.Enabled.Value=true;Check(d.enabled);
Call("Exit",s);Check(!d.enabled);
var panel=new SimpleStashPanel{owner=s};
Call("Panel",panel);Check(d.enabled&&Lobby.Candidate(s)==panel);
m.c.ScreenType=E.Trader;Check(!Lobby.Personal(s,out _,out _));
m.c.ScreenType=E.Inventory;m.c.InRaid=true;Check(!Lobby.Personal(s,out _,out _));
Check(!d.enabled&&Lobby.RaidBlocked);
m.c.InRaid=false;Call("MainMenu");m.Fire(E.Inventory);Check(d.enabled);
m.Fire(E.BattleUI);Check(!d.enabled&&Lobby.RaidBlocked);
m.Fire(E.Inventory);Call("Panel",panel);Lobby.Recover("context");Check(!d.enabled);
Options.Enabled.Value=false;Options.Enabled.Value=true;Check(!d.enabled);
m.Fire(E.MainMenu);m.Fire(E.Inventory);Check(d.enabled&&!Lobby.RaidBlocked);
m.unavailable=true;Check(!Lobby.Personal(s,out _,out _));
m.unavailable=false;
for(int i=0;i<8;i++){
    m.Fire(E.BattleUI);
    int before=d.attached;
    for(int k=0;k<20;k++){
        m.Fire(E.Inventory);Call("AwakeScreen",s);Call("Shown",s);Call("Panel",panel);
        Lobby.Recover("context");Call("Exit",s);
        Check(Lobby.RaidBlocked&&!d.enabled&&!Lobby.Active&&before==d.attached);
    }
    Options.Enabled.Value=false;Options.Enabled.Value=true;
    Check(!d.enabled&&Lobby.RaidBlocked);
    m.Fire(E.MainMenu);Check(!Lobby.RaidBlocked&&!d.enabled);
    m.Fire(E.Inventory);Check(d.enabled);
}
Console.WriteLine(n+" gate checks passed");
namespace UnityEngine {
 public class Behaviour:Obj{public bool enabled=true;}
 public class Obj{
    public static implicit operator bool(Obj o)=>o!=null;
    public bool activeInHierarchy=true;
    public Obj gameObject=>this;
    public T TryCast<T>() where T:class=>this as T;
    public T GetComponentInParent<T>() where T:class=>owner as T;
    public T GetComponentInChildren<T>() where T:class=>null;
    public Obj owner{get;set;}
 }
 enum KeyCode{Q}
 static class Input{public static bool GetKey(KeyCode k)=>false;}
}
namespace UnityEngine.EventSystems{class PointerEventData{public enum InputButton{Middle}}}
namespace Il2CppInterop.Runtime{class Mock{}}
namespace HarmonyLib {
 class HarmonyMethod{public HarmonyMethod(Type t,string n){if(t.GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic)==null)throw new Exception();}}
 class Harmony{
    public static int hooks;
    public Harmony(string s){}
    public void Patch(MethodInfo m,HarmonyMethod prefix=null,HarmonyMethod postfix=null){
        if(m.Name=="Show"&&m.DeclaringType==typeof(InventoryScreen)&&m.GetParameters().Length==1)throw new Exception("simulate failed Show");
        hooks++;
    }
 }
}
namespace EFT.UI.Screens{
 enum EEftScreenType{Inventory,MainMenu,BattleUI,Trader}
 class EftScreenManager{
    public static EftScreenManager _instance=new();
    public int Pointer=>1;
    public E RootScreenType=E.MainMenu;
    public C c=new();
    public InventoryScreen s=new();
    public bool unavailable;public C CurrentScreenController=>unavailable?null:c;
    public event Action<E> OnScreenChanged;
    public void Fire(E t){c.ScreenType=t;OnScreenChanged?.Invoke(t);}
    public bool TryGetScreen(E t,out InventoryScreen result){result=s;return true;}
 }
}
namespace EFT.UI{
 class CommonUI:Obj{public static CommonUI Instance=new();public InventoryScreen InventoryScreen=>null;}
 class InventoryScreen:Obj{
    public void Awake(){}public void Show(C c){} public void Show(int a,int b,int c,int d,int e,int f,int g,int h,int i,int j){}
    public void Close(){}public void ShowTab(int i){}public void ShowWithTab(int i,bool b){}public void TrySwitchTab(int i){}
    public class InventoryScreenController:Obj{public bool InRaid;public E ScreenType;public void ShowAction(InventoryScreen s){}}
 }
 class SimpleStashPanel:Obj{public bool _lobbyMode=>false;public void Show(int a,int b,int c,int d,int e,int f,int g){}}
 class MenuScreen{public class MainMenuScreenController{public void ShowAction(MenuScreen s){}}}
 class TradingScreen{public void Show(int i){}}
}
namespace EFT.UI.DragAndDrop{class GridItemView{public int Item=>1;public void OnClick(int a,int b,int c){}}}
namespace StashFlow{
 class Driver:Obj{
    public bool Ready,enabled;public InventoryScreen s;public int attached;
    public void Attach(InventoryScreen screen,SimpleStashPanel p){s=screen;attached++;Ready=false;}
    public bool Middle(int i)=>false;
 }
 class Setting<T>(T value){
    public event EventHandler SettingChanged;
    public T Value{get=>value;set{this.Set(value);}}
    void Set(T x){value=x;SettingChanged?.Invoke(this,EventArgs.Empty);}
 }
 static class Options{
    public static Setting<bool> Enabled=new(true),Quick=new(true);
    public static Setting<string> Operation=new("");public static string[] Choices=[""];
 }
 class Entry{public static Entry Logbook=new();public void LogInfo(string line){}public void LogWarning(string s){}}
}
