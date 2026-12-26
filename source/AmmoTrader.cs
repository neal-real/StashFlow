using System;
using EFT.UI;
using EFT.InventoryLogic;
using EFT.Trading;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
namespace StashFlow;
internal static class AmmoTrader {
    internal static Action Prepare(ItemUiContext ui,Item item,Action<bool> reply,Action<string> log){
        if((item.Template?.TryCast<AmmoTemplate>()==null&&item.Template?.TryCast<WeaponTemplate>()==null)||item.StackObjectsCount<1)return null;
        var session=ui.Session?.TryCast<ITradingSession>();
        var (best,amount)=TraderQuotes.Best(session,item,log);
        if(string.IsNullOrEmpty(best)||amount<=0)return null;
        var refs=new Il2CppReferenceArray<TradingItemReference>(1);
        refs[0]=new TradingItemReference{Item=item,Count=item.StackObjectsCount,SchemeId=0};
        Comfort.Common.Callback callback=(Action<Comfort.Common.IResult>)(r=>reply(r!=null&&r.Succeed));
        log($"native trader={best} quote={amount} qty={item.StackObjectsCount}");
        return ()=>session.ConfirmSell(best,refs,amount,callback);
    }
}
internal static class TraderQuotes {
    internal static double Unit(Item item,Action<string> log){
        var session=ItemUiContext.Instance?.Session?.TryCast<ITradingSession>();
        var (id,rub)=Best(session,item,log);
        if(string.IsNullOrEmpty(id)||rub<=0||item.StackObjectsCount<1)return 0;
        log($"merchant quote item={item.Id} trader={id} rub={rub} count={item.StackObjectsCount}");
        return (double)rub/item.StackObjectsCount;
    }
    internal static (string,int) Best(ITradingSession session,Item item,Action<string> log){

        if(session==null)return default;
        var it=session.Traders.GetEnumerator();
        string best=null;int amount=0;
        try{
            while(it.MoveNext()){
                try{
                    var trader=it.Current;
                    if(trader?.Info==null||!trader.Info.Available||!trader.Info.Unlocked)continue;
                    var quote=trader.GetUserItemPrice(item);
                    if(!quote.HasValue)continue;
                    var row=quote.Value;
                    if(!row.CurrencyId.HasValue||row.CurrencyId.Value.ToString()!="5449016a4bdc2d6f028b456f"||row.Amount<=amount)continue;
                    best=trader.Id;amount=row.Amount;
                }catch(Exception e){log("trader quote skipped "+e.Message);}
            }
        }finally{it.Dispose();}
        return (best,amount);
    }
}
