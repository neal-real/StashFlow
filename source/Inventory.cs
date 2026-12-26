using System;
using System.Linq;
using System.Collections.Generic;
using EFT.InventoryLogic;
using Grid=EFT.InventoryLogic.Grid;
using Il2CppInterop.Runtime;
namespace StashFlow;
internal static class SmallCase {
    internal static string Name(Item i)=>i?.StringTemplateId switch{
        "5783c43d2459774bbe137486" or "60b0f6c058e0b0481a09ad11"=>"空钱包",
        "59fafd4b86f7745ca07e1232"=>"钥匙串",
        _=>null
    };
    internal static bool Known(Item i)=>Name(i)!=null;
    internal static bool Sell(Item i)=>Name(i) switch{
        "空钱包"=>Options.SellWallet.Value,"钥匙串"=>Options.SellKeys.Value,_=>false
    };
    internal static bool Move(Item i)=>i.PinLockState==EItemPinLockState.Free&&
        (Name(i) switch{"空钱包"=>Options.MoveWallet.Value,"钥匙串"=>Options.MoveKeys.Value,_=>false})&&Lot.EmptyPack(i);
    internal static bool Loose(Item i)=>Known(i)?Move(i):Items.Grids(i).Length==0;
}
internal static class Items{
    internal static string TubeId="697883474afb9f7de10380ba",GrenadeCaseId="5e2af55f86f7746d4159f07c",PlateCaseId="67600929bd0a0549d70993f6";
    internal static HashSet<string> Posters=new(),Wifi=new();
    internal static Kind Classify(Item i){
        if(SmallCase.Name(i) is string smallName)return new("小容器",smallName);
        var t=i.Template;
        if(t.TryCast<KnifeTemplate>()!=null)return new("装备","冷兵器");
        if(t.TryCast<HatTemplate>()!=null)return new("装备","帽子");
        if(t.TryCast<PlateCarrierTemplate>()!=null)return new("装备","胸挂","装甲胸挂");
        if(t.TryCast<VestTemplate>()!=null){
            var slots=i.TryCast<CompoundItem>()?.Slots;
            if(slots!=null)foreach(var slot in slots)
                if(slot?.ContainedItem?.Template?.TryCast<ArmorPlateTemplate>()!=null)return new("装备","胸挂","装甲胸挂");
            return new("装备","胸挂","普通胸挂");
        }
        if(t.TryCast<ArmorPlateTemplate>()!=null)return new("装备","插板");
        string name=t._name??"";
        if(Wifi.Contains(i.StringTemplateId)||i.StringTemplateId=="5b4391a586f7745321235ab2"||
           (name.Contains("cam",StringComparison.OrdinalIgnoreCase)&&name.Replace("_","").Replace("-","").Contains("wifi",StringComparison.OrdinalIgnoreCase)))
            return new("杂物","电子");
        if(t.TryCast<ThrowWeapTemplate>()!=null)return new("手雷");
        if(Posters.Contains(i.StringTemplateId)||((t._name??"").Contains("poster",StringComparison.OrdinalIgnoreCase)
           &&!CaseData.PosterContainer(t._name)))return new("海报");
        if(i.StringTemplateId=="6ac4d528d8aa0d51df01995c"||
           (t._name??"").Contains("precursor",StringComparison.OrdinalIgnoreCase))return new("杂物","医疗材料");
        if(t.TryCast<InfoTemplate>()!=null||t.TryCast<MapTemplate>()!=null)return new("杂物","情报");
        if(t.TryCast<AmmoBoxTemplate>()!=null)return new("弹药","盒装弹药");
        var a=t.TryCast<AmmoTemplate>();
        if(a!=null)return Rules.Ammo(a.Caliber);
        if(t.TryCast<DrinkTemplate>()!=null)return new("食品","饮料");
        if(t.TryCast<FoodTemplate>()!=null)return new("食品","食物");
        if(t.TryCast<FoodDrinkTemplate>()!=null)return new("食品");
        if(t.TryCast<MoneyTemplate>()!=null)return new("货币");
        if(t.TryCast<KeycardTemplate>()!=null)return new("钥匙","门卡");
        if(t.TryCast<KeyTemplate>()!=null)return new("钥匙","机械钥匙");
        if(t.TryCast<DogtagTemplate>()!=null)return new("身份牌");
        if(t.TryCast<StimulatorTemplate>()!=null)return new("医疗","针剂");
        if(t.TryCast<MedKitTemplate>()!=null)return new("医疗","急救");
        if(t.TryCast<MedsTemplate>()!=null)return new("医疗","药剂");
        if(t.TryCast<JewelryTemplate>()!=null)return new("杂物","贵重品");
        if(t.TryCast<ElectronicsTemplate>()!=null||t.TryCast<BatteryTemplate>()!=null)return new("杂物","电子");
        if(t.TryCast<BuildingMaterialTemplate>()!=null)return new("杂物","建材");
        if(t.TryCast<ToolTemplate>()!=null)return new("杂物","工具");
        if(t.TryCast<HouseholdGoodsTemplate>()!=null)return new("杂物","日用");
        if(t.TryCast<MedicalSuppliesTemplate>()!=null)return new("杂物","医疗材料");
        if(t.TryCast<FuelTemplate>()!=null||t.TryCast<LubricantTemplate>()!=null)return new("杂物","能源");
        if(t.TryCast<BarterItemTemplate>()!=null)return new("杂物","其他材料");

        if(t.TryCast<MagazineTemplate>()!=null)return new("弹匣");
        if(t.TryCast<HelmetTemplate>()!=null)return new("装备","头盔");
        if(t.TryCast<HeadphonesTemplate>()!=null)return new("装备","耳机");
        if(t.TryCast<FaceCoverTemplate>()!=null)return new("装备","面罩");
        if(t.TryCast<HelmetGearTemplate>()!=null)return new("装备","头盔配件");
        if(t.TryCast<HeadwearTemplate>()!=null)return new("装备","帽子");
        if(t.TryCast<ArmoredEquipmentTemplate>()!=null)return new("装备","护甲");
        if(t.TryCast<ModTemplate>()!=null)return new("配件");
        var weapon=t.TryCast<WeaponTemplate>();
        if(weapon!=null){
            string model;
            try{model=EFT.LocalizationExtensions.LocalizedShortName(i);}
            catch(Exception){model=i.ShortName;}
            return Rules.EquipmentKind(weapon.weapClass,weapon.ammoCaliber,model,i.StringTemplateId);
        }

        return new("其他");
    }
    internal static string Group(Item i)=>i.StringTemplateId switch{
        "67600929bd0a0549d70993f6"=>"插板",
        var id when PlateCaseId!=null&&id==PlateCaseId=>"插板",
        "5aafbde786f774389d0cbc0f"=>"弹药",
        "5c093db286f7740a1b2617e3"=>"食品",
        "5aafbcd986f7745e590fff23"=>"医疗",
        "5b7c710788a4506dec015957"=>"杂物",
        "59fb016586f7746d0d4b423a" or "5783c43d2459774bbe137486" or "60b0f6c058e0b0481a09ad11"=>"货币",
        "619cbf7d23893217ec30b689"=>"针剂",
        "67d3ed3271c17ff82e0a5b0b" or "59fafd4b86f7745ca07e1232"=>"钥匙",
        "619cbf9e0a7c3a1a2731940a"=>"门卡",
        "5c127c4486f7745625356c13"=>"弹匣",
        "567143bf4bdc2d1a0f8b4567"=>"手枪",
        "5c093e3486f77430cb02e593"=>"身份牌",
        "5e2af55f86f7746d4159f07c"=>"手雷",
        var id when GrenadeCaseId!=null&&id==GrenadeCaseId=>"手雷",
        var id when TubeId!=null&&id==TubeId||CaseData.PosterContainer(i.Template._name)=>"海报",
        _=>""
    };
    internal static Grid[] Grids(Item i){
        var c=i?.TryCast<CompoundItem>();var gs=c?.Grids;
        return gs==null?Array.Empty<Grid>():gs.Where(g=>g!=null).ToArray();
    }
    // Loose grid storage and installed slots are separate. Never detach installed items.
    internal static bool EmptyStorage(Item i){
        var grids=Grids(i);
        if(grids.Length==0)return true;
        foreach(var g in grids){
            var c=g.ItemCollection;
            if(c==null||c.ItemsKeyList==null&&c.ItemsList==null||
                c.ItemsKeyList?.Count>0||c.ItemsList?.Count>0)return false;
        }
        return true;
    }
    internal static List<Item> Read(Grid g){
        var a=new List<Item>();var list=g.ItemCollection.ItemsKeyList??g.ItemCollection.ItemsList;
        if(list==null)throw new InvalidOperationException("Missing grid inventory");
        for(int j=0;j<list.Count;j++){
            var i=list[j];
            if(i!=null && i.CurrentAddress?.Container?.ParentItem?.Id==g.ParentItem.Id)a.Add(i);
        }
        return a;
    }
    internal static TagComponent Tag(Item i){
        var a=i.Components;
        for(int j=0;a!=null && j<a.Count;j++){
            var t=a[j]?.TryCast<TagComponent>();if(t!=null)return t;
        }
        return null;
    }
}
internal record Ancestor(Item Item,EItemPinLockState State,string Label);
internal record Box(Item Item,Grid[] Grids,Bin Bin,Ancestor[] Path){
    internal string Route=>string.Concat(Path.Select(a=>(a.Label==""?"物品箱":a.Label)+"#"+a.Item.Id[^5..]+" / "));
    internal bool AtPath(string stash){
        string parent=stash;
        foreach(var a in Path){
            if(a.Item.CurrentAddress?.Container?.ParentItem?.Id!=parent||a.Item.PinLockState!=a.State||
                (Items.Tag(a.Item)?.Name??"")!=a.Label)return false;
            parent=a.Item.Id;
        }
        return Item.CurrentAddress?.Container?.ParentItem?.Id==parent;
    }
    internal readonly EItemPinLockState State=Item.PinLockState;
    internal string Summary="";
    internal bool DisplayOnly;
    internal bool CanTag;
}
internal record Work(Item Item,Kind Kind,string Parent,bool Left,bool InCase);
internal sealed class Plan{
    internal readonly List<Box> Boxes=new(),Spares=new();
    internal readonly List<Work> Jobs=new();
    internal readonly Dictionary<string,string> Labels;
    internal readonly List<Box> Writes=new();
    internal readonly Grid[] Root;
    internal readonly string StashId;
    internal readonly int Mode;
    internal bool LooseOnly=>Mode==2||Mode==4;
    internal string Signature=>string.Join(";",Boxes.Concat(Spares).OrderBy(b=>b.Item.Id).Select(b=>string.Join("/",b.Path.Select(a=>a.Item.Id+":"+a.State+":"+a.Label))+"/"+b.Item.Id+":"+b.State+":"+b.Summary+":"+b.Bin.Label+":"+b.Bin.Group+":"+string.Join(",",b.Bin.Stock)));
    readonly List<string> englishExamples=new();
    internal string DisplayExample(int i)=>Words.English?englishExamples[i]:Examples[i];
    void Example(string original,string english){Examples.Add(original);englishExamples.Add(english);}
    string EnglishDescription(Box b)=>b.Route+(b.Bin.Manual?string.Join("/",b.Bin.Stock.Select(Words.Translate))+(string.IsNullOrWhiteSpace(b.Bin.Label)?"":" ["+b.Bin.Label+"]"):Labels[b.Item.Id]);
    internal string Description(Box b)=>b.Route+(b.Bin.Manual?string.Join("/",b.Bin.Stock)+(string.IsNullOrWhiteSpace(b.Bin.Label)?"":" ["+b.Bin.Label+"]"):Labels[b.Item.Id]);
    internal readonly List<string> Examples=new();
    readonly HashSet<string> seen=new();
    readonly List<Kind> stock=new();
    readonly HashSet<string> skip;
    internal bool Excluded(Item i)=>skip.Contains(i.Id);
    bool Protect(Item i)=>i==null||i.QuestItem||skip.Contains(i.Id);
    // Only item cases are traversal nodes. Never collect their contents as loose jobs.
    readonly HashSet<string> visited=new();
    IEnumerable<(Item item,Ancestor[] path)> Walk(Grid[] grids,Ancestor[] path){
        foreach(var grid in grids)foreach(var i in Items.Read(grid)){
            if(Protect(i)||!visited.Add(i.Id))continue;
            yield return (i,path);
            if(!Rules.Outer(i.StringTemplateId)||i.PinLockState==EItemPinLockState.Locked||path.Length>=10)continue;
            var childPath=path.Append(new Ancestor(i,i.PinLockState,Items.Tag(i)?.Name??"")).ToArray();
            foreach(var child in Walk(Items.Grids(i),childPath))yield return child;
        }
    }
    internal Plan(Inventory inv,int mode,HashSet<string> ignored){
        Mode=mode;skip=ignored;
        StashId=inv.Stash.Id;Root=Items.Grids(inv.Stash);
        if(Root.Length==0)throw new Exception("Stash not ready");
        if(mode!=14)foreach(var (i,path) in Walk(Root,Array.Empty<Ancestor>())){
            bool nested=path.Length>0;
            var grids=Items.Grids(i);
            if(!nested&&SmallCase.Move(i)){Collect(i,false,false);continue;}
            if(grids.Length==0){if(!nested&&!SmallCase.Known(i))Collect(i,false,false);continue;}
            var tag=Items.Tag(i);
            string group=Items.Group(i),label=tag?.Name??"";
            bool manual=i.PinLockState==EItemPinLockState.Locked;
            bool known=Rules.ActiveCase(group,manual);
            bool free=i.PinLockState==EItemPinLockState.Free;
            bool common=Rules.Common(i.StringTemplateId,i.Template.Parent?.StringId);
            bool tagged=common&&group==""&&!string.IsNullOrWhiteSpace(label);
            if(nested&&!known&&!tagged&&group=="")continue;
            var contents=grids.SelectMany(Items.Read).ToList();
            var kinds=contents.Select(Items.Classify).ToList();
            var summary=Rules.Summary(kinds);
            Entry.Logbook.LogInfo($"SF-TRACE container depth={path.Length} id={i.Id[^5..]} template={i.StringTemplateId} state={i.PinLockState} group={group} count={contents.Count} summary={summary} taggable={tag!=null}");
            if(free&&!known&&i.Template.TryCast<VestTemplate>()!=null){
                if(!nested&&Items.EmptyStorage(i))Collect(i,false,false);
                continue;
            }
            if(!manual&&!known&&common){
                if(tagged){
                    Boxes.Add(new Box(i,grids,new Bin(i.Id,"",false,label,Array.Empty<string>(),true,Rules.Outer(i.StringTemplateId)&&Rules.Key(label)=="杂物",Rules.WeaponCase(i.StringTemplateId)),path){CanTag=true});
                }else if(!nested&&contents.Count==0){
                    Spares.Add(new Box(i,grids,new Bin(i.Id,"",false,label,Array.Empty<string>()),path));
                }
                continue;
            }
            if(!manual&&!known&&contents.Count==0)continue;
            if(!known){
                var existing=Rules.Existing(kinds);
                bool display=!manual||existing.Length==0;
                if(display&&(tag==null||summary==""||group!=""&&!manual))continue;
                var bin=new Bin(i.Id,kinds.FirstOrDefault()?.Group??"",true,label,existing,WeaponCase:Rules.WeaponCase(i.StringTemplateId));
                Boxes.Add(new Box(i,grids,bin,path){DisplayOnly=display,Summary=summary,CanTag=tag!=null});
            }else{

                Boxes.Add(new Box(i,grids,new Bin(i.Id,group,false,label,kinds.SelectMany(k=>new[]{k.Group,k.Family,k.Specific}).Where(x=>x!="").ToArray()),path){CanTag=tag!=null});
                stock.AddRange(kinds);
            }
        }
        var eq=inv.Equipment;
        foreach(var slot in eq.Slots){
            if(slot==null)continue;
            var obj=slot.ContainedItem;
            if(Protect(obj)||obj.PinLockState==EItemPinLockState.Locked||slot.ID=="SecuredContainer")continue;
            if(slot.ID=="Pockets"){
                FromContainer(obj,0,Options.Pocket.Value);
            }else if(slot.ID=="Backpack"?Options.Pack.Value:slot.ID=="TacticalVest"?Options.Rig.Value:slot.IsSpecial && Options.Special.Value){
                FromContainer(obj,0);
            }
        }
        if(mode==14){
            Labels=new();
            foreach(var job in Jobs.Take(100))Example(job.Item.ShortName+" → 仓库主网格空位",
                job.Item.ShortName+" → Free stash slot");
            return;
        }
        Labels=Rules.Assign(Boxes.Select(b=>b.Bin).ToList(),stock,mode>=3);
        foreach(var b in Boxes){
            if(b.Path.Length==0&&!Rules.Outer(b.Item.StringTemplateId)&&b.Bin.Manual&&mode>=3&&string.IsNullOrWhiteSpace(b.Bin.Label)&&b.CanTag&&b.Summary!="")
                Labels[b.Item.Id]=b.Summary;
            if(!b.Bin.Manual&&b.Bin.Label!=""&&(b.State==EItemPinLockState.Free||b.Path.Length>0||b.Bin.Tagged||!Rules.AutomaticLabel(b.Bin.Group,b.Bin.Label)))
                Labels[b.Item.Id]=b.Bin.Label;
            // Never rewrite a stored tag merely because the UI changed language.
            // New tags must round-trip through the same classifier.
            if(Words.English && b.Path.Length==0 && b.CanTag && b.Bin.Label=="" && Labels[b.Item.Id] is string generated && generated!=""){
                var candidate=Words.Show(generated);
                if(Rules.Key(candidate)==Rules.Key(generated) || (b.Bin.Manual && b.DisplayOnly && generated==b.Summary))Labels[b.Item.Id]=candidate;
            }
            var next=Labels[b.Item.Id];
            if(b.Path.Length==0&&b.CanTag && next!="" && b.Bin.Label!=next)Writes.Add(b);
        }
        Jobs.Sort((a,b)=>{
            int n=(a.Kind.Family=="胸挂").CompareTo(b.Kind.Family=="胸挂");
            if(n==0)n=string.CompareOrdinal(a.Kind.Group,b.Kind.Group);
            if(n==0)n=string.CompareOrdinal(a.Kind.Fine,b.Kind.Fine);
            if(n==0)n=string.CompareOrdinal(a.Item.StringTemplateId,b.Item.StringTemplateId);
            return n;
        });
        // One cached entry per loose stack; native validation handles occupied cells.
        foreach(var g in Root)foreach(var i in Items.Read(g)){
            if(Protect(i)||!SmallCase.Loose(i))continue;
            Remember(i,Items.Classify(i));
        }
        foreach(var b in Boxes)Example((b.DisplayOnly?"仅标签 ":b.Bin.Manual?"只进 ":b.Bin.Tagged?"标签箱 ":"专用箱 ")+b.Route+b.Item.Id[^5..]+"  "+b.Bin.Label+" -> "+Labels[b.Item.Id]+"  "+(b.Bin.Manual&&!b.DisplayOnly?Description(b):""),
                (b.DisplayOnly?"Tag only ":b.Bin.Manual?"Matching only ":b.Bin.Tagged?"Tagged ":"Dedicated ")+b.Route+b.Item.Id[^5..]+"  "+b.Bin.Label+" -> "+Labels[b.Item.Id]+"  "+(b.Bin.Manual&&!b.DisplayOnly?EnglishDescription(b):""));
        Entry.Logbook.LogInfo($"SF-TRACE ammo cases={Boxes.Count(b=>!b.Bin.Manual&&b.Bin.Group=="弹药")} packs={Jobs.Count(j=>j.Kind.Fine=="盒装弹药")} total={Jobs.Count(j=>j.Kind.Group=="弹药")}");
        foreach(var spare in Spares)Example("空箱 "+spare.Item.Id[^5..]+"  仅接收游戏允许的同类物品",
                "Empty "+spare.Item.Id[^5..]+"  Compatible items only");
        Entry.Logbook.LogInfo($"SF-TRACE cases spare={Spares.Count} pistol={Boxes.Count(b=>b.Bin.Group=="手枪")} dogtag={Boxes.Count(b=>b.Bin.Group=="身份牌")} candidates pistol={Jobs.Count(j=>j.Kind.Fine=="手枪")} dogtag={Jobs.Count(j=>j.Kind.Group=="身份牌")}");
        foreach(var key in new[]{"手雷","海报"}){
            var n=Jobs.Count(x=>x.Kind.Group==key);
            var cases=Boxes.Count(b=>b.Bin.Group==key);
            if(n+cases>0)Entry.Logbook.LogInfo($"SF-TRACE sort {key} jobs={n} cases={cases} targets={Targets(new Kind(key)).Count()}");
        }
        foreach(var key in new[]{"帽子","冷兵器","胸挂","装甲胸挂","插板","电子"}){
            var picked=Jobs.FirstOrDefault(w=>w.Kind.Fine==key);
            if(picked!=null)Entry.Logbook.LogInfo($"SF-TRACE route {key} candidates={string.Join(",",Targets(picked.Kind).Select(b=>b.Bin.Overflow?"兜底":b.Bin.Group+"["+Labels[b.Item.Id]+"]"))}");
        }
        foreach(var x in Jobs.Take(100)){
            var match=Targets(x.Kind).FirstOrDefault();
            if(x.Kind.Group=="武器")Entry.Logbook.LogInfo($"SF-TRACE route model={x.Kind.Model} exact={x.Kind.Exact} broad={x.Kind.Broad} first={match?.Bin.Label}");
            if(x.Kind.Group is "杂物" or "其他")Entry.Logbook.LogInfo($"SF-TRACE junk tpl={x.Item.StringTemplateId} name={x.Item.Template._name} kind={x.Kind.Fine} targets={Targets(x.Kind).Count()}");
            Example(x.Kind.Fine+" "+x.Item.ShortName+" -> "+(match==null&&Spares.Count>0?"尝试兼容空箱":match==null?(x.Left||x.InCase?"仓库空位":LooseOnly?"同尺寸分组":Mode==4?"仓库归类":"尝试合并"):Description(match)),
                Words.Translate(x.Kind.Fine)+" "+x.Item.ShortName+" -> "+(match==null&&Spares.Count>0?"Try empty case":match==null?(x.Left||x.InCase?"Free slot":LooseOnly?"Group by size":Mode==4?"Sort in stash":"Try merge"):EnglishDescription(match)));
        }
    }
    internal readonly Dictionary<string,List<Item>> Neighbors=new();
    internal void Remember(Item item,Kind k){
        foreach(var key in new[]{k.Fine,k.Group}.Distinct()){
            if(!Neighbors.TryGetValue(key,out var l))Neighbors[key]=l=new();
            l.Add(item);
        }
    }
    void FromContainer(Item i,int depth,bool readGrid=true){
        if(depth>10)return;
        if(readGrid)foreach(var g in Items.Grids(i))foreach(var child in Items.Read(g)){
            if(Protect(child)||child.PinLockState!=EItemPinLockState.Free)continue;
            if(SmallCase.Known(child)){
                if(SmallCase.Move(child))Collect(child,true,false);
                else if(Options.Nested.Value)FromContainer(child,depth+1);
                continue;
            }
            if(Items.Grids(child).Length>0){
                if(Options.Nested.Value){
                    FromContainer(child,depth+1);
                    if(child.Template.TryCast<VestTemplate>()!=null)Collect(child,true,false);
                }
            }
            else Collect(child,true,false);
        }
        // Special-slot containers are mounted on the pocket rig, not loose loot.
        if(Options.Special.Value && depth==0 && i.Template.TryCast<PocketsTemplate>()!=null){
            var slots=i.TryCast<CompoundItem>()?.Slots;
            if(slots!=null)foreach(var slot in slots){
                var child=slot?.ContainedItem;
                if(slot!=null&&slot.IsSpecial&&!Protect(child)&&child.PinLockState!=EItemPinLockState.Locked)FromContainer(child,1);
            }
        }
    }
    void Collect(Item i,bool left,bool box){
        if(Protect(i)||i.PinLockState!=EItemPinLockState.Free||!seen.Add(i.Id))return;
        var k=Items.Classify(i);stock.Add(k);
        if(!Rules.Source(Mode,left,box))return;
        var parent=i.CurrentAddress?.Container?.ParentItem?.Id;
        if(parent!=null)Jobs.Add(new Work(i,k,parent,left,box));
    }
    internal IEnumerable<Box> Targets(Kind k)=>Boxes.Where(b=>!b.DisplayOnly&&Rules.Rank(k,b.Bin,Labels[b.Item.Id])<100)
        .OrderBy(b=>Rules.Rank(k,b.Bin,Labels[b.Item.Id])).ThenBy(b=>b.Item.Id,StringComparer.Ordinal);
}
