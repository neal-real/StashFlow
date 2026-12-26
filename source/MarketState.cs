using System;
using System.Text.Json;
using System.Threading.Tasks;
using BepInEx.Logging;
using UnityEngine;
namespace StashFlow;
internal sealed class MarketWatch:ILogListener {
    public LogLevel LogLevelFilter=>LogLevel.Error|LogLevel.Fatal;
    public void Dispose(){}
    public void LogEvent(object sender,LogEventArgs args){
        if(Prices.Fault(args.Data?.ToString()))MarketState.Blocked=true;
    }
}
internal static class MarketState {
    internal static volatile bool Blocked;
    internal static bool Valid(string id,string tpl)=>Prices.Valid(id)&&Prices.Valid(tpl);
    internal static float Delay=>Options.DelayMs.Value/1000f;
    internal static Prices Current=new();
    static Task<Prices> pending;
    static float updated=-100000, retry,started;
    static bool warned;
    static async Task<Prices> Fetch(){
        var raw=await ReserveClient.Post("/stashflow/prices/v1","{\"Probe\":true}").ConfigureAwait(false);
        return await Task.Run(()=>JsonSerializer.Deserialize<Prices>(raw)).ConfigureAwait(false);
    }
    internal static bool Pending=>pending!=null;
    internal static void Tick(bool demand=false){
        var now=Time.unscaledTime;
        if(Blocked)return;
        if(now-updated>=Options.PriceMinutes.Value*60&&Current.Ready)Current=new();
        if(pending!=null){
            if(!pending.IsCompleted){
                if(!warned&&now-started>12){
                    warned=true;Entry.Logbook.LogWarning("SF-PRICE pending >12s, no parallel request");
                }
                return;
            }
            try{
                var snapshot=pending.GetAwaiter().GetResult();
                if(snapshot?.Ready!=true)throw new Exception("empty prices, check Reserve 0.1.26");
                Current=snapshot;updated=now;retry=0;
                Entry.Logbook.LogInfo($"SF-PRICE loaded templates={snapshot.values.Count} presets={snapshot.stock.Count}");
            }catch(Exception e){
                retry=now+5;Entry.Logbook.LogWarning("SF-PRICE "+e.GetBaseException().Message);
                if(now-updated>=Options.PriceMinutes.Value*60)Current=new();
            }finally{pending=null;}
            return;
        }
        if(!Options.RefreshPrices.Value&&(!demand||now<retry||now-updated<Options.PriceMinutes.Value*60))return;
        if(Options.RefreshPrices.Value)Options.RefreshPrices.Value=false;
        warned=false;started=now;pending=Fetch();
    }
}
