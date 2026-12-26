// In-memory stand-ins for planning only. Never compiled into the plugin.
using System.Collections.Generic;
namespace Il2CppInterop.Runtime { internal class Placeholder{} }
namespace StashFlow {
    class Entry {public static Entry Logbook=new(); public void LogWarning(string s){} public void LogInfo(string s){}}
    partial class Options {public static Options MoveWallet=new(),MoveKeys=new(),SellWallet=new(){Value=false},SellKeys=new(){Value=false},Reserve=new(){Value=false},Enabled=new(),Quick=new(),Pocket=new(),Pack=new(),Rig=new(),Special=new(),Nested=new(); public bool Value=true;}
}
namespace EFT.InventoryLogic {
    class Obj { public T TryCast<T>() where T:class=>this as T; }
    class TagComponent:Obj { public string Name{get;set;} }
    enum EItemPinLockState{Free,Pinned,Locked}
    class ThrowWeapTemplate:Template{}
    class Template:Obj {public string _name="";public Template Parent=>null;public string StringId=>"";}
    class AmmoTemplate:Template {public string Caliber=>"9x19";}
    class WeaponTemplate:Template {public string ammoCaliber,model;public string weapClass{get;set;}}
    class Item:Obj {
        public string Id=System.Guid.NewGuid().ToString("N"),StringTemplateId="";
        public string ShortName=>Id;
        public Template Template=new();
        public EItemPinLockState PinLockState=EItemPinLockState.Free;
        public int StackObjectsCount=1; public bool CanSellOnRagfair=true; public bool QuestItem{get;set;}
        public List<Obj> Components=new();
        public Address CurrentAddress=new();
    }
    class BackpackTemplate:Template{}
    class CompoundItem:Item {public bool IsEmpty=true;public Grid[] Grids=System.Array.Empty<Grid>(); public List<Slot> Slots=new();}
    class Slot {public bool IsSpecial{get;set;}public Item ContainedItem{get;set;}public string ID{get;set;}}
    class Address { public Grid Container{get;set;} }
    class Grid {public Item ParentItem{get;set;} public Grid ItemCollection=>this;public List<Item> ItemsKeyList=new();public List<Item> ItemsList=>ItemsKeyList;}
    class Inventory {public CompoundItem Stash{get;set;}public CompoundItem Equipment=new();}
    class AmmoBoxTemplate:Template{}
    class ArmorPlateTemplate:Template{}
    class ArmoredEquipmentTemplate:Template{}
    class BarterItemTemplate:Template{}
    class BatteryTemplate:Template{}
    class BuildingMaterialTemplate:Template{}
    class DogtagTemplate:Template{}
    class DrinkTemplate:Template{}
    class ElectronicsTemplate:Template{}
    class FaceCoverTemplate:Template{}
    class FoodDrinkTemplate:Template{}
    class FoodTemplate:Template{}
    class FuelTemplate:Template{}
    class HeadphonesTemplate:Template{}
    class HeadwearTemplate:Template{}
    class HelmetGearTemplate:Template{}
    class HelmetTemplate:Template{}
    class HouseholdGoodsTemplate:Template{}
    class InfoTemplate:Template{}
    class JewelryTemplate:Template{}
    class KeyTemplate:Template{}
    class KeycardTemplate:Template{}
    class LubricantTemplate:Template{}
    class MagazineTemplate:Template{}
    class MapTemplate:Template{}
    class MedKitTemplate:Template{}
    class MedicalSuppliesTemplate:Template{}
    class MedsTemplate:Template{}
    class ModTemplate:Template{}
    class MoneyTemplate:Template{}
    class PocketsTemplate:Template{}
    class StimulatorTemplate:Template{}
    class ToolTemplate:Template{}
    class VestTemplate:Template{}
    class PlateCarrierTemplate:VestTemplate{}
    class ChestRigTemplate:VestTemplate{}
    class HatTemplate:HeadwearTemplate{}
    class KnifeTemplate:Template{}
    class OneHandedLongMeleeTemplate:KnifeTemplate{}
    class PlatesTemplate:ArmorPlateTemplate{}
}

namespace StashFlow{static class Lobby{public static bool RaidBlocked{get;set;}public static bool Active=true;}}
namespace EFT.InventoryLogic{
    static class ItemExtensions{
        public static IEnumerable<Item> GetAllItems(Item item){
            yield return item;
            if(item is CompoundItem c)foreach(var s in c.Slots)if(s.ContainedItem!=null)foreach(var part in GetAllItems(s.ContainedItem))yield return part;
        }
    }
}

namespace EFT {
    static class LocalizationExtensions {
        public static string LocalizedShortName(InventoryLogic.Item i)=>((InventoryLogic.WeaponTemplate)i.Template).model;
    }
}
