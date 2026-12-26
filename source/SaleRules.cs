using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
namespace StashFlow;
internal record Lot(string Id,string Template,int Count,bool ExplicitPortable=false){
    static bool Portable(Item item)=>item?.Template?.TryCast<BackpackTemplate>()!=null||
        item?.Template?.TryCast<VestTemplate>()!=null;
    // The native empty flag and all raw grids must agree. Never infer empty from a filtered list.
    internal static bool EmptyPack(Item item){
        var bag=item.TryCast<CompoundItem>();
        if(bag==null||!bag.IsEmpty||item.StackObjectsCount!=1)return false;
        var grids=bag.Grids;
        if(grids==null||grids.Length==0)return false;
        foreach(var g in grids){
            var list=g?.ItemCollection;
            if(list==null)return false;
            var keys=list.ItemsKeyList;var entries=list.ItemsList;
            if((keys==null&&entries==null)||(keys!=null&&keys.Count!=0)||(entries!=null&&entries.Count!=0))return false;
        }
        var slots=bag.Slots;
        if(slots!=null)foreach(var slot in slots)if(slot==null||slot.ContainedItem!=null)return false;
        return true;
    }
    internal static bool EmptyPortable(Item item)=>(Portable(item)||SmallCase.Sell(item))&&EmptyPack(item);
    internal static string Why(Item i,string stash,HashSet<string> excluded){
        if(i==null||i.CurrentAddress?.Container?.ParentItem?.Id!=stash)return "请先移到仓库主网格";
        if(excluded.Contains(i.Id))return "已排除，请右键恢复整理";
        if(i.PinLockState!=EItemPinLockState.Free)return "已锁定或固定";
        if(i.QuestItem)return "专属任务物品";
        if(SmallCase.Known(i)){
            if(!SmallCase.Sell(i))return "请在 F12 钱包与钥匙串中开启本体售卖";
            if(!EmptyPack(i))return "未确认容器已清空，跳过本体";
        }
        if(Portable(i)&&!EmptyPack(i)){
            if(!Items.EmptyStorage(i))return "储物格未清空";
            var slots=i.TryCast<CompoundItem>()?.Slots;
            if(slots!=null)foreach(var s in slots)if(s?.ContainedItem!=null)return "仍有插槽物品，未卖本体";
            return "游戏未确认容器已清空";
        }
        if(!i.CanSellOnRagfair)return "游戏限制上架";
        return "此物品不能单独上架";
    }
    internal static bool Allowed(Item i,string stash,HashSet<string> excluded,bool manual=false)=>
        i!=null&&i.CurrentAddress?.Container?.ParentItem?.Id==stash&&
        !excluded.Contains(i.Id)&&!i.QuestItem&&i.PinLockState==EItemPinLockState.Free&&
        i.StackObjectsCount>0&&i.CanSellOnRagfair&&(SmallCase.Known(i)?SmallCase.Sell(i)&&EmptyPack(i):Portable(i)?manual&&EmptyPack(i):Items.Grids(i).Length==0);
    internal bool Matches(Item i,string stash,HashSet<string> excluded)=>
        Allowed(i,stash,excluded,ExplicitPortable)&&Portable(i)==ExplicitPortable&&i.Id==Id&&i.StringTemplateId==Template&&i.StackObjectsCount==Count;
    internal static IEnumerable<Lot> Scan(Item stash,HashSet<string> excluded,string only=null)=>
        Items.Grids(stash).SelectMany(Items.Read).Where(i=>(only==null||only==i.Id)&&Allowed(i,stash.Id,excluded,only!=null))
        .DistinctBy(i=>i.Id).Select(i=>new Lot(i.Id,i.StringTemplateId,i.StackObjectsCount,only!=null&&Portable(i)));
    internal static bool ValidPrice(float avg,float min,float max)=>float.IsFinite(avg)&&avg>=1&&avg<int.MaxValue&&
        float.IsFinite(min)&&float.IsFinite(max)&&min>=0&&min<=avg&&avg<=max;
    internal bool Exact(string selected,int ids,string first)=>selected==Id&&ids==1&&first==Id;
    internal static bool Rubles(string currency,double value,float avg)=>currency=="5449016a4bdc2d6f028b456f"&&
        value>0&&value==Math.Truncate(value)&&Math.Abs(value-avg)<1;
}

// Addresses alone can be stale after a move. Resolve each link from the personal stash at submission.
internal sealed record SalePath(string[] Ids){
    internal static SalePath Capture(Item source,Item root,HashSet<string> excluded){
        var path=new List<string>();
        for(var p=source;p!=null;p=p.CurrentAddress?.Container?.ParentItem){
            if(p.Id==root.Id){path.Reverse();return new(path.ToArray());}
            if(path.Count>=10||string.IsNullOrEmpty(p.Id)||path.Contains(p.Id)||!Usable(p,excluded))return null;
            path.Add(p.Id);
        }
        return null;
    }
    static bool Usable(Item box,HashSet<string> ignored)=>box!=null&&!box.QuestItem&&
        box.PinLockState==EItemPinLockState.Free&&!ignored.Contains(box.Id)&&Items.Grids(box).Length!=0;
    internal Item Resolve(Item root,HashSet<string> excluded){
        var parent=root;
        foreach(var id in Ids){
            parent=Items.Grids(parent).SelectMany(Items.Read).FirstOrDefault(x=>x.Id==id);
            if(!Usable(parent,excluded))return null;
        }
        return parent;
    }
}
