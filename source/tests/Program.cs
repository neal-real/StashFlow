
using EFT.InventoryLogic;
using System.IO;
using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using StashFlow;
int tests=0;
void Check(bool ok,string title){tests++;if(!ok)throw new Exception(title); }
Check(Words.IsEnglish("English","ch")&&!Words.IsEnglish("简体中文","en"),"manual override");
Check(!Words.IsEnglish("Auto","ch")&&!Words.IsEnglish("Auto","zh-CN")&&Words.IsEnglish("Auto","de"),"auto");
Words.English=true;
foreach(var tag in new[]{"插板","弹药","食品","医疗","杂物","货币","针剂","钥匙","门卡","弹匣","手枪","身份牌","手雷","海报","盒装弹药","食物","饮料","其他弹","急救","药剂","机械钥匙","电子","工具","建材","贵重品","日用","医疗材料","能源","情报","其他材料"}){
    Check(Rules.Key(Words.Show(tag))==Rules.Key(tag),"tag mismatch "+tag);
}
Check(Words.Show("确认执行")=="Confirm"&&Words.Show("跳过 3 件")=="Skipped 3 items","translate");
Check(Words.Show("查询配件均价超时")=="Pricing parts timed out","timeouts");
Check(Words.Show("自定义标签")=="自定义标签","custom");
Words.English=false;
Check(Words.Show("确认执行")=="确认执行","switch back");
Check(Rules.Key("7.62mm")=="7.62" && Rules.Key("AMMO")=="弹药","units vs Ammo");
List<Bin> Boxes(int n,string name)=>Enumerable.Range(1,n).Select(i=>new Bin(i.ToString(),name,false,"",Array.Empty<string>())).ToList();
List<Kind> food=new(){new("食品","饮料"),new("食品","食物")};
var ammo=new[]{"Caliber762x39","Caliber762x51","Caliber762x54R","Caliber9x19","Caliber545x39","Caliber556x45","Caliber86x70"}.Select(Rules.Ammo).ToList();
var manual=new Bin("s","弹药",true,"7.62×51",new[]{"7.62x51"});
for(int n=1;n<=16;n++){
    var f=Rules.Assign(Boxes(n,"食品"),food,true);
    Check(f.Count==n,"count");
    foreach(var k in food)Check(f.Values.Any(k.Matches),"food match");
    if(n==1)Check(f["1"]=="食品","single food");
    else Check(f.Values.Contains("食物")&&f.Values.Contains("饮料"),"split food");
    var a=Boxes(n,"弹药");a.Add(manual);
    var l=Rules.Assign(a,ammo,true);
    Check(l["s"]==manual.Label,"lock");
    foreach(var k in ammo){
        Check((Rules.Rank(k,manual,l["s"])<100)==(k.Specific=="7.62x51"),"exact lock");
        Check(l.Where(x=>x.Key!="s").Any(x=>k.Matches(x.Value)),"coverage "+k);
    }
    if(n<=2)Check(l.Where(x=>x.Key!="s").All(x=>x.Value=="弹药"),"both mixed");
    if(n==5)Check(l.Values.Contains("7.62")&&l.Values.Contains(".338"),"family split");
    if(n>=7)Check(new[]{"7.62x39","7.62x51","7.62x54"}.All(l.Values.Contains),"exact split");
    var prev=a.Select(b=>b with{Label=l[b.Id]}).ToList();
    var normal=Rules.Assign(prev,new(),false);
    Check(prev.All(b=>normal[b.Id]==b.Label),"normal stable");
}
var pins=Boxes(2,"食品");pins[0]=pins[0] with{Stock=new[]{"饮料","饮料"}};
Check(Rules.Assign(pins,food,true)["1"]=="饮料","respect stock");
Check(Rules.Rank(food[0],manual,"")>=100,"blank lock");
Check(Rules.Rank(ammo[1],manual,"7.62x51")<Rules.Rank(ammo[1],pins[0],"弹药"),"manual priority");
foreach(var name in new[]{"7.62×51","7.62X51","7.62x51mm","762x51","7.62*51"})Check(ammo[1].Matches(name),"alias "+name);
Check(ammo[3].Matches("9毫米"),"9");
Check(ammo[4].Matches("5.45"),"5.45");
Check(ammo[5].Matches("5.56"),"5.56");
Check(ammo[2].Matches("7.62x54R"),"54R");
Check(ammo[0].Matches("子弹箱"),"all");
Check(!ammo[1].Matches("7.62x5"),"substring");
foreach(var (mode,expected) in new[]{(1,"100"),(2,"010"),(3,"000"),(4,"110")}) {
    Check(Rules.Source(mode,true,false)==(expected[0]=='1'),"left mode");
    Check(Rules.Source(mode,false,false)==(expected[1]=='1'),"loose mode");
    Check(Rules.Source(mode,false,true)==(expected[2]=='1'),"bin mode");
}
var allLabeled=Boxes(2,"食品").Select(b=>b with{Label="旧标签"}).ToList();
Check(Rules.Assign(allLabeled,food,false).Values.All(s=>s=="旧标签"),"preserve");
Check(!Rules.Assign(allLabeled,food,true).Values.Contains("旧标签"),"reset");
foreach(bool active in new[]{true,false})foreach(bool here in new[]{true,false})
foreach(bool settingsOpen in new[]{true,false})foreach(bool modal in new[]{true,false})
foreach(bool review in new[]{true,false})foreach(bool busy in new[]{true,false}){
    var decision=DialogInput.Resolve(active,here,settingsOpen,modal,review,busy);
    var expectedAction=DismissAction.Pass;
    if(active&&here&&!settingsOpen){
        if(modal)expectedAction=busy?DismissAction.StopAndClose:DismissAction.Close;
        if(review)expectedAction=DismissAction.CancelOffer;
    }
    Check(decision==expectedAction,"dialog input routing");
}
var dock=Rules.Dock(2560,1440,1144,184,64);
Check(dock.x+dock.w<=1144-32 && dock.y>=4,"high pin stays clear");
var hi=Rules.Dock(3840,2160,1950,1500,96);
Check(hi.w==162,"60 percent of previous high-res width");
var movedBar=Rules.Dock(3840,2160,1950,1500,96,-60,100,6,122);
Check(movedBar.x==hi.x-60 && movedBar.y==hi.y+122,"independent XY");
var regularDock=Rules.Dock(1920,1080,900,810,72);
Check(regularDock.w==138 && (regularDock.h-Rules.Handle(regularDock.w))/6-Rules.Gap(regularDock.w)==46 && regularDock.y+regularDock.h==810,"1080p size and anchor");
foreach(var (wide,high) in new[]{(800,600),(1280,720),(1920,1080),(2560,1440),(3440,1440),(3840,2160)}){
    var ps=Rules.PanelScale(wide,high);
    Check(ps*880<=wide-15 && ps*552<=high-15,"panel fits");
    foreach(int zoom in new[]{80,100,120,140,160})
    foreach(int shift in new[]{-1800,0,1800})
    foreach(int verticalShift in new[]{-4096,-50,0,50,4096})
    foreach(int rowsCount in new[]{5,6})
    foreach(float anchorY in new[]{120f,high*.76f}){
        var bar=Rules.Dock(wide,high,wide*.5f,anchorY,64,shift,zoom,rowsCount,verticalShift);
        Check(bar.x>=4 && bar.y>=4 && bar.x+bar.w<=wide-3 && bar.y+bar.h<=high-3,"dock fits");
        Check((bar.h-Rules.Handle(bar.w))/rowsCount-Rules.Gap(bar.w)>=MathF.Round(bar.w*.098f)*2.45f,"two lines fit");
    }
}
Check(Rules.Earlier(9,0,1,1),"previous row");
Check(Rules.Earlier(1,1,2,1),"left");
Check(!Rules.Earlier(1,1,1,1),"identity");
Check(!Rules.Earlier(0,3,4,2),"below");
Check(!Rules.Earlier(-1,-1,1,1),"invalid");
var rng=new Random(104);
foreach(int size in new[]{0,1,2,4,10,60,460,463}){
    for(int k=0;k<30;k++){
        var keys=Enumerable.Range(0,size).Select(_=>rng.Next(12).ToString()).ToArray();
        var cells=Enumerable.Range(0,size).Append(-1).ToArray();
        foreach(var s in LooseOrder.Steps(keys)){
            if(cells[s.from]!=s.item||cells[s.to]!=-1)throw new Exception("occupied destination");
            cells[s.to]=s.item;cells[s.from]=-1;
        }
        Check(cells[size]==-1&&cells.Take(size).SequenceEqual(Enumerable.Range(0,size).OrderBy(i=>keys[i],StringComparer.Ordinal)),"stable group");
    }
}
Kind kit=new("医疗","急救"), stim=new("医疗","针剂"), rig=new("装备","胸挂"),armor=new("装备","护甲");
bool Accept(Kind incoming,string label,params Kind[] contents){
    var b=new Bin("test",contents.FirstOrDefault()?.Group??"",true,label,Rules.Existing(contents));
    return Rules.Rank(incoming,b,label)<100;
}
Check(Accept(kit,"",kit),"untagged medical bag");
Check(!Accept(stim,"",kit),"no new subtype");
Check(!Accept(stim,"医疗",kit),"tag cannot widen");
Check(!Accept(kit,"医疗"),"empty even if tagged");
Check(!Accept(kit,"",kit,food[0]),"mixed categories");
Check(!Accept(kit,"",kit,new Kind("其他")),"unknown");
Check(!Accept(kit,"食品",kit),"contradictory label");
Check(!Accept(kit,"针剂",kit,stim),"manual restriction");
Check(Accept(kit,"急救",kit,stim),"existing subtype");
Check(Accept(rig,"",armor,rig),"rig in existing rig and armor box");
Check(!Accept(new Kind("装备","头盔"),"",armor,rig),"no helmet");
Check(!Accept(rig,"",armor),"no rig");
Check(!Accept(food[0],"",food[1]),"no drinks");
Check(!Accept(new Kind("其他"),"",new Kind("其他")),"unknown category");
Check(!Accept(ammo[0],"",ammo[1]),"exact subtype");
Check(!Rules.Source(4,false,true),"no extraction");
Kind weapon=new("武器"),mod=new("配件"),package=new("弹药","盒装弹药");
Check(Rules.Summary(new[]{weapon,weapon,mod})=="枪+枪配件","two types");
Check(Rules.Summary(new[]{kit,weapon})=="枪+医疗","two groups");
Check(Rules.Summary(new[]{kit,weapon,mod})=="杂物","many groups");
Check(Rules.Summary(new[]{kit,stim})=="医疗","one group");
Check(Rules.Summary(Array.Empty<Kind>())=="","empty");
Check(Rules.ActiveCase("弹药",false)&&!Rules.ActiveCase("弹药",true),"case policy");
var cases=Boxes(2,"弹药");
var tags=Rules.Assign(cases,new(){package,ammo[0]},true);
foreach(var b in cases){
    Check(Rules.Rank(package,b,tags[b.Id])<100,"boxed");
    Check(Rules.Rank(ammo[0],b,tags[b.Id])<100,"loose");
    Check(Rules.Rank(kit,b,tags[b.Id])>=100,"no meds");
}
var pistol=Rules.EquipmentKind("pistol");
var pc=new Bin("p","手枪",false,"",Array.Empty<string>());
var dc=new Bin("d","身份牌",false,"",Array.Empty<string>());
Check(Rules.ActiveCase("手枪",false)&&Rules.ActiveCase("身份牌",false),"unlocked automatic");
Check(!Rules.ActiveCase("手枪",true)&&!Rules.ActiveCase("身份牌",true),"empty lock");
Check(Rules.Rank(pistol,pc,"")<100&&Rules.Rank(pistol,dc,"")>=100,"pistol only");
Check(Rules.Rank(new Kind("身份牌"),dc,"")<100,"dogtag");
Check(Rules.Rank(weapon,pc,"")>=100,"no other group");
Check(Rules.SpareAccepts(kit,"",null),"first free");
Check(Rules.SpareAccepts(kit,"",kit),"same");
Check(!Rules.SpareAccepts(stim,"",kit),"no extra subtype");
Check(!Rules.SpareAccepts(kit,"食品",null),"spare label");
Check(!Rules.SpareAccepts(new("其他"),"",null),"unknown");
// Interrupt a permutation at every possible step and replan only live movable items.
var sample=new[]{"g","c","a","d","f","b","e"};
var route=LooseOrder.Steps(sample);
for(int stop=0;stop<route.Count;stop++){
    var slots=Enumerable.Range(0,sample.Length).Append(-1).ToArray();
    foreach(var st in route.Take(stop)){slots[st.to]=st.item;slots[st.from]=-1;}
    int blocked=route[stop].item, fixedAt=Array.IndexOf(slots,blocked);
    var positions=Enumerable.Range(0,slots.Length).Where(i=>slots[i]!=blocked&&slots[i]>=0).Append(Array.IndexOf(slots,-1)).ToArray();
    var keys=positions.SkipLast(1).Select(i=>sample[slots[i]]).ToArray();
    foreach(var st in LooseOrder.Steps(keys)){
        int src=positions[st.from],dst=positions[st.to];
        if(slots[src]<0||slots[src]==blocked||slots[dst]!=-1)throw new Exception("replan overwrite");
        slots[dst]=slots[src];slots[src]=-1;
    }
    Check(slots[fixedAt]==blocked&&slots.OrderBy(i=>i).SequenceEqual(Enumerable.Range(-1,slots.Length))&&positions.SkipLast(1).Select(i=>sample[slots[i]]).SequenceEqual(keys.OrderBy(k=>k,StringComparer.Ordinal)),"replan after refusal");
}
var junk=new Bin("junk","杂物",false,"工具",Array.Empty<string>());
foreach(var family in new[]{"电子","情报","医疗材料","其他材料"}){
    var k=new Kind("杂物",family);
    Check(Rules.Rank(k,junk,"工具")<100,"overflow "+family);
    Check(Rules.Rank(k,junk,family)<Rules.Rank(k,junk,"工具"),"priority "+family);
    Check(Rules.Rank(k,junk with{Manual=true},"工具")==100,"lock "+family);
}
Check(Rules.Rank(kit,junk,"工具")==100,"non junk");
var tmp=Directory.CreateTempSubdirectory();
try{
    var locale=Path.Combine(tmp.FullName,"en.json");
    string artwork="abc123abc123abc123abc123";
    var names=new Dictionary<string,string>{{artwork+" Name","Special edition poster"},{"123456789012345678901234 Name","Wi-Fi camera"}};
    File.WriteAllText(locale,JsonSerializer.Serialize(names));
    CaseData.ReadNames(locale,Items.Posters,Items.Wifi);
    Check(Items.Wifi.Contains("123456789012345678901234"),"camera locale");
    Check(Items.Posters.SetEquals([artwork])&&Items.Classify(new Item{StringTemplateId=artwork,Template=new BarterItemTemplate()}).Group=="海报","locale before barter");
    Items.Posters.Clear();Items.Wifi.Clear();
    Check(Items.TubeId=="697883474afb9f7de10380ba"&&Items.PlateCaseId=="67600929bd0a0549d70993f6","SPT 5 case ids");
}finally{tmp.Delete(true);}
CompoundItem Case(string tpl,string label,params Item[] items){
    var c=new CompoundItem{StringTemplateId=tpl};
    c.Components.Add(new TagComponent{Name=label});
    var g=new Grid{ParentItem=c};
    c.Grids=new[]{g};
    foreach(var item in items){g.ItemsKeyList.Add(item);item.CurrentAddress.Container=g;}
    return c;
}
const string regular="59fb042886f7746c5005a7b2",large="5c0a840b86f7742ffa4f2482",wc="59fb023c86f7746d0d4b423c";
foreach(var tpl in new[]{"5783c43d2459774bbe137486","60b0f6c058e0b0481a09ad11","59fafd4b86f7745ca07e1232"}){
    bool keyTool=tpl.StartsWith("59");
    var moveOpt=keyTool?Options.MoveKeys:Options.MoveWallet;
    var sellOpt=keyTool?Options.SellKeys:Options.SellWallet;
    var obj=Case(tpl,"");
    var bin=Case(regular,keyTool?"钥匙串":"空钱包");
    var stashSmall=Case("stash","",obj,bin);
    var world=new Inventory{Stash=stashSmall};
    var pSmall=new Plan(world,2,new());
    Check(pSmall.Jobs.Single().Item==obj&&pSmall.Targets(Items.Classify(obj)).Single().Item==bin,"small routing");
    Check(!Lot.Scan(stashSmall,new()).Any(),"default sell");
    moveOpt.Value=false;
    Check(!new Plan(world,2,new()).Jobs.Any(),"move disabled");
    sellOpt.Value=true;
    var sale=Lot.Scan(stashSmall,new()).Single();
    Check(Lot.Scan(stashSmall,new(),obj.Id).Single()==sale,"single");
    sellOpt.Value=false;
    Check(!sale.Matches(obj,stashSmall.Id,new()),"setting revoked");
    sellOpt.Value=moveOpt.Value=true;
    Check(!Lot.Scan(stashSmall,new(){obj.Id}).Any(),"excluded");
    obj.PinLockState=EItemPinLockState.Pinned;
    Check(!Lot.Scan(stashSmall,new()).Any()&&!new Plan(world,2,new()).Jobs.Any(),"pin");
    obj.PinLockState=EItemPinLockState.Free;
    obj.Grids[0].ItemsKeyList.Add(new Item());
    Check(!sale.Matches(obj,stashSmall.Id,new())&&!new Plan(world,2,new()).Jobs.Any(),"nonempty raw grid");
    obj.Grids[0].ItemsKeyList.Clear();
    obj.IsEmpty=false;
    Check(!SmallCase.Move(obj)&&!Lot.Allowed(obj,stashSmall.Id,new()),"native nonempty");
    obj.IsEmpty=true;
    var packSmall=Case("pack","",obj);
    world=new Inventory{Stash=Case("stash","")};
    world.Equipment.Slots.Add(new Slot{ID="Backpack",ContainedItem=packSmall});
    Options.Nested.Value=false;
    foreach(int mode in new[]{1,14})Check(new Plan(world,mode,new()).Jobs.Single().Item==obj,"pack transfer");
    Options.Nested.Value=true;
    sellOpt.Value=false;
}
{
    var tagSample=new Item{StringTemplateId="virtual-A",Template=new WeaponTemplate{model="Demo-31",ammoCaliber="Caliber762x51"}};
    var byName=Case(wc," DEMO 31 ");
    var byFull=Case("5b6d9ce188a4501afc1b2b25","7.62 × 51");
    var byFamily=Case(wc,"7.62");
    var byOther=Case(wc,"5.56x45");
    var anyCase=Case(wc,"枪");
    var otherModel=Case(wc,"Demo-3");
    var ammoOnly=Case("5aafbde786f774389d0cbc0f","7.62x51");
    var inside=Case(regular,"收藏",byFull);
    var leftover=Case(large,"杂物");
    var fixture=Case("stash","",tagSample,anyCase,byFamily,byOther,byName,otherModel,inside,ammoOnly,leftover);
    foreach(int mode in new[]{2,4}){
        var testPlan=new Plan(new Inventory{Stash=fixture},mode,new());
        var targetKind=testPlan.Jobs.Single().Kind;
        Item[] Get(Kind kind)=>testPlan.Targets(kind).Select(b=>b.Item).ToArray();
        Check(Get(targetKind).SequenceEqual(new Item[]{byName,byFull,byFamily,anyCase,leftover}),"model, full, broad, generic, overflow");
        Check(Get(Rules.EquipmentKind("","Caliber762x39")).SequenceEqual(new Item[]{byFamily,anyCase,leftover}),"broad only, no sibling");
        Check(Get(Rules.EquipmentKind("","Caliber556x45")).SequenceEqual(new Item[]{byOther,anyCase,leftover}),"other family");
        Check(Get(Rules.EquipmentKind("",null)).SequenceEqual(new Item[]{anyCase,leftover}),"null does not guess");
        Check(Get(Rules.Ammo("Caliber762x51")).SequenceEqual(new Item[]{ammoOnly,leftover}),"separate numeric tags");
        Check(!testPlan.Writes.Any(b=>b.Item==byName||b.Item==byFamily||b.Item==byFull),"keep tags");
        Check(!Rules.SpareAccepts(targetKind,"",Rules.EquipmentKind("","Caliber762x39")),"do not mix spare");
        Check(Rules.SpareAccepts(targetKind,"",Rules.EquipmentKind("","7.62X51")),"same code spare");
        var lockedBin=new Bin("locked","武器",true,"7.62",Rules.Existing(new[]{targetKind}));
        Check(Rules.Rank(targetKind,lockedBin,"7.62")<100&&Rules.Rank(targetKind with{TemplateId="virtual-B"},lockedBin,"7.62")==100,"preserve locked stock");
    }
}
foreach(var key in new[]{"手雷","海报"}){
    bool poster=key=="海报";
    string tpl=poster?"tube":"5e2af55f86f7746d4159f07c";
    Item Piece()=>poster?new Item{Template=new InfoTemplate{_name="item_poster_art"}}:new Item{Template=new ThrowWeapTemplate()};
    foreach(var label in poster?new[]{"","海报","海报箱","海报筒","海报箱子","海报桶","Poster tube"}:
        new[]{"","手雷","手雷箱","手榴弹","手榴弹箱","手榴弹箱子","投掷物","Grenade case"}){
        foreach(int mode in new[]{1,2,4}){
            var target=Case(tpl,label);
            if(poster)target.Template._name="item_container_poster_tube";
            var loose=Piece();
            var other=Case(regular,key);
            var store=Case("stash","",target,other);
            var inventory=new Inventory{Stash=store};
            if(mode==1)inventory.Equipment.Slots.Add(new Slot{ID="Backpack",ContainedItem=Case("pack","",loose)});
            else {store.Grids[0].ItemsKeyList.Add(loose);loose.CurrentAddress.Container=store.Grids[0];}
            var plan=new Plan(inventory,mode,new());
            Words.English=true;
            var planEn=new Plan(inventory,mode,new());
            Check(planEn.Labels[target.Id]==(label==""?Words.Show(key):label),"English tags "+key);
            Check(planEn.Targets(planEn.Jobs.Single().Kind).First().Item==target,"English route");
            Check(planEn.DisplayExample(0).StartsWith("Dedicated")||planEn.DisplayExample(0).StartsWith("Tagged"),"English preview");
            Words.English=false;
            var job=plan.Jobs.Single();
            Check(job.Kind.Group==key&&plan.Targets(job.Kind).First().Item==target,"dedicated first "+label+mode);
            Check(plan.Labels[target.Id]==(label==""?key:label),"preserve alias "+label);
            Check(!plan.Targets(new Kind(poster?"手雷":"海报")).Any(),"no cross route");
            Check(!new Plan(inventory,mode,new(){target.Id}).Targets(job.Kind).Any(b=>b.Item==target),"excluded dedicated case");
            target.PinLockState=EItemPinLockState.Locked;
            Check(!new Plan(inventory,mode,new()).Targets(job.Kind).Any(b=>b.Item==target),"locked empty dedicated case");
        }
    }
    var nestedBox=Case(tpl,"",Piece());
    if(poster)Items.TubeId=tpl;
    var nestedPlan=new Plan(new Inventory{Stash=Case("stash","",Case(large,"",nestedBox),Piece())},2,new());
    Check(nestedPlan.Targets(new Kind(key)).Single().Item==nestedBox,"nested occupied "+key);
    Check(Rules.Rank(new Kind(key),new Bin("x",key,false,"",[]),key+"收藏")==100,"specific label preserved");
    Items.TubeId=null;
}
Items.GrenadeCaseId="local-case";
Check(Items.Group(Case("local-case",""))=="手雷","local case template");
Items.GrenadeCaseId=null;
{
    const string cameraId="5b4391a586f7745321235ab2";
    var camera=new Item{StringTemplateId=cameraId};
    var wifi=Items.Classify(camera);
    Check(wifi==new Kind("杂物","电子"),"camera by ID");
    Check(Items.Classify(new Item{Template=new Template{_name="item_wifi_camera"}})==wifi,"camera by name");
    foreach(string tag in new[]{"帽","帽子","帽子箱","头戴","Hats"})
        Check(Items.Classify(new Item{Template=new HatTemplate()}).Matches(tag),"hat "+tag);
    foreach(string tag in new[]{"刀","刀具","冷兵器","近战武器","撬棍","近战箱"})
        Check(Items.Classify(new Item{Template=new OneHandedLongMeleeTemplate()}).Matches(tag),"melee "+tag);
    var plate=new Item{Template=new PlatesTemplate()};
    var normal=Case("rig","");normal.Template=new ChestRigTemplate();
    var carrier=Case("carrier","");carrier.Template=new PlateCarrierTemplate();
    var fitted=Case("custom","");fitted.Template=new VestTemplate();
    fitted.Slots.Add(new Slot{ContainedItem=plate});
    Check(Items.EmptyStorage(fitted)&&Items.Classify(fitted).Matches("装甲胸挂"),"plates stay attached");
    Check(Items.Classify(normal).Matches("普通胸挂")&&!Items.Classify(normal).Matches("甲挂"),"ordinary rig");
    foreach(var item in new[]{normal,carrier,fitted})
        Check(Items.Classify(item).Matches("胸挂"),"shared rig");
    var dedicated=Case("67600929bd0a0549d70993f6","防弹插板箱");
    var rigBox=Case(regular,"胸挂");var heavyBox=Case(large,"甲挂");var alt=Case(regular,"防弹插片");
    var worn=Case("worn","");worn.Template=new PlateCarrierTemplate();
    var pack=Case("pack","",normal,carrier,fitted);
    var testInv=new Inventory{Stash=Case("stash","",dedicated,rigBox,heavyBox,alt)};
    testInv.Equipment.Slots.Add(new Slot{ID="Backpack",ContainedItem=pack});
    testInv.Equipment.Slots.Add(new Slot{ID="TacticalVest",ContainedItem=worn});
    var plain=new Plan(testInv,14,new());
    Check(plain.Jobs.Count==3&&plain.Jobs.All(x=>x.Left)&&plain.Writes.Count+plain.Boxes.Count+plain.Spares.Count==0,"transfer without sorting");
    var leftPlan=new Plan(testInv,1,new());
    Check(leftPlan.Jobs.Select(x=>x.Item).ToHashSet().SetEquals(new[]{normal,carrier,fitted}),"move nested rigs only, not worn or installed items");
    Check(leftPlan.Targets(Items.Classify(normal)).Single().Item==rigBox,"normal rig destination");
    Check(leftPlan.Targets(Items.Classify(fitted)).Select(x=>x.Item).SequenceEqual([heavyBox,rigBox]),"armored then general");
    Check(leftPlan.Targets(Items.Classify(plate)).Select(x=>x.Item).SequenceEqual([dedicated,alt]),"plate case first");
    Items.PlateCaseId="customPlate";
    Check(Items.Group(Case("customPlate",""))=="插板","variant case");
    Items.PlateCaseId=null;
    var loaded=Case("rig","",new Item());loaded.Template=new VestTemplate();
    Check(!Items.EmptyStorage(loaded),"don't hide cargo");
    Check(new Plan(new Inventory{Stash=Case("stash","",loaded,normal,carrier,fitted)},2,new()).Jobs.Count==3,"loose rig scope");
    foreach(string outerId in new[]{regular,large})foreach(var name in new[]{"","电子","工具","杂物","垃圾箱"}){
        var misc=Case(outerId,"杂物",new Item());
        var junkCase=Case("5b7c710788a4506dec015957",name);
        var electronics=Case(regular,"电子");
        var storage=Case("stash","",misc,Case(large,"",junkCase),electronics,camera,new Item{QuestItem=true});
        var inventory=new Inventory{Stash=storage};
        var plan=new Plan(inventory,2,new());
        Check(plan.Jobs.Single().Item==camera,"quest protection");
        var routing=plan.Targets(wifi).Select(x=>x.Item).ToArray();
        Check(routing.SequenceEqual([junkCase,electronics,misc]),"order "+name);
        Check(routing.First(i=>i!=junkCase)==electronics&&routing.Last()==misc,"overflow "+name);
        foreach(var incoming in new[]{new Kind("其他"),new Kind("装备","帽子"),new Kind("食品","食物")})
            Check(plan.Targets(incoming).Single().Item==misc,"catch all "+incoming);
        Check(!new Plan(inventory,2,new(){misc.Id}).Targets(new Kind("其他")).Any(),"excluded overflow");
        misc.PinLockState=EItemPinLockState.Locked;
        Check(!new Plan(inventory,2,new()).Targets(wifi).Any(b=>b.Item==misc),"locked overflow");
        misc.PinLockState=EItemPinLockState.Free;junkCase.PinLockState=EItemPinLockState.Locked;
        Check(new Plan(inventory,2,new()).Targets(wifi).First().Item==electronics,"locked empty junk");
    }
}
var wallet=Case("5783c43d2459774bbe137486","",new Item{Template=new MoneyTemplate()});
var cash=Case("59fb016586f7746d0d4b423a","钱箱");
var pistols=Case("567143bf4bdc2d1a0f8b4567","");
var dogBag=Case("5c093e3486f77430cb02e593","狗牌");
var fridge=Case("5c093db286f7740a1b2617e3","");
var inner=Case(regular,"收藏",pistols,dogBag,cash,fridge,new Item{Template=new HelmetTemplate()});
var outer=Case(large,"",inner,wallet,new Item{Template=new MoneyTemplate()});
var helmets=Case(regular,"头盔",new Item{Template=new HelmetTemplate()});
var parts=Case(wc,"武器配件箱",new Item{Template=new ModTemplate()});
var guns=Case(wc,"武器箱");
var precise=Case(regular,"头盔 仅收藏");
var reserve=Case(wc,"武器配件-专用");
var root=Case("stash","",outer,helmets,parts,guns,precise,reserve,new Item{Template=new HelmetTemplate()},new Item{Template=new MoneyTemplate()});
var inv=new Inventory{Stash=root};
var head=new Kind("装备","头盔");
foreach(int mode in new[]{2,3,4}){
    var plan=new Plan(inv,mode,new());
    Check(plan.Jobs.Count==(mode==3?0:2)&&plan.Jobs.All(x=>x.Parent==root.Id),"nested contents never become jobs");
    Check(plan.Targets(head).Single().Item==helmets,"helmet exact");
    Check(plan.Targets(mod).Single().Item==parts,"parts only");
    Check(plan.Targets(weapon).Single().Item==guns,"weapon only");
    Check(plan.Targets(pistol).First().Item==pistols,"pistol before weapons");
    Check(plan.Targets(new Kind("货币")).Select(x=>x.Item).ToHashSet().SetEquals(new Item[]{cash,wallet}),"nested currency");
    Check(plan.Targets(new Kind("身份牌")).Single().Item==dogBag,"dogBag");
    Check(plan.Targets(food[0]).Single().Item==fridge&&plan.Targets(food[1]).Single().Item==fridge,"food");
    Check(!plan.Writes.Any(),"no tag changes");
    var target=plan.Targets(pistol).First();
    Check(target.Path.Length==2&&target.AtPath(root.Id),"parent chain");
    var addr=inner.CurrentAddress.Container;inner.CurrentAddress.Container=root.Grids[0];
    Check(!target.AtPath(root.Id),"moved parent");
    inner.CurrentAddress.Container=addr;
    outer.PinLockState=EItemPinLockState.Locked;
    Check(!target.AtPath(root.Id),"lock after preview");
    Check(!new Plan(inv,mode,new()).Targets(new Kind("货币")).Any(),"locked outer");
    outer.PinLockState=EItemPinLockState.Free;
    Check(!new Plan(inv,mode,new(){outer.Id}).Targets(new Kind("货币")).Any(),"excluded outer");
    Check(new Plan(inv,mode,new(){inner.Id}).Targets(new Kind("货币")).Single().Item==wallet,"excluded subtree");
}
foreach(string scenario in new[]{"batch","single","full","timeout","cancel","extra","auto","restricted","changed","badprice","removed","fee","late","noack","noremove"}){
    var one=new Item{StackObjectsCount=6};var dummy=new Item();
    var two=new Item();var hidden=new Item();
    var saleRoot=Case("stash","",one,new Item{QuestItem=true},new Item{CanSellOnRagfair=false},
        new Item{PinLockState=EItemPinLockState.Locked},new Item{PinLockState=EItemPinLockState.Pinned},dummy,Case(regular,"",hidden),two);
    var ignored=new HashSet<string>{dummy.Id};
    var candidate=Lot.Scan(saleRoot,ignored).ToArray();
    Check(candidate.Length==2&&candidate[0].Id==one.Id&&candidate[1].Id==two.Id,"scope "+scenario);
    var ctrl=new InventoryController();ctrl.Inventory.Stash=saleRoot;
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var market=ui._ragfair;
    if(scenario=="full")market.MaxOffersCount=1;
    var sent=new List<string>();
    market.send=id=>{
        sent.Add(id);
        if(scenario=="timeout")return;
        if(scenario!="noremove")saleRoot.Grids[0].ItemsKeyList.RemoveAll(i=>i.Id==id);
        if(scenario!="noack"){market.MyOffersCount++;market.callback();}
    };
    ui.setup=w=>{
        if(w._selectedItem!=one)return;
        if(scenario=="auto"||scenario=="extra"){
            w._offerContext.SelectedItemsIds=new[]{one.Id,two.Id};
            w._offerContext.AutoSelectSimilar=scenario=="auto";
        }
        if(scenario=="changed")one.StackObjectsCount++;
        if(scenario=="removed")saleRoot.Grids[0].ItemsKeyList.Remove(one);
        if(scenario=="restricted")w.result.Succeed=false;
        if(scenario=="badprice")w._pricesPanel.Average=float.NaN;
        if(scenario=="fee")w._addOfferButton.Interactable=false;
        if(scenario=="late")w._pricesPanel._loader.activeInHierarchy=true;
    };
    var sale=new QuickOffer();
    sale.Start(ctrl.Inventory,ignored,scenario=="single"?two.Id:null);
    for(int tick=0;sale.Busy&&tick<300;tick++){
        UnityEngine.Time.unscaledTime+=.125f;
        UnityEngine.Input.escape=scenario=="cancel"&&tick==2;
        sale.Tick(ctrl,true);
    }
    var expected=scenario switch{
        "batch" or "auto"=>new[]{one.Id,two.Id},
        "cancel" or "late" or "badprice" or "fee"=>Array.Empty<string>(),
        "full" or "timeout" or "noack" or "noremove"=>new[]{one.Id},
        _=>new[]{two.Id}
    };
    Check(!sale.Busy&&sent.SequenceEqual(expected),"sale flow "+scenario);
}
Check(!Lot.Rubles("other",500,500)&&!Lot.Rubles("5449016a4bdc2d6f028b456f",2,500),"currency/price mismatch");
{
    var ex=new Exclusions();var path=Path.GetTempFileName();
    try{
        ex.Save(path,["one"]);ex.Save(path,["one","two"]);ex.Load(path);
        string[] ids=null;
        Check(System.Threading.SpinWait.SpinUntil(()=>ex.Loaded(out ids),5000)&&ids.SequenceEqual(["one","two"]),"ordered exclusion writes across reopen");
    }finally{File.Delete(path);}
}
foreach(string scenario in new[]{"rig","carrier","loadedRig","rigSlot","single","batch","loaded","nested","secondGrid","slot","locked","pinned","excluded","restricted","quest","notBag","unknown","changed","raid","moved","filledLate","emptyMulti"}){
    var bag=Case("testpack","");bag.Template=new BackpackTemplate();
    var stash=Case("stash","",bag);
    var ctrl=new InventoryController();ctrl.Inventory.Stash=stash;
    var ignored=new HashSet<string>();
    switch(scenario){
        case "rig":bag.Template=new ChestRigTemplate();break;
        case "carrier":bag.Template=new PlateCarrierTemplate();break;
        case "loadedRig":bag.Template=new VestTemplate();goto case "loaded";
        case "rigSlot":bag.Template=new PlateCarrierTemplate();goto case "slot";
        case "loaded":bag.Grids[0].ItemsKeyList.Add(new Item());break;
        case "nested":bag.Grids[0].ItemsKeyList.Add(Case("another",""));break;
        case "emptyMulti":case "secondGrid":
            bag.Grids=[bag.Grids[0],new Grid{ParentItem=bag}];
            if(scenario=="secondGrid")bag.Grids[1].ItemsKeyList.Add(new Item());break;
        case "slot":bag.Slots.Add(new Slot{ContainedItem=new Item()});break;
        case "locked":bag.PinLockState=EItemPinLockState.Locked;break;
        case "pinned":bag.PinLockState=EItemPinLockState.Pinned;break;
        case "excluded":ignored.Add(bag.Id);break;
        case "restricted":bag.CanSellOnRagfair=false;break;
        case "quest":bag.QuestItem=true;break;
        case "notBag":bag.Template=new Template();break;
        case "unknown":bag.IsEmpty=false;break;
    }
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var sent=new List<string>();
    ui._ragfair.send=id=>{sent.Add(id);stash.Grids[0].ItemsKeyList.Clear();ui._ragfair.callback();};
    var sale=new QuickOffer();
    sale.Start(ctrl.Inventory,ignored,scenario=="batch"?null:bag.Id);
    if(scenario=="changed")bag.Grids[0].ItemsKeyList.Add(new Item());
    for(int tick=0;sale.Busy&&tick<150;tick++){
        UnityEngine.Time.unscaledTime+=.25f;
        if(tick==2){
            if(scenario=="filledLate")bag.Grids[0].ItemsKeyList.Add(new Item());
            if(scenario=="moved")stash.Grids[0].ItemsKeyList.Clear();
            if(scenario=="raid")Lobby.RaidBlocked=true;
        }
        sale.Tick(ctrl,true);
    }
    Lobby.RaidBlocked=false;
    Check(!sale.Busy&&(scenario is "rig" or "carrier" or "single" or "emptyMulti"?sent.SequenceEqual(new[]{bag.Id}):sent.Count==0),"backpack "+scenario);
}
foreach(string scenario in new[]{"deny","throwFirst","rejectFirst","expire","direct","nested","outside","empty","changed","removed","moved","lock","parentLock","ignore","parentIgnore","ignoreLate","lateAdd","cancel","raid","circular","other","secondGrid","full","noAck","clickedStash"}){
    var one=new Item();var two=new Item();var third=new Item();
    var saleInner=Case("sub","",third);var omit=new Item();
    var box=Case("box","",one,two,saleInner,omit,new Item{PinLockState=EItemPinLockState.Locked},new Item{QuestItem=true},
        new Item{PinLockState=EItemPinLockState.Pinned},new Item{CanSellOnRagfair=false},Case("empty",""));
    var saleOuter=Case("saleOuter","",box,new Item());
    var stash=Case("stash","",saleOuter,new Item());
    var ctrl=new InventoryController();ctrl.Inventory.Stash=stash;
    var ignoreSet=new HashSet<string>{omit.Id};
    switch(scenario){
        case "direct":ctrl.Inventory.Stash=Case("stash","",box);break;
        case "secondGrid":
            var g=new Grid{ParentItem=box};box.Grids=[box.Grids[0],g];
            box.Grids[0].ItemsKeyList.Remove(two);g.ItemsKeyList.Add(two);two.CurrentAddress.Container=g;break;
        case "empty":box.Grids[0].ItemsKeyList.Clear();break;
        case "outside":Case("equipment","",box);break;
        case "parentIgnore":ignoreSet.Add(saleOuter.Id);break;
        case "ignore":ignoreSet.Add(box.Id);break;
        case "lock":box.PinLockState=EItemPinLockState.Locked;break;
        case "parentLock":saleOuter.PinLockState=EItemPinLockState.Pinned;break;
        case "circular":saleOuter.CurrentAddress.Container=box.Grids[0];break;
        case "other":saleOuter.Grids[0].ItemsKeyList.Remove(box);break;
    }
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var sent=new List<string>();
    ui._ragfair.send=id=>{
        sent.Add(id);foreach(var grid in box.Grids)grid.ItemsKeyList.RemoveAll(x=>x.Id==id);
        if(scenario!="noAck"){ui._ragfair.MyOffersCount++;ui._ragfair.callback();}
    };
    if(scenario=="full")ui._ragfair.MaxOffersCount=1;
    var sale=new QuickOffer();sale.Start(ctrl.Inventory,ignoreSet,null,scenario=="clickedStash"?stash:box);
    if(scenario=="throwFirst")ui._ragfair.selectable=i=>i==one?throw new InvalidOperationException():true;
    if(scenario=="rejectFirst")ui._ragfair.selectable=i=>i!=one;
    if(sale.Busy){
        sale.Tick(ctrl,true);
        Check(sale.Reviewing&&sent.Count==0&&ui._addOfferWindow==null,"await consent "+scenario);
        if(scenario!="expire")sale.Decide(scenario!="deny");
    }
    for(int tick=0;sale.Busy&&tick<280;tick++){
        UnityEngine.Time.unscaledTime+=.25f;
        if(tick==2)switch(scenario){
            case "moved":Case("elsewhere","",box);break;
            case "changed":one.StackObjectsCount++;break;
            case "removed":box.Grids[0].ItemsKeyList.Remove(one);break;
            case "ignoreLate":ignoreSet.Add(saleOuter.Id);break;
            case "cancel":UnityEngine.Input.escape=true;break;
            case "raid":Lobby.RaidBlocked=true;break;
            case "lateAdd":box.Grids[0].ItemsKeyList.Add(new Item());break;
        }
        sale.Tick(ctrl,true);
    }
    Lobby.RaidBlocked=UnityEngine.Input.escape=false;
    var expected=scenario switch{
        "direct" or "nested" or "lateAdd" or "secondGrid"=>new[]{one.Id,two.Id},
        "throwFirst" or "rejectFirst" or "changed" or "removed"=>new[]{two.Id},
        "noAck" or "full"=>new[]{one.Id},
        _=>Array.Empty<string>()
    };
    Check(!sale.Busy&&sent.SequenceEqual(expected)&&saleInner.Grids[0].ItemsKeyList.Contains(third),"first layer "+scenario);
}
{
    var reader=new TestReader(typeof(QuoteMock),typeof(QuoteMock.Mode));
    var shot=new CompoundItem{StringTemplateId="composite"};
    Check(reader.Read(shot,out var current)&&current==144736,"current total includes descendants once");
    var one=new Item{StackObjectsCount=3};var skip=new Item();var child=Case("child","",new Item());
    var box=Case("box","",one,child,skip,new Item{QuestItem=true},new Item{CanSellOnRagfair=false});
    var stash=Case("stash","",box);
    var quote=new MarketQuote();
    quote.Begin(box,stash,new(){skip.Id},reader);quote.Tick();
    Check(quote.Label=="散件估值 375 ₽","only eligible direct items");
    Check(box.Grids[0].ItemsKeyList.Count==5,"quote did not sell");
    quote.Begin(box,stash,new(){box.Id},reader);Check(quote.Label=="容器不在售卖范围","blocked parent");
    var bag=Case("bag","",new Item(),new Item(),new Item(),new Item());
    var depot=Case("depot","",bag);
    quote.Begin(bag,depot,new(),reader);
    quote.AdvanceDisplay(false);
    Check(quote.Label=="估算中 3/4","closed menu continues quote");
    quote.AdvanceDisplay(false);
    Check(quote.Label=="散件估值 500 ₽" && quote.Plan==null && bag.Grids[0].ItemsKeyList.Count==4,"detached result is read-only");
    QuoteMock.price=double.NaN;Check(!reader.Read(one,out _),"reject nonfinite");
    QuoteMock.price=0;Check(!reader.Read(one,out _),"reject zero");
    quote.Begin(box,stash,new(),reader);quote.Tick();Check(quote.Label=="部分物品缺价","partial");
    QuoteMock.price=125;QuoteMock.live=false;quote.Begin(shot,stash,new(),reader);
    Check(quote.Label=="等待价格，重新右键","offline");
    QuoteMock.live=true;quote.Begin(box,stash,new(),reader);Lobby.RaidBlocked=true;quote.Tick();
    Check(quote.Label==null,"raid suspend");Lobby.RaidBlocked=false;
}
foreach(var scenario in new[]{"reserve","offline","reject","reserveStack","auto","manual","stack","box","changed","tamper","missing","partial","stale","forbidden","raid","locked","newstack"}){
    var reader=new TestReader(typeof(QuoteMock),typeof(QuoteMock.Mode));
    var gear=new CompoundItem{StringTemplateId="composite",Template=new WeaponTemplate()};
    gear.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="child"}});
        Options.Reserve.Value=scenario is "reserve" or "offline" or "reject" or "reserveStack";
    ReserveClient.requests=0;ReserveClient.online=scenario!="offline";ReserveClient.accept=scenario!="reject";
    Item item=scenario is "reserveStack" or "stack" or "box" or "changed" or "newstack"?new Item{StackObjectsCount=3}:gear;
    var box=Case("box","",item);
    bool inside=scenario=="box";
    var stash=Case("stash","",inside?box:item);
    var ctl=new InventoryController();ctl.Inventory.Stash=stash;
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var sent=new List<string>();
    QuoteMock.price=177;
    ui._ragfair.expected=item==gear?144736:177;
    ui._ragfair.send=id=>{sent.Add(id);(inside?box:stash).Grids[0].ItemsKeyList.Clear();ui._ragfair.callback();};
    var q=new MarketQuote();
    q.Begin(inside?box:item,stash,new(),reader);q.Tick();
    Check(q.Plan!=null,"preview "+scenario);
    if(scenario=="missing")QuoteMock.live=false;
    if(scenario=="changed")QuoteMock.price=5;
    if(scenario=="newstack")item.StackObjectsCount++;
    if(scenario=="partial"){gear.Slots.Add(new Slot{ContainedItem=new Item()});QuoteMock.price=0;}
    if(scenario=="stale")gear.Slots.Add(new Slot{ContainedItem=new Item()});
    if(scenario=="forbidden")item.CanSellOnRagfair=false;
    var sale=new QuickOffer(reader);
    sale.Start(ctl.Inventory,new(),inside?null:item.Id,inside?box:null,scenario is "auto" or "missing" or "partial" or "stale"?null:q.Plan);
    if(inside){Check(sale.Reviewing,"quoted confirmation");sale.Decide(true);}
    for(int k=0;sale.Busy&&k<100;k++){
        UnityEngine.Time.unscaledTime+=.25f;
        if(k==2){
            if(scenario=="tamper")ui._addOfferWindow.Requirements[0].count=125;
            if(scenario=="raid")Lobby.RaidBlocked=true;
            if(scenario=="locked")item.PinLockState=EItemPinLockState.Locked;
        }
        sale.Tick(ctl,true);
    }
    Check(!sale.Busy&&(scenario is "reserve" or "offline" or "reject" or "reserveStack" or "auto" or "manual" or "stack" or "box"?sent.SequenceEqual([item.Id]):sent.Count==0),"flea "+scenario);
    Check(ReserveClient.requests==(scenario is "reserve" or "reject"?1:0),"reserve count "+scenario);
    if(scenario=="reject")Check(sale.Banner.Contains("未确认"),"no retry");
    if(scenario=="reserve")Check(sale.Banner.Contains("已安排回收 1"),"scheduled");
    QuoteMock.live=true;Lobby.RaidBlocked=false;
}
{
    var reusable=new QuickOffer(new TestReader(typeof(QuoteMock),typeof(QuoteMock.Mode)));
    Options.Reserve.Value=true;ReserveClient.online=ReserveClient.accept=true;
    foreach(var scenario in new[]{"delay","refresh","disabled","changed","replaced","stale","forbidden","raid","locked","lateprice","staleValue","emptyValue","slowButton","slowReply","lostAck"}){
        var gear=new CompoundItem{StringTemplateId="composite",Template=new WeaponTemplate()};
        gear.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="child"}});
        var ctl=new InventoryController();
        var stash=ctl.Inventory.Stash=Case("stash","",gear);
        var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
        int calls=0;
        ReserveClient.requests=0;
        ui._ragfair.expected=144736;
        ui._ragfair.send=id=>{
            calls++;stash.Grids[0].ItemsKeyList.Clear();
            if(scenario is not ("lostAck" or "slowReply"))ui._ragfair.callback();
        };
        EFT.UI.Ragfair.AddOfferWindow opened=null;
        ui.setup=w=>{
            opened=w;
            w._addOfferButton.Interactable=false;
            w.onRefresh=()=>{
                if(scenario=="changed")w.Requirements[0].count=125;
                if(scenario=="forbidden")w.result.Succeed=false;
                if(scenario!="disabled"&&scenario!="delay"&&scenario!="slowButton")w._addOfferButton.Interactable=true;
            };
        };
        reusable.Start(ctl.Inventory,new(),gear.Id);
        for(int n=0;n<240&&reusable.Busy;n++){
            UnityEngine.Time.unscaledTime+=.125f;
            if(n==4){
                if(scenario=="stale")ui._ragfair=new(){Pointer=2};
                if(scenario=="replaced")ui._addOfferWindow=new();
                if(scenario=="raid")Lobby.RaidBlocked=true;
                if(scenario=="locked")gear.PinLockState=EItemPinLockState.Locked;
                if(scenario is "lateprice" or "emptyValue")opened.Requirements[0].count=0;
                if(scenario=="staleValue")opened.Requirements[0].count=125;
            }
            if(n==14){
                if(scenario=="delay")opened._addOfferButton.Interactable=true;
                if(scenario is "lateprice" or "staleValue")opened.Requirements[0].count=144736;
            }
            if(n==64&&scenario=="slowButton"){
                Check(opened.activeInHierarchy&&calls==0,"keep open for 8s");
                opened._addOfferButton.Interactable=true;
            }
            if(n==152&&scenario=="slowReply"){
                Check(opened.activeInHierarchy&&calls==1,"await callback for 19s");
                ui._ragfair.callback();
            }
            reusable.Tick(ctl,true);
        }
        Lobby.RaidBlocked=false;
        var success=scenario is "delay" or "refresh" or "lateprice" or "staleValue" or "emptyValue" or "slowButton" or "slowReply";
        Check(!reusable.Busy&&calls==(success||scenario=="lostAck"?1:0),"gray flow "+scenario);
        Check(ReserveClient.requests==(success?1:0),"gray settlement "+scenario);
        Check(opened.refreshes<=1&&opened.moneyUpdates==opened.refreshes,"bounded refresh "+scenario);

        if(scenario=="disabled")Check(reusable.Banner.Contains("等待上架按钮超时"),"diagnostic");
        if(scenario=="replaced")Check(ui._addOfferWindow.activeInHierarchy,"replacement window untouched");
    }
    Options.Reserve.Value=false;
}
foreach(var scenario in new[]{"higher","higherReserve","higherAuto","lower","late","rise","invalid","fraction","slowWindow","filled","slot","delayedSelection"}){
    var reader=new TestReader(typeof(QuoteMock),typeof(QuoteMock.Mode));
    bool isCompositeTest=scenario=="higherReserve"||scenario=="higherAuto";
    var item=Case("composite","");
    item.Template=isCompositeTest?new WeaponTemplate():new ChestRigTemplate();
    if(isCompositeTest){
        item.Grids=[];
        item.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="child"}});
    }
    if(scenario=="slot")item.Slots.Add(new Slot{ContainedItem=new Item()});
    var ctl=new InventoryController();var stash=ctl.Inventory.Stash=Case("stash","",item);
    var quote=new MarketQuote();quote.Begin(item,stash,new(),reader);quote.Tick();
    if(scenario=="slot"){Check(quote.Plan==null&&quote.Label.Contains("插槽"),"slot explanation");continue;}
    Check(quote.Plan!=null&&!quote.Plan.Container&&quote.Plan.Target==item.Id,"body quote "+scenario);
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    Options.Reserve.Value=scenario=="higherReserve";ReserveClient.requests=0;
    ui._ragfair.expected=ReserveClient.expectedPrice=scenario=="lower"?144736:scenario=="fraction"?180001:180000;
    int calls=0;
    ui._ragfair.send=id=>{calls++;stash.Grids[0].ItemsKeyList.Clear();ui._ragfair.callback();};
    ui.setup=w=>{
        w._pricesPanel.Maximum=200000;
        w._pricesPanel.Average=scenario switch{"lower" or "rise"=>120000,"invalid" or "late"=>0,"fraction"=>180000.25f,_=>180000};
        if(scenario=="slowWindow")w.activeInHierarchy=false;
        if(scenario=="delayedSelection")w._selectedItem=new Item();
    };
    var sale=new QuickOffer(reader);sale.Start(ctl.Inventory,new(),item.Id,null,isCompositeTest?null:quote.Plan);
    for(int k=0;sale.Busy&&k<100;k++){
        UnityEngine.Time.unscaledTime+=.25f;
        if(k==2){
            if(scenario is "late" or "rise")ui._addOfferWindow._pricesPanel.Average=180000;
            if(scenario=="slowWindow")ui._addOfferWindow.activeInHierarchy=true;
            if(scenario=="filled")item.Grids[0].ItemsKeyList.Add(new Item());
            if(scenario=="delayedSelection")ui._addOfferWindow._selectedItem=item;
        }
        sale.Tick(ctl,true);
    }
    Check(!sale.Busy&&calls==(scenario is "invalid" or "filled"?0:1),"price safety "+scenario);
    if(scenario=="higherReserve")Check(ReserveClient.requests==1&&sale.Banner.Contains("已安排回收 1"),"settle actual amount");
    Options.Reserve.Value=false;
}
{
    string gunRoot=new string('a',24),part=new string('b',24),extra=new string('c',24);
    var price=new StashFlow.Prices {values=new(){{gunRoot,100},{part,30},{extra,45}},stock=new(){{gunRoot,new[]{part}}}};
    var gun=new CompoundItem{Id=gunRoot,StringTemplateId=gunRoot,Template=new WeaponTemplate()};
    var spare=new Item{Id=extra,StringTemplateId=extra,StackObjectsCount=2};
    gun.Slots.Add(new Slot{ContainedItem=new Item{Id=part,StringTemplateId=part}});
    gun.Slots.Add(new Slot{ContainedItem=spare});
    Check(price.Read(gun,out var value)&&value==190,"preset exclusion and stacked extras");
    spare.StringTemplateId=part;
    Check(price.Read(gun,out value)&&value==160,"exclude only one matching stock part");
    spare.Id=part;
    Check(!price.Read(gun,out value),"duplicate descendant id");
    spare.Id=extra;spare.StringTemplateId=extra;price.values.Remove(extra);
    Check(!price.Read(gun,out value),"missing mod price");
    Check(!StashFlow.Prices.Valid("")&&!StashFlow.Prices.Valid(new string('0',24))&&!StashFlow.Prices.Valid(new string('z',24))&&StashFlow.Prices.Valid(extra),"market ID filter");
    Check(StashFlow.Prices.Fault("Critical MongoId error: incorrect length. Id: \nEFT.UI.Ragfair.RagFair.IsOfferAcceptable")&&!StashFlow.Prices.Fault("Critical MongoId error in quest"),"market fault detection");
}
foreach(var mode in new[]{"fault","noack","invalid","delay"}){
    var first=new Item();var second=new Item();
    if(mode=="invalid")first.Id="invalid";
    var ctl=new InventoryController();ctl.Inventory.Stash=Case("stash","",first,second);
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var sale=new QuickOffer();int sent=0;float last=0;
    ui._ragfair.send=id=>{
        if(sent++>0)Check(UnityEngine.Time.unscaledTime-last>=.5f,"batch delay");
        last=UnityEngine.Time.unscaledTime;
        if(mode=="noack")return;
        ctl.Inventory.Stash.Grids[0].ItemsKeyList.RemoveAll(i=>i.Id==id);
        ui._ragfair.callback();
        if(mode=="fault")MarketState.Blocked=true;
        if(mode=="invalid")Check(id==second.Id,"invalid lot skipped");
    };
    sale.Start(ctl.Inventory,new(),null);
    for(int n=0;sale.Busy&&n<200;n++){UnityEngine.Time.unscaledTime+=.125f;sale.Tick(ctl,true);}
    Check(!sale.Busy&&sent==(mode=="delay"?2:1),"guard "+mode);
    if(mode is "noack" or "fault"){
        sale.Start(ctl.Inventory,new(),second.Id);Check(!sale.Busy,"no resubmit "+mode);
        if(mode=="noack"){
            ui._ragfair.callback();sale.Start(ctl.Inventory,new(),second.Id);
            Check(sale.Busy,"late callback permits fresh manual request");sale.Stop("test");
        }
    }
    MarketState.Blocked=false;
}
foreach(var mode in new[]{"ammo","attachment","quest","invalid","changed","disabled","repeat","missingAck","grayMarket","cooldown","slotDelay","wrongPrice","reserveReject","reserveTimeout"}){
    var reader=new TestReader(typeof(QuoteMock),typeof(QuoteMock.Mode));
    QuoteMock.live=true;QuoteMock.price=27052;
    Options.Reserve.Value=true;ReserveClient.online=ReserveClient.accept=true;
    ReserveClient.expectedPrice=144736;ReserveClient.requests=0;
    CompoundItem WeaponForTest(Item child){
        var g=new CompoundItem{StringTemplateId="composite",Template=new WeaponTemplate()};
        g.Slots.Add(new Slot{ContainedItem=child});return g;
    }
    var round=new Item{Template=new AmmoTemplate(),StringTemplateId="round",CanSellOnRagfair=mode!="ammo",QuestItem=mode=="quest"};
    if(mode=="invalid")round.Id="invalid";
    var mag=new CompoundItem{StringTemplateId="mag",CanSellOnRagfair=mode!="attachment"};
    mag.Slots.Add(new Slot{ContainedItem=round});
    var firstGun=WeaponForTest(mag);
    var secondGun=WeaponForTest(new Item{StringTemplateId="child"});
    var box=Case("box","",firstGun,secondGun);
    var ctl=new InventoryController();ctl.Inventory.Stash=Case("stash","",box);
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var sent=new List<string>();int windows=0;
    ui.setup=w=>{
        windows++;
        if(w._selectedItem!=firstGun)return;
        if(mode=="changed")round.CanSellOnRagfair=false;
        if(mode=="disabled")w._addOfferButton.Interactable=false;
        if(mode=="wrongPrice"){w._addOfferButton.Interactable=false;w.onRefresh=()=>w.Requirements[0].count=125;}
        if(mode=="grayMarket")w._pricesPanel._loader.activeInHierarchy=true;
    };
    ui._ragfair.expected=144736;
    ui._ragfair.send=id=>{
        sent.Add(id);
        if(mode=="missingAck")return;
        ReserveClient.accept=mode!="reserveReject"||id!=firstGun.Id;
        ReserveClient.hold=mode=="reserveTimeout"&&id==firstGun.Id;
        if(mode=="cooldown")ui._ragfair.Available=false;
        if(mode=="slotDelay")ui._ragfair.MyOffersCount=10;
        box.Grids[0].ItemsKeyList.RemoveAll(i=>i.Id==id);
        ui._ragfair.callback();
    };
    var sale=new QuickOffer(reader);
    sale.Start(ctl.Inventory,new(),null,box);sale.Decide(true);
    for(int k=0;sale.Busy&&k<250;k++){
        UnityEngine.Time.unscaledTime+=.125f;
        if(k==30){ui._ragfair.Available=true;ui._ragfair.MyOffersCount=0;}
        UnityEngine.Input.repeat=mode=="repeat"&&k%3==2;
        if(UnityEngine.Input.repeat)sale.Start(ctl.Inventory,new(),null,box);
        sale.Tick(ctl,true);
    }
    UnityEngine.Input.repeat=false;
    string[] expected=mode switch{
        "repeat" or "cooldown" or "slotDelay" or "reserveReject" or "reserveTimeout"=>[firstGun.Id,secondGun.Id],"missingAck"=>[firstGun.Id],_=>[secondGun.Id]};
    Check(!sale.Busy&&sent.SequenceEqual(expected),"mixed box send "+mode);
    if(mode is "reserveReject" or "reserveTimeout"){
        Check(sale.Banner.Contains("回收未确认 1")&&sale.Banner.Contains("已安排回收 1")&&sale.Banner.Contains("已上架 2"),"separate settlement "+mode);
    }
    Check(ReserveClient.requests==(mode=="missingAck"?0:expected.Length),"mixed settlement "+mode);
    Check(windows==(mode is "changed" or "disabled" or "repeat" or "cooldown" or "slotDelay" or "reserveReject" or "reserveTimeout" or "grayMarket" or "wrongPrice"?2:1),"mixed window "+mode);
    Check(firstGun.Slots[0].ContainedItem==mag&&mag.Slots[0].ContainedItem==round,"no strip "+mode);
    Check(box.Grids[0].ItemsKeyList.Contains(firstGun)==(mode is not ("repeat" or "cooldown" or "slotDelay" or "reserveReject" or "reserveTimeout")),"gun retained "+mode);
}
foreach(var mode in new[]{"plain","extra","noPreset","noQuote","swap","two","missingAck"}){
    var gun=new CompoundItem{StringTemplateId="rfb",Template=new WeaponTemplate()};
    gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="stock"}});
    if(mode!="plain"){
        gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="stock"}});
        gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="scope"}});
        gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="scope"}});
    }
    var second=new CompoundItem{StringTemplateId="rfb",Template=new WeaponTemplate()};
    var box=mode=="two"?Case("box","",gun,second):Case("box","",gun);
    var ctl=new InventoryController();ctl.Inventory.Stash=Case("stash","",box);
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var reader=new Prices{values=new(){{"rfb",65928}},stock=new(){{"rfb",["stock"]}}};
    if(mode=="noPreset")reader.stock.Clear();
    var queried=new List<string>();
    ui._ragfair.get=(tpl,cb)=>{queried.Add(tpl);cb(mode=="noQuote"?null:new(){avg=tpl=="scope"?1000:100});};
    ui.setup=w=>{
        w._pricesPanel.Minimum=79260;w._pricesPanel.Maximum=85935;w._pricesPanel.Average=82575;
        if(mode=="swap")gun.Slots.RemoveAt(1);
        ui._ragfair.expected=ReserveClient.expectedPrice=w._selectedItem==second||mode is "plain" or "noQuote" or "noPreset"?82575:84675;
    };
    int calls=0;
    ReserveClient.hold=false;ReserveClient.accept=ReserveClient.online=Options.Reserve.Value=true;ReserveClient.requests=0;
    ui._ragfair.send=id=>{
        calls++;
        ReserveClient.accept=mode!="two"||calls==2;
        box.Grids[0].ItemsKeyList.RemoveAll(i=>i.Id==id);
        if(mode!="missingAck")ui._ragfair.callback();
    };
    var sale=new QuickOffer(reader);sale.Start(ctl.Inventory,new(),null,box);
    Check(queried.Count==0,"no speculative fetch "+mode);
    sale.Decide(true);
    for(int k=0;sale.Busy&&k<310;k++){UnityEngine.Time.unscaledTime+=.125f;sale.Tick(ctl,true);}
    Check(!sale.Busy&&calls==(mode=="two"?2:mode=="swap"?0:1),"native parts "+mode);
    Check(queried.Count==(mode is "plain" or "noPreset"?0:2),"unique queries "+mode);
    Check(ReserveClient.requests==(mode=="missingAck"?0:calls),"native reserve "+mode);
    if(mode=="two")Check(sale.Banner.Contains("回收未确认 1")&&sale.Banner.Contains("已安排回收 1"),"continue after reject");
    Options.Reserve.Value=false;
}
foreach(var mode in new[]{"zero","zeroStack","fees","equal","normal","notAmmo","timeout","noTrader","invalid","unreadable","lost","locked","null","mixed"}){
    var x=new Item{Template=mode=="notAmmo"?new Template():new AmmoTemplate(),StringTemplateId="bullet",StackObjectsCount=mode=="zero"?1:60};
    var y=new Item();var box=mode=="mixed"?Case("box","",x,y):Case("box","",x);
    var ctl=new InventoryController();ctl.Inventory.Stash=Case("stash","",box);
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    int sends=0,trades=0;
    ui._ragfair.get=(tpl,cb)=>{
        if(mode=="timeout")return;
        if(mode=="locked")x.PinLockState=EItemPinLockState.Locked;
        if(mode=="null"){cb(null);return;}
        if(mode=="invalid"){cb(new(){avg=float.NaN});return;}
        if(mode is "fees" or "normal" or "equal" or "unreadable"){cb(new(){avg=125});return;}
        cb(new(){min=0,avg=0,max=0});
    };
    ui.setup=w=>w._taxPrice.text=mode switch{"equal"=>"7 500 ₽","normal"=>"750","unreadable"=>"---",_=>"7,501 ₽"};
    ui._ragfair.send=id=>{sends++;box.Grids[0].ItemsKeyList.RemoveAll(i=>i.Id==id);ui._ragfair.callback();};
    AmmoTrader.trade=mode=="noTrader"?null:(item,cb)=>{
        Check(item==x&&item.Template is AmmoTemplate,"ammo only "+mode);trades++;
        if(mode=="lost")return;
        box.Grids[0].ItemsKeyList.Remove(x);cb(true);
    };
    var sale=new QuickOffer();sale.Start(ctl.Inventory,new(),null,box);sale.Decide(true);
    for(int k=0;sale.Busy&&k<300;k++){UnityEngine.Time.unscaledTime+=.125f;sale.Tick(ctl,true);}
    Check(!sale.Busy&&trades==(mode is "zero" or "zeroStack" or "fees" or "lost" or "mixed"?1:0),"trader count "+mode);
    Check(sends==(mode is "normal" or "equal" or "notAmmo" or "mixed"?1:0),"flea count "+mode);
}
{
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var item=new CompoundItem{Template=new WeaponTemplate(),StringTemplateId=new string('a',24),Id=new string('b',24)};
    var stash=Case("stash","",item);
    var catalog=new Prices{values=new(){{item.StringTemplateId,65928}},stock=new(){{item.StringTemplateId,[]}}};
    var quote=new MarketQuote();
    ui._ragfair.get=(id,cb)=>cb(new(){min=79260,avg=82575,max=85935});
    quote.Begin(item,stash,new(),catalog);quote.AdvanceDisplay(false);
    Check(quote.Label=="跳蚤参考 82,575 ₽"&&quote.Plan==null,"RFB live quote");
    item.Template=new Template();item.StackObjectsCount=2;
    quote.Begin(item,stash,new(),catalog);quote.AdvanceDisplay(false);
    Check(quote.Label=="跳蚤参考 165,150 ₽","live nonweapon quote");
}
foreach(var mode in new[]{"allMissing","recover","timeout","exception","partial"}){
    CompoundItem Make(int j){
        var gun=new CompoundItem{StringTemplateId="rfb",Template=new WeaponTemplate{model="RFB"}};
        if(j<4){
            gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="rail"+j}});
            gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="scope"+j}});
            gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="scope"+j}});
        }
        return gun;
    }
    var batchGuns=Enumerable.Range(0,5).Select(Make).ToArray();
    var box=Case("box","",batchGuns);
    var ctl=new InventoryController();ctl.Inventory.Stash=Case("stash","",box);
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var reader=new Prices{values=new(){{"rfb",65928}},stock=new(){{"rfb",[]}}};
    int requests=0;
    ui._ragfair.get=(tpl,cb)=>{
        requests++;
        if(mode=="timeout")return;
        if(mode=="exception")throw new Exception("test request error");
        if(mode=="partial"&&tpl.StartsWith("rail"))cb(new(){avg=100});
        else cb(null);
    };
    TraderQuotes.lookup=i=>mode=="allMissing"?0:i.StringTemplateId.StartsWith("scope")?500:250;
    ui.setup=w=>{
        w._pricesPanel.Minimum=79260;w._pricesPanel.Maximum=85935;w._pricesPanel.Average=82575;
        ui._ragfair.expected=ReserveClient.expectedPrice=w._selectedItem==batchGuns[4]||mode=="allMissing"?82575:mode=="partial"?86675:87575;
    };
    var sent=new List<string>();
    Options.Reserve.Value=ReserveClient.accept=ReserveClient.online=true;
    ReserveClient.requests=0;
    ui._ragfair.send=id=>{sent.Add(id);box.Grids[0].ItemsKeyList.RemoveAll(i=>i.Id==id);ui._ragfair.callback();};
    var sale=new QuickOffer(reader);sale.Start(ctl.Inventory,new(),null,box);sale.Decide(true);
    for(int k=0;sale.Busy&&k<600;k++){UnityEngine.Time.unscaledTime+=.125f;sale.Tick(ctl,true);}
    Check(!sale.Busy&&requests==8,"query every missing part "+mode);
    Check(sent.SequenceEqual(batchGuns.Select(i=>i.Id)),"continued to fifth "+mode);
    Check(ReserveClient.requests==sent.Count,"reserve count "+mode);
    for(int j=0;j<4;j++){
        var lines=sale.Report.Where(x=>x.Contains(batchGuns[j].Id[^6..])).ToList();
        Check(lines.Count==(mode=="partial"?1:2)&&lines.Any(x=>x.Contains("scope"+j)),"per-gun report "+mode+j);
        Check(lines.All(x=>x.Contains(mode=="allMissing"?"商人也无报价":"× 4")),"fallback report "+mode+j);
    }
    Check(sale.Report.Last().Contains(batchGuns[4].Id[^6..]),"last id "+mode);
    Options.Reserve.Value=false;TraderQuotes.lookup=i=>0;
}
foreach(var mode in new[]{"restrictedPart","invalidPrice","denied","refused","disabled","unknown","noBid","quest","noReply","locked","tradeRejected","loading"}){
    var gun=new CompoundItem{StringTemplateId="rfb",Template=new WeaponTemplate{model="RFB"}};
    gun.Slots.Add(new Slot{ContainedItem=new Item{StringTemplateId="s",CanSellOnRagfair=mode!="restrictedPart",QuestItem=mode=="quest"}});
    var other=new Item();
    var box=Case("box","",gun,other);
    var ctl=new InventoryController();ctl.Inventory.Stash=Case("stash","",box);
    var ui=EFT.UI.ItemUiContext.Instance=new EFT.UI.ItemUiContext();
    var reader=new Prices{values=new(){{"rfb",65928}},stock=new(){{"rfb",["s"]}}};
    ui._ragfair.selectable=i=>i!=gun||mode!="denied";
    ui.setup=w=>{
        if(w._selectedItem!=gun)return;
        if(mode=="locked")gun.PinLockState=EItemPinLockState.Locked;
        if(mode=="invalidPrice")w._pricesPanel.Average=0;
        if(mode=="loading")w._pricesPanel._loader.activeInHierarchy=true;
        if(mode=="disabled")w._addOfferButton.Interactable=false;
        if(mode is "refused" or "tradeRejected" or "unknown" or "noBid")w.result.Succeed=false;
    };
    int merchant=0;var sent=new List<string>();
    Options.Reserve.Value=false;
    AmmoTrader.trade=mode=="noBid"?null:(item,cb)=>{
        Check(item==gun,"only target gun "+mode);merchant++;
        if(mode=="unknown")return;
        if(mode=="tradeRejected"){cb(false);return;}
        box.Grids[0].ItemsKeyList.Remove(gun);cb(true);
    };
    ui._ragfair.send=id=>{
        sent.Add(id);
        if(mode=="noReply")return;
        box.Grids[0].ItemsKeyList.RemoveAll(i=>i.Id==id);ui._ragfair.callback();
    };
    var sale=new QuickOffer(reader);sale.Start(ctl.Inventory,new(),null,box);sale.Decide(true);
    for(int k=0;sale.Busy&&k<340;k++){UnityEngine.Time.unscaledTime+=.125f;sale.Tick(ctl,true);}
    Check(!sale.Busy&&merchant==(mode is "quest" or "locked" or "loading" or "noReply" or "noBid"?0:1),"native merchant "+mode);
    Check(mode=="unknown"?sent.Count==0:sent.SequenceEqual([mode=="noReply"?gun.Id:other.Id]),"no duplicate and continue "+mode);
    if(merchant==1&&mode is not ("unknown" or "tradeRejected"))Check(sale.Report.Any(x=>x.Contains("已卖给商人")),"trader result "+mode);
    AmmoTrader.trade=null;
}
Console.WriteLine(tests+" checks passed");
static class QuoteMock{
    public enum Mode{Trader,Flea}
    public static bool live=true;
    public static double price=125;
    static bool IsReady=>live;
    static bool TryGetCurrentTreeValues(Item item,Mode mode,out double total,out double inner){
        total=144736;inner=54104;return mode==Mode.Flea;
    }
    static bool TryGetCurrentItemValue(Item item,Mode mode,out double value){
        value=item.StringTemplateId=="composite"?90632:item.StringTemplateId=="child"?54104:price*item.StackObjectsCount;return mode==Mode.Flea;
    }
}
