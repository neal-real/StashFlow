using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
namespace StashFlow;
internal sealed class Prices : IPriceReader {
    public Dictionary<string,double> values{get;set;}
    public Dictionary<string,string[]> stock{get;set;}
    public bool Ready=>values?.Count>0&&stock!=null;
    internal static bool Valid(string id)=>id?.Length==24&&id.All(Uri.IsHexDigit)&&id.Any(c=>c!='0');
    internal static bool Fault(string line)=>line!=null&&line.Contains("Critical MongoId error")&&line.Contains("RagFair.");
    public bool Read(Item item,out double amount){
        amount=0;
        if(!Ready||item==null||!Valid(item.Id)||!Valid(item.StringTemplateId))return false;
        bool weapon=item.Template?.TryCast<WeaponTemplate>()!=null;
        if(!Unit(item,out double basis))return false;
        if(item.TryCast<CompoundItem>()==null){amount=basis;return true;}
        // Treat the template price as an assembled reference for default presets.
        // Remove one stock occurrence per matching part, then add non-stock extras.
        var matched=weapon&&stock.TryGetValue(item.StringTemplateId,out var parts)
            ?new List<string>(parts):new List<string>();
        var seen=new HashSet<string>();
        double extras=0,included=0;
        var nodes=ItemExtensions.GetAllItems(item).GetEnumerator();
        try{
            while(nodes.MoveNext()){
                var part=nodes.Current;
                if(part==null||!Valid(part.Id)||!seen.Add(part.Id))return false;
                if(part.Id==item.Id)continue;
                if(!Unit(part,out var cost))return false;
                if(matched.Remove(part.StringTemplateId))included+=cost;
                else extras+=cost;
            }
        }finally{nodes.Dispose();}
        if(!seen.Contains(item.Id))return false;
        amount=Math.Max(basis,included)+extras;
        return double.IsFinite(amount)&&amount>0&&amount<int.MaxValue;
    }
    bool Unit(Item i,out double amount){
        amount=0;
        if(!Valid(i.StringTemplateId)||!values.TryGetValue(i.StringTemplateId,out var unit)||i.StackObjectsCount<1)return false;
        amount=unit*i.StackObjectsCount;
        return amount>0&&amount<int.MaxValue;
    }
}
