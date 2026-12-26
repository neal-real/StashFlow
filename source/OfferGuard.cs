using System;
using HarmonyLib;
using EFT.UI.Ragfair;
using UnityEngine;
using Callback=EFT.UI.Ragfair.RagFair.__c__DisplayClass199_0;
namespace StashFlow;
internal static class OfferGuard {
    internal static bool Ready {get;private set;}
    static Il2CppSystem.Action pending;
    static nint owner;
    static int ticket;
    [ThreadStatic] static nint scope;
    [ThreadStatic] static int frame;
    [ThreadStatic] static int deferred;
    static void Log(string s)=>Entry.Logbook.LogInfo("SF-FILTER "+s);
    internal static void Install(){
        try{
            var h=new Harmony("local.spt5.stashflow.offerfilter");
            HarmonyMethod Hook(string name)=>new(typeof(OfferGuard),name);
            var filter=AccessTools.Method(typeof(RagFair),"FilterNodes");
            var reply=AccessTools.Method(typeof(Callback),"_AddOffer_b__0");
            if(filter?.ReturnType!=typeof(void)||reply?.ReturnType!=typeof(void))throw new MissingMethodException();
            h.Patch(filter,prefix:Hook(nameof(Filter)));
            h.Patch(reply,prefix:Hook(nameof(Begin)),postfix:Hook(nameof(End)));
            Ready=true;Log("installed");
        }catch(Exception e){Entry.Logbook.LogError("SF-FILTER unavailable "+e);}
    }
    internal static void Send(RagFair market,int number,Action<Il2CppSystem.Action> send,Action ok){
        Il2CppSystem.Action action=ok;
        if(action==null||action.Pointer==0)throw new InvalidOperationException("empty callback");
        owner=market.Pointer;ticket=number;pending=action;
        try{send(action);}catch{pending=null;throw;}
    }
    public static void Begin(Callback __instance,out bool __state){
        __state=false;
        try{
            if(pending==null||__instance.callback?.Pointer!=pending.Pointer||
                __instance.__4__this?.Pointer!=owner||Lobby.RaidBlocked)return;
            frame=Time.frameCount;deferred=0;scope=owner;__state=true;
        }catch(Exception e){Log("scope failed "+e.Message);}
    }
    public static bool Filter(RagFair __instance){
        if(scope==0||scope!=__instance.Pointer||frame!=Time.frameCount||Lobby.RaidBlocked)return true;
        // Skip only the synchronous cached view rebuild inside our own native callback.
        try{__instance.ForceNextUpdate=true;}catch{return true;}
        deferred++;return false;
    }
    public static void End(Callback __instance,bool __state){
        if(!__state)return;
        scope=0;pending=null;
        try{
            var market=__instance.__4__this;
            if(deferred>0)market.ForceNextUpdate=true;
            var list=market.MyOffers;
            int count=list?.Count??0,bad=0;
            for(int i=0;i<count;i++){
                var o=list[i];var item=o?.Item;
                if(Prices.Valid(o?.Id)&&Prices.Valid(item?.Id)&&Prices.Valid(item?.StringTemplateId))continue;
                if(++bad<=3)Log($"suspect index={i} offer={o?.Id??"<null>"} item={item?.Id??"<null>"} tpl={item?.StringTemplateId??"<null>"}");
            }
            Log($"ticket={ticket} deferred={deferred} offers={count} suspect={bad}");
        }catch(Exception e){Log("inspect failed "+e.Message);}
    }
}
