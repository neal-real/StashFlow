using System;
using StashFlow;
using EFT.UI.Ragfair;
var m=new RagFair{Pointer=5};var other=new RagFair{Pointer=6};
int checks=0;
void Test(bool ok){if(!ok)throw new Exception("failed "+checks);checks++;}
var c=new RagFair.__c__DisplayClass199_0{__4__this=m};
OfferGuard.Send(m,105,a=>c.callback=a,()=>{});
Test(OfferGuard.Filter(m));
var foreign=new RagFair.__c__DisplayClass199_0{__4__this=m,callback=new(){Pointer=88}};
OfferGuard.Begin(foreign,out var state);Test(!state&&OfferGuard.Filter(m));
c.__4__this=other;OfferGuard.Begin(c,out state);Test(!state);
c.__4__this=m;Lobby.RaidBlocked=true;OfferGuard.Begin(c,out state);Test(!state);
Lobby.RaidBlocked=false;OfferGuard.Begin(c,out state);Test(state);
Test(OfferGuard.Filter(other));Test(!OfferGuard.Filter(m)&&m.ForceNextUpdate);
UnityEngine.Time.frameCount++;Test(OfferGuard.Filter(m));
OfferGuard.End(c,state);Test(OfferGuard.Filter(m));
OfferGuard.Begin(c,out state);Test(!state);
Console.WriteLine(checks+" filter checks passed");
namespace UnityEngine{static class Time{public static int frameCount;}}
namespace EFT.UI.Ragfair{
 class RagFair{
 public nint Pointer;public bool ForceNextUpdate;
 public System.Collections.Generic.List<Offer> MyOffers=new(){null};
 public class __c__DisplayClass199_0{public RagFair __4__this;public Il2CppSystem.Action callback;}
 }
 class Offer{public string Id=>"";public Offer Item=>null;public string StringTemplateId=>"";}
}
namespace StashFlow{
 static class Lobby{public static bool RaidBlocked;}
 static class Prices{public static bool Valid(string s)=>false;}
 class Entry{public static Entry Logbook=new();public void LogInfo(string s){}public void LogError(string s){}}
}
namespace Il2CppSystem{class Action{public nint Pointer=123;public static implicit operator Action(System.Action a)=>new();}}
namespace HarmonyLib{
 class Harmony(string id){public void Patch(object o,HarmonyMethod prefix,HarmonyMethod postfix=null)=>GC.KeepAlive(id);}
 class HarmonyMethod{public HarmonyMethod(Type t,string s){}}
 static class AccessTools{public static System.Reflection.MethodInfo Method(Type t,string s)=>null;}
}
