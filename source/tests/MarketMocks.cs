using System;
using EFT.InventoryLogic;
using EFT.UI.Ragfair;
namespace UnityEngine {
    enum KeyCode{Escape,F12,Q}
    static class Time{public static float unscaledTime;}
    static class Input{
        public static bool escape,repeat;
        public static bool GetKey(KeyCode k)=>k==KeyCode.Q&&repeat;
        public static bool GetKeyDown(KeyCode k)=>k==KeyCode.Escape&&escape;
        public static bool GetMouseButtonDown(int n)=>repeat&&n==2;
    }
    class View{public string _disabledTooltip=>"wait";public string text="20";
        public bool activeInHierarchy=true,Interactable=true;
        public View gameObject=>this;
        public static implicit operator bool(View v)=>v!=null;
    }
}
namespace EFT.InventoryLogic{
    class InventoryController{public int Pointer=1;public Inventory Inventory=new();public bool Locked{get;set;}}
}
namespace EFT.UI{
    class ItemUiContext:UnityEngine.View{
        public static ItemUiContext Instance=new();
        public RagFair _ragfair=new();
        public object _dragItemContext=>null;
        public AddOfferWindow _addOfferWindow;
        public Action<AddOfferWindow> setup=w=>{};
        public void ShowAddOfferWindow(Item item){
            var w=_addOfferWindow=new AddOfferWindow{_selectedItem=item,_ragfair=_ragfair};
            w._offerContext.SelectedItemsIds=new[]{item.Id};
            setup(w);
        }
    }
}
namespace EFT.UI.Ragfair{
    class ItemMarketPrices{public float min=1,avg=100,max=100000;}
    class RagFair{public int Pointer=1;
        public Action<string,Action<ItemMarketPrices>> get=(id,cb)=>cb(new());
        public void GetMarketPrices(string id,Action<ItemMarketPrices> cb)=>get(id,cb);
        public Func<Item,bool> selectable=i=>true;
        public bool CanBeSelectedAtRagfair(Item i,InventoryController c,out string reason){reason="test";return selectable(i);}
        public bool Available=true;
        public int MyOffersCount,MaxOffersCount=10;
        public static bool IsAddOffersTemporaryDisabled()=>false;
        public int expected=125;public Action<string> send;
        public Action callback;
        public void AddOffer(bool bundle,string[] ids,Requirement[] r,Action ok){
            if(bundle||ids.Length!=1||r.Length!=1||r[0].count!=expected)throw new Exception("wrong request");
            callback=ok;send(ids[0]);
        }
    }
    class Selection{public string[] SelectedItemsIds;public bool AutoSelectSimilar{get;set;}}
    class Prices:UnityEngine.View{
        public UnityEngine.View _pricesPanel=new(),_loader=new(){activeInHierarchy=false};
        public float Minimum=70,Average=125,Maximum=210;
    }
    class Requirement{public string _tpl="5449016a4bdc2d6f028b456f";public double count;}
    class Result{public string Error=>"denied";public bool Succeed=true;}
    class AddOfferWindow:UnityEngine.View{
        public InventoryController _inventoryController=new();
        public RagFair _ragfair;
        public UnityEngine.View _taxPrice=new();
        public int OfferItemCount=>1;
        public int moneyUpdates,refreshes;
        public Action onRefresh=()=>{};
        public void UpdateMoneyCount()=>moneyUpdates++;
        public void SetPrices(){refreshes++;onRefresh();}
        public Item _selectedItem;
        public Selection _offerContext=new();
        public bool _sellInOnePiece;
        public Prices _pricesPanel=new();
        public UnityEngine.View _addOfferButton=new();
        public Requirement[] Requirements={new()};
        public Result result=new();
        public Result CheckRestrictions()=>result;
        public void Close()=>activeInHierarchy=false;
        public void AutoSelectSimilarChanged(bool b){_offerContext.AutoSelectSimilar=b;_offerContext.SelectedItemsIds=new[]{_selectedItem.Id};}
        public void SetSellInOnePiece(bool b)=>_sellInOnePiece=b;
        public void PricesPanelOnOnPriceClick(float n)=>Requirements[0].count=n;
    }
}
namespace StashFlow{
    static class ReserveClient{
        public static bool hold,online=true,accept=true;
        public static int requests,expectedPrice=144736;
        public static System.Threading.Tasks.Task<bool> Request(Appraisal row){
            if(row!=null)requests++;
            if(row!=null&&hold)return new System.Threading.Tasks.TaskCompletionSource<bool>().Task;
            return System.Threading.Tasks.Task.FromResult(row==null?online:accept&&row.Unit==expectedPrice);
        }
    }
}
namespace StashFlow{
    static class MarketState{
        internal static bool Blocked;
        internal static bool Valid(string id,string tpl)=>id!="invalid";
        internal static float Delay=>.5f;
        internal static Prices Current=new();
        internal static bool Pending=>false;
        internal static void Tick(bool demand){}
    }
}
namespace StashFlow{
    static class OfferGuard{
        public static bool Ready=true;
        public static void Send(RagFair market,int ticket,Action<Action> send,Action ok)=>send(ok);
    }
}
namespace StashFlow{
    static class AmmoTrader{
        public static Action<Item,Action<bool>> trade;
        public static Action Prepare(EFT.UI.ItemUiContext ui,Item item,Action<bool> cb,Action<string> log)=>trade==null?null:()=>trade(item,cb);
    }
}
namespace StashFlow{
    static class TraderQuotes{
        internal static Func<Item,double> lookup=i=>0;
        internal static double Unit(Item item,Action<string> log)=>lookup(item);
    }
}
