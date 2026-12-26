using System;
using System.Collections.Generic;
using System.Linq;
using EFT.UI.Ragfair;
using System.Threading.Tasks;
using System.Reflection;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
namespace StashFlow;

internal interface IPriceReader{
    bool Ready{get;}
    bool Read(Item item,out double amount);
}
internal record Appraisal(string Id,string Template,int Count,int Unit){
    internal static Appraisal Read(Item i,IPriceReader reader){
        if(reader==null||i.StackObjectsCount<=0||!reader.Read(i,out var total))return null;
        double unit=Math.Round(total/i.StackObjectsCount,MidpointRounding.AwayFromZero);
        if(unit<1||unit>int.MaxValue||(double)(float)unit!=unit)return null;
        return new(i.Id,i.StringTemplateId,i.StackObjectsCount,(int)unit);
    }
}
internal record FleaPlan(string Stash,string Target,bool Container,IPriceReader Reader,Dictionary<string,Appraisal> Rows);
internal sealed class MarketQuote {
    internal FleaPlan Plan{get;private set;}
    FleaPlan draft;
    IPriceReader reader;
    Queue<Item> pending;
    TaskCompletionSource<double> live;
    LiveParts extra;
    RagFair market;
    float until;
    int quantity;
    string fallback;
    void Preview(Item item,Prices priceTable){
        market=EFT.UI.ItemUiContext.Instance?._ragfair;
        if(market==null||!market.Available||MarketState.Blocked||!MarketState.Valid(item.Id,item.StringTemplateId))return;
        if(item.Template?.TryCast<WeaponTemplate>()!=null){
            extra=LiveParts.Create(item,priceTable);
            if(extra==null){Label="无原厂清单，无法估价";return;}
        }
        quantity=item.StackObjectsCount;
        fallback=Label;
        Label="查询跳蚤行情…";
        until=UnityEngine.Time.unscaledTime+12;
        var sink=live=new(TaskCreationOptions.RunContinuationsAsynchronously);
        market.GetMarketPrices(item.StringTemplateId,(Action<ItemMarketPrices>)(r=>{
            try{sink.TrySetResult(r!=null&&Lot.ValidPrice((float)r.avg,(float)r.min,(float)r.max)?r.avg:0);}
            catch{sink.TrySetResult(0);}
        }));
    }
    void PreviewTick(){
        if(MarketState.Blocked||UnityEngine.Time.unscaledTime>until||EFT.UI.ItemUiContext.Instance?._ragfair?.Pointer!=market.Pointer){
            Label=fallback;live=null;return;
        }
        if(!live.Task.IsCompleted)return;
        var basis=live.Task.Result;
        if(basis<=0){Label="无有效跳蚤均价";live=null;return;}
        if(extra!=null){
            var ok=extra.Step(market,s=>Entry.Logbook.LogInfo("SF-PRICE "+s));
            if(!ok.HasValue)return;
            if(!ok.Value){Label=extra.Notes.FirstOrDefault(x=>x.Contains("也无报价"))??"配件行情不全";live=null;return;}
        }
        var value=Math.Ceiling(basis+(extra?.Total??0d))*quantity;
        Label=$"跳蚤参考 {value:N0} ₽"+(extra?.Omitted==true?"（部分配件未加价）":extra?.Notes.Count>0?$"（{extra.Notes.Count} 种按商人价 × 4）":"");
        live=null;
    }
    double sum;
    int count;
    internal string Label{get;private set;}
    internal bool Available=>true;
    internal void Reset(){extra=null;market=null;live=null;Plan=draft=null;pending=null;Label=null;sum=0;count=0;}
    internal void Begin(Item item,Item stash,HashSet<string> ignored,IPriceReader supplied=null){
        Reset();
        reader=supplied??MarketState.Current;
        if(!Available||Lobby.RaidBlocked)return;
        try{
            if(!reader.Ready&&supplied!=null){Label="等待价格，重新右键";return;}
            if(Items.Grids(item).Length==0||Lot.EmptyPortable(item)){
                var row=Appraisal.Read(item,reader);
                Label=row==null?"无有效估值":$"缓存参考 {(long)row.Unit*row.Count:N0} ₽";
                if(row!=null&&Lot.Allowed(item,stash.Id,ignored,true))
                    Plan=new(stash.Id,item.Id,false,reader,new(){{item.Id,row}});
                if(reader is Prices priceTable)Preview(item,priceTable);
                return;
            }
            if(!reader.Ready){Label="等待价格，重新右键";return;}
            if(SalePath.Capture(item,stash,ignored)?.Resolve(stash,ignored)==null){Label="容器不在售卖范围";return;}
            pending=new Queue<Item>(Items.Grids(item).SelectMany(Items.Read)
                .Where(i=>Lot.Allowed(i,item.Id,ignored)).DistinctBy(i=>i.Id));
            draft=new(stash.Id,item.Id,true,reader,new());count=pending.Count;
            if(count==0){pending=null;Label=item.Template?.TryCast<VestTemplate>()!=null?Lot.Why(item,stash.Id,ignored):"没有可售散件";return;}
            Label=$"估算中 0/{count}";
        }catch(Exception e){Fail(e);}
    }
    void Fail(Exception ex){live=null;pending=null;Label="无法获取估值";Entry.Logbook.LogWarning("SF-PRICE "+ex.GetBaseException().Message);}
    internal void AdvanceDisplay(bool menuVisible){
        Tick();
        if(!menuVisible){
            Plan=null;
            if(pending==null){reader=null;draft=null;}
        }
    }
    internal void Tick(){
        if(live==null&&pending==null)return;
        if(Lobby.RaidBlocked){Reset();return;}
        try{
            if(live!=null){PreviewTick();return;}
            for(int n=0;n<3&&pending.Count>0;n++){
                var row=Appraisal.Read(pending.Dequeue(),reader);
                if(row==null){Label="部分物品缺价";pending=null;return;}
                draft.Rows.Add(row.Id,row);sum+=(long)row.Unit*row.Count;
            }
            if(pending.Count==0){Plan=draft;Label=$"散件估值 {sum:N0} ₽";pending=null;}
            else Label=$"估算中 {count-pending.Count}/{count}";
        }catch(Exception e){Fail(e);}
    }
}
