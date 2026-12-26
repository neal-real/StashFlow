using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace StashFlow;
internal record Kind(string Group,string Family="",string Specific="",string Model="",string Broad="",string Exact="",string TemplateId=""){
    public string StockKey=>Group=="武器"&&TemplateId!=""?TemplateId:Fine;
    public string Fine=>Specific!=""?Specific:Family!=""?Family:Group;
    public bool Matches(string raw){
        string key=Rules.Key(raw);
        return key!="" && (key==Group||key==Family||key==Specific);
    }
}
internal record Bin(string Id,string Group,bool Manual,string Label,string[] Stock,bool Tagged=false,bool Overflow=false,bool WeaponCase=false);
internal static class Rules {
    internal static float PanelScale(int sw,int sh)=>Math.Min(Math.Clamp(sh/1080f,1f,1.45f),Math.Min((sw-16)/880f,(sh-16)/552f));
    internal static float Handle(float w)=>MathF.Round(w*.145f);
    internal static float Gap(float width)=>Math.Max(3,MathF.Round(width/34));
    internal static (float x,float y) ClampDock(int sw,int sh,float x,float y,float w,float h)
        =>(Math.Clamp(x,4,Math.Max(4,sw-w-4)), Math.Clamp(y,4,Math.Max(4,sh-h-4)));
    internal static (float x,float y,float w,float h) Dock(int sw,int sh,float center,float bottom,float width,int offset=0,int percent=100,int count=6,int yOffset=0){
        float nominal=Math.Clamp(sh*.1f,138,162);
        float w=Math.Clamp(MathF.Round(nominal*Math.Clamp(percent,80,160)/100f),120,Math.Max(120,sw-8));
        w=Math.Min(w,MathF.Floor((sh-10f)/(.15f+.37f*count)));
        float row=MathF.Round(w*.36f);
        float head=Handle(w);
        float right=center+Math.Clamp(width,0,160)/2f;
        float h=head+row*count;
        if(bottom<h+4){right=center-Math.Clamp(width,0,160)/2f-8;bottom=h+4;}
        var origin=ClampDock(sw,sh,right-w,bottom-h,w,h);
        var pos=ClampDock(sw,sh,origin.x+offset,origin.y+yOffset,w,h);
        return (pos.x,pos.y,w,h);
    }
    internal static bool Earlier(int x,int y,int ox,int oy)=>x>=0&&y>=0&&(y<oy||y==oy&&x<ox);
    internal static bool Source(int mode,bool left,bool inside)=>mode switch{
        1 or 14=>left,2=>!left&&!inside,4=>!inside,_=>false
    };
    internal static string Key(string raw){
        string s=(raw??"").Trim().ToLowerInvariant().Replace("×","x").Replace("х","x").Replace("＊","x").Replace("*","x").Replace(" ","").Replace("毫米","").Replace("。",".").Replace("ｘ","x");
        s=Regex.Replace(s,@"(?<=\d)mm","");
        s=Regex.Replace(s,@"^(762|556|545|792|127|366)(?=x|$)", m=>m.Value switch{
            "762"=>"7.62","556"=>"5.56","545"=>"5.45","792"=>"7.92","127"=>"12.7","366"=>".366",_=>m.Value});
        if(s.EndsWith("箱子"))s=s[..^2];
        else if(s.EndsWith("箱"))s=s[..^1];
        return s switch{
            "money"=>"货币",
            "injectors"=>"针剂",
            "keys"=>"钥匙",
            "keycards"=>"门卡",
            "mags"=>"弹匣",
            "dogtags"=>"身份牌",
            "ammopacks"=>"盒装弹药",
            "otherammo"=>"其他弹",
            "firstaid"=>"急救",
            "drugs"=>"药剂",
            "mechkeys"=>"机械钥匙",
            "electronics"=>"电子",
            "tools"=>"工具",
            "building"=>"建材",
            "valuables"=>"贵重品",
            "household"=>"日用",
            "medsupplies"=>"医疗材料",
            "energy"=>"能源",
            "intel"=>"情报",
            "materials"=>"其他材料",
            "手雷" or "手榴弹" or "投掷物" or "grenade" or "grenades" or "grenadecase"=>"手雷",
            "海报" or "海报筒" or "海报桶" or "海报管" or "poster" or "posters" or "postertube" or "postercase"=>"海报",
            "子弹" or "弹药" or "ammo"=>"弹药",
            "食品" or "食饮" or "口粮" or "食物饮品" or "provisions"=>"食品",
            "吃" or "吃的" or "食物" or "food"=>"食物",
            "喝" or "喝的" or "饮品" or "水" or "饮料" or "drink"=>"饮料",
            "药" or "药品" or "医药" or "医疗" or "meds"=>"医疗",
            "垃圾" or "杂物" or "材料" or "junk"=>"杂物",
            "枪" or "枪械" or "weapon" or "weapons"=>"武器",
            "武器配件" or "枪械配件" or "枪配件" or "配件" or "mods" or "attachments"=>"配件",
            "帽" or "帽子" or "头戴" or "帽类" or "hat" or "hats" or "cap" or "caps"=>"帽子",
            "刀" or "刀具" or "近战" or "近战武器" or "撬棍" or "冷兵器" or "melee" or "knives"=>"冷兵器",
            "战术胸挂" or "战术背心" or "胸挂" or "rig" or "rigs"=>"胸挂",
            "甲挂" or "甲胸挂" or "防弹背心胸挂" or "带插板胸挂" or "装甲胸挂" or "防弹胸挂" or "带甲胸挂" or "带防弹插片的胸挂" or "插板胸挂" or "重型胸挂" or "armoredrig"=>"装甲胸挂",
            "防弹插片" or "插片" or "护甲板" or "防弹板" or "plates"=>"插板",
            "头盔" or "helmet" or "helmets"=>"头盔",
            "pistol" or "pistols"=>"手枪","防弹插板"=>"插板","头戴耳机"=>"耳机",
            "狗牌包"=>"身份牌","保温"=>"食品",
            "甲胄" or "防弹衣"=>"护甲","马甲" or "战术胸挂"=>"胸挂",
            "书本" or "地图" or "资料"=>"情报","电子元件" or "电子产品"=>"电子","贵重" or "贵重物品"=>"贵重品",
            "空钥匙串" or "钥匙收纳器"=>"钥匙串","钱" or "钱包" or "现金"=>"货币","钥匙卡"=>"门卡","狗牌"=>"身份牌",
            "762"=>"7.62","556"=>"5.56","545"=>"5.45","338"=>".338",
            _=>Regex.Replace(s,@"^(7\.62x54|7\.62x51|7\.62x39|5\.56x45|5\.45x39|9x19)r$","$1")
        };
    }
    internal static Kind Ammo(string raw){
        var c=Key(raw).Replace("caliber","").Replace("_",".");
        c=Key(c);
        var m=Regex.Match(c,@"^(\d+(?:\.\d+)?)x(\d+(?:\.\d+)?)");
        if(m.Success){
            var f=m.Groups[1].Value;string exact=m.Value;
            if(exact=="8.6x70" || exact=="86x70")f=".338";
            if(exact=="7.92x57")f="7.92";
            return new("弹药",f,exact);
        }
        return new("弹药",c.Length is >0 and <=10 ?c:"其他弹");
    }
    static string[] Targets(string group,int count,List<Kind> items){
        if(group=="食品")return Enumerable.Range(0,count).Select(i=>count==1?"食品":i%2==0?"食物":"饮料").ToArray();
        if(count==1 || (group=="弹药"&&count<=2))return Enumerable.Repeat(group,count).ToArray();
        var buckets=items.GroupBy(k=>k.Family==""?group:k.Family)
            .OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key,StringComparer.Ordinal).ToList();
        if(buckets.Count==0)return Enumerable.Repeat(group,count).ToArray();
        var labels=buckets.Select(g=>g.Key).ToList();
        if(labels.Count>count)labels=labels.Take(count-1).Append(group).ToList();
        else if(group=="弹药"){
            foreach(var g in buckets.OrderByDescending(g=>g.Key=="7.62")){
                var subs=g.Select(k=>k.Fine).Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToList();
                if(subs.Count>1 && labels.Count+subs.Count-1<=count){
                    int i=labels.IndexOf(g.Key);labels.RemoveAt(i);labels.InsertRange(i,subs);
                }
            }
        }
        while(labels.Count<count){
            string extra=labels.Distinct().OrderByDescending(t=>items.Count(k=>k.Matches(t))/(float)(1+labels.Count(x=>x==t))).First();
            labels.Add(extra);
        }
        return labels.ToArray();
    }
    internal static Dictionary<string,string> Assign(List<Bin> boxes,List<Kind> stock,bool reset){
        var plan=boxes.ToDictionary(b=>b.Id,b=>b.Label);
        foreach(var g in boxes.Where(b=>!b.Manual && !b.Tagged && b.Group!="").GroupBy(b=>b.Group)){
            var bins=g.OrderBy(b=>b.Id,StringComparer.Ordinal).ToList();
            var kinds=stock.Where(k=>k.Group==g.Key).ToList();
            var labels=Targets(g.Key,bins.Count,kinds).ToList();
            if(!reset){
                foreach(var b in bins.Where(b=>b.Label!="").ToArray()){
                    bins.Remove(b);
                    int i=labels.FindIndex(l=>l==Key(b.Label));
                    if(i>=0)labels.RemoveAt(i);
                }
            }
            if(bins.Count==0)continue;
            foreach(string label in labels.OrderByDescending(l=>bins.Max(b=>b.Stock.Count(x=>x==l))).ToArray()){
                if(bins.Count==0)break;
                var bin=bins.OrderByDescending(b=>b.Stock.Count(x=>x==label)).ThenByDescending(b=>Key(b.Label)==label).First();
                plan[bin.Id]=label;bins.Remove(bin);
            }
        }
        return plan;
    }
    internal static string Summary(IEnumerable<Kind> contents){
        var categories=contents.Select(k=>k.Group switch{
            "武器"=>"枪","配件"=>"枪配件","其他" or ""=>"杂物",_=>k.Group
        }).Distinct().OrderBy(s=>s=="枪"?0:s=="枪配件"?1:2).ThenBy(s=>s,StringComparer.Ordinal).ToArray();
        return categories.Length>2?"杂物":string.Join("+",categories);
    }
    // Only reset labels in the vocabulary emitted by the automatic planner.
    internal static bool AutomaticLabel(string group,string label)=>label==group||group switch{
        "食品"=>label is "食物" or "饮料",
        "杂物"=>label is "电子" or "工具" or "建材" or "贵重品" or "日用" or "医疗材料" or "能源" or "情报" or "其他材料",
        "医疗"=>label is "针剂" or "急救" or "药剂",
        "钥匙"=>label is "门卡" or "机械钥匙",
        "弹药"=>label is "盒装弹药" or "其他弹"||Regex.IsMatch(label,@"^\d*\.?\d+(x\d+(\.\d+)?)?$"),
        _=>false
    };
    internal static bool Outer(string id)=>id is "59fb042886f7746c5005a7b2" or "5c0a840b86f7742ffa4f2482";
    internal static bool WeaponCase(string id)=>id is "5b6d9ce188a4501afc1b2b25" or "59fb023c86f7746d0d4b423c";
    internal static bool Common(string id,string parent)=>Outer(id)||parent=="5795f317245977243854e041"||
        WeaponCase(id)||id=="5c0a794586f77461c458f892";
    internal static bool ActiveCase(string group,bool locked)=>!locked&&group!="";
    static string ModelKey(string name)=>(name??"").Trim().ToLowerInvariant().Replace(" ","").Replace("-","").Replace("‑","").Replace("–","");
    internal static Kind EquipmentKind(string type,string raw="",string model="",string id=""){
        var code=Ammo(raw);
        string family=string.Equals(type,"pistol",StringComparison.OrdinalIgnoreCase)?"手枪":"";
        return new("武器",family,"",ModelKey(model),code.Family=="其他弹"?"":code.Family,code.Specific,id??"");
    }
    static int EquipmentRank(Kind item,string label,string key){
        if(key=="")return 100;
        if(item.Exact==key)return -5;
        if(item.Broad==key)return -4;
        if(item.Model!=""&&ModelKey(label)==item.Model&&!Regex.IsMatch(key,@"^\d*\.\d+(x\d+)?$"))return -6;
        return key==item.Family?1:key==item.Group?3:100;
    }
    internal static bool SpareAccepts(Kind k,string label,Kind first){
        if(k.Group is "" or "其他"||k.Fine is "其他弹")return false;
        if(!string.IsNullOrWhiteSpace(label)&&!k.Matches(label))return false;
        if(first==null)return true;
        if(first.Group!=k.Group||first.Fine!=k.Fine)return false;
        if(k.Group!="武器")return true;
        return k.Exact!=""?k.Exact==first.Exact:k.TemplateId!=""&&k.TemplateId==first.TemplateId;
    }
    internal static string[] Existing(IEnumerable<Kind> contents){
        var kinds=contents.Distinct().ToArray();
        if(kinds.Length==0||kinds.Select(k=>k.Group).Distinct().Count()!=1||
            kinds.Any(k=>k.Group is "" or "其他"||k.Fine is "其他弹"))return Array.Empty<string>();
        return kinds.Select(k=>k.StockKey).Distinct().OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    }
    internal static int Rank(Kind kind,Bin box,string label){
        var k=Key(label);
        if(box.Overflow&&!box.Manual&&box.Tagged&&k=="杂物")return 90;
        if(kind.Group is "" or "其他"||kind.Fine is "其他弹")return 100;
        if(!box.Manual&&!box.Tagged&&box.Group=="插板")
            return kind.Family=="插板"&&k is "" or "插板"?-2:100;
        if(!box.Manual&&!box.Tagged&&box.Group=="杂物"&&kind.Group=="杂物"){
            if(k!=""&&k==kind.Family)return -4;
            if(k is "" or "杂物")return -3;
            if(AutomaticLabel("杂物",k))return -2;
        }
        if(box.WeaponCase&&kind.Group=="弹药")return 100;
        if(kind.Group=="武器"&&(box.Tagged||box.Manual)){
            if(box.Manual&&(box.Group!=kind.Group||!box.Stock.Contains(kind.StockKey)))return 100;
            return box.Manual&&string.IsNullOrWhiteSpace(label)?2:EquipmentRank(kind,label,k);
        }
        if(box.Tagged){
            if(!kind.Matches(label))return 100;
            return k==kind.Specific?0:k==kind.Family?1:3;
        }
        if(box.Group is "手雷" or "海报"){
            if(kind.Group!=box.Group||k!=""&&!kind.Matches(label))return 100;
            return !box.Manual?-1:box.Stock.Contains(kind.Fine)?2:100;
        }
        if(!box.Manual&&box.Group is "身份牌" or "手枪" or "货币"){
            return kind.Matches(box.Group)&&(k==""||kind.Matches(label))?-1:100;
        }
        if(box.Manual){
            if(kind.Group!=box.Group||!box.Stock.Contains(kind.Fine))return 100;
            if(string.IsNullOrWhiteSpace(label))return 2;
        }
        if(!kind.Matches(k))return 100;
        return (box.Manual?0:4)+(k==kind.Specific?0:k==kind.Family?1:2);
    }
}

// Entries are indexed by their initial positions in row-major order.
// A single extra empty footprint at index Count breaks each permutation cycle.
internal static class LooseOrder {
    internal static List<(int item,int from,int to)> Steps(string[] keys){
        int n=keys.Length;
        var steps=new List<(int,int,int)>();
        int[] want=Enumerable.Range(0,n).OrderBy(i=>keys[i],StringComparer.Ordinal).ToArray();
        var pos=Enumerable.Range(0,n).ToArray();
        for(int start=0;start<n;start++){
            if(pos[want[start]]==start)continue;
            steps.Add((start,start,n));
            pos[start]=n;
            int hole=start;
            while(hole!=n){
                int id=want[hole],src=pos[id];
                steps.Add((id,src,hole));pos[id]=hole;hole=src;
            }
        }
        return steps;
    }
}
