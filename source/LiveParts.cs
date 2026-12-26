using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.UI.Ragfair;
namespace StashFlow;

internal sealed class LiveParts {
    readonly Dictionary<string,int> extras=new();
    readonly Dictionary<string,(string tpl,int count)> signature=new();
    readonly Queue<string> todo=new();
    TaskCompletionSource<double> response;
    string current;
    float expires;
    internal bool Omitted{get;private set;}
    readonly Dictionary<string,Item> sample=new();
    internal readonly List<string> Notes=new();
    internal static string Name(Item i){
        if(i==null)return "未知物品";
        try{
            string name=EFT.LocalizationExtensions.LocalizedShortName(i);
            if(!string.IsNullOrWhiteSpace(name)&&!name.StartsWith(i.StringTemplateId+" ")&&name!=i.StringTemplateId)return name;
        }catch{}
        return i.StringTemplateId??"未知型号";
    }
    internal string CurrentName=>current==null?"":Name(sample[current]);
    internal int Types=>extras.Count;
    internal double Total{get;private set;}
    internal static LiveParts Create(Item root,Prices catalog){
        if(catalog.stock==null||!catalog.stock.TryGetValue(root.StringTemplateId,out var preset)||preset==null){
            var basic=new LiveParts{Omitted=true};
            if(!basic.Scan(root,new List<string>()))return null;
            basic.Notes.Add("无原厂清单，仅按整枪均价");
            return basic;
        }
        var run=new LiveParts();
        var stock=new List<string>(preset);
        if(!run.Scan(root,stock))return null;
        foreach(var tpl in run.extras.Keys)run.todo.Enqueue(tpl);
        return run;
    }
    internal bool Matches(Item root)=>Scan(root,null);
    bool Scan(Item root,List<string> stock){
        var seen=new HashSet<string>();
        var nodes=ItemExtensions.GetAllItems(root).GetEnumerator();
        try{
            while(nodes.MoveNext()){
                var i=nodes.Current;
                if(i==null||!MarketState.Valid(i.Id,i.StringTemplateId)||!seen.Add(i.Id)||i.StackObjectsCount<1)return false;
                var tpl=i.StringTemplateId;
                int n=i.StackObjectsCount;
                if(stock==null){
                    if(!signature.TryGetValue(i.Id,out var old)||old!=(tpl,n))return false;
                    continue;
                }
                signature.Add(i.Id,(tpl,n));
                if(i.Id==root.Id)continue;
                while(n>0&&stock.Remove(tpl))n--;
                if(n>0){sample.TryAdd(tpl,i);extras[tpl]=checked(extras.GetValueOrDefault(tpl)+n);}
            }
        }finally{nodes.Dispose();}
        return seen.Contains(root.Id)&&seen.Count==signature.Count;
    }
    // One callback per distinct template. Late replies can only update their original task.
    internal bool? Step(RagFair market,Action<string> log){
        if(response!=null){
            bool late=!response.Task.IsCompleted;
            if(late&&UnityEngine.Time.unscaledTime<expires)return null;
            double unit=late?0:response.Task.Result;
            int n=extras[current];
            log($"part tpl={current} qty={n} avg={unit}");
            if(unit<=0||!double.IsFinite(unit)){
                var item=sample[current];
                double buy=0;
                try{buy=TraderQuotes.Unit(item,log);}catch(Exception e){log("merchant unavailable "+e.Message);}
                bool valid=double.IsFinite(buy)&&buy>0;
                string why=late?"查询超时":"缺行情";
                string note=$"{Name(item)} ×{n} · {why} · ";
                if(valid){
                    unit=buy*4;
                    note+=$"商人 {buy:N2} × 4，计入 {unit*n:N2} ₽";
                }else{
                    Omitted=true;unit=0;
                    note+="商人也无报价，不单独加价";
                }
                Notes.Add(note);log($"part-fallback tpl={current} item={item.Id} {note}");
            }
            Total+=n*unit;
            response=null;
        }
        if(todo.Count==0)return true;
        expires=UnityEngine.Time.unscaledTime+1.2f;
        current=todo.Dequeue();
        var sink=response=new(TaskCreationOptions.RunContinuationsAsynchronously);
        void Receive(ItemMarketPrices row){
            try{
                sink.TrySetResult(row!=null&&Lot.ValidPrice((float)row.avg,(float)row.min,(float)row.max)?row.avg:0);
            }catch{sink.TrySetResult(0);}
        }
        try{market.GetMarketPrices(current,(Action<ItemMarketPrices>)Receive);}
        catch(Exception e){log("part query failed "+e.Message);sink.TrySetResult(0);}
        return null;
    }
}
