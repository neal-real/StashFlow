using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Helpers.Profile;
using SPTarkov.Server.Core.Helpers.Items;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Utils;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
namespace StashFlow.Reserve;
public record Metadata : IModMetadata {
    public string ModGuid {get;init;}="local.stashflow.reserve";
    public string Name {get;init;}="StashFlow Reserve";
    public string Author {get;init;}="StashFlow";
    public List<string> Contributors {get;init;}
    public SemanticVersioning.Version Version {get;init;}=new("0.1.26",false);
    public SemanticVersioning.Range SptVersion {get;init;}=new("~5.0.0",false);
    public bool HasPrepatcher {get;init;}
    public List<string> Incompatibilities {get;init;}=[];
    public Dictionary<string,SemanticVersioning.Range> ModDependencies {get;init;}
    public string Url {get;init;}
    public string License {get;init;}="MIT";
}
public class Claim:IRequestData {
    public string ItemId {get;set;}
    public string Template {get;set;}
    public int Price {get;set;}
    public bool Probe {get;set;}
}
[Injectable]
public class ReserveRouter : StaticRouter {
    public ReserveRouter(JsonUtil json,ProfileHelper profiles,ItemHelper items,TimeUtil clock,SPTarkov.Server.Core.Services.Ragfair.RagfairPriceService prices,PresetHelper presets):base(json,new RouteAction[]{
        new RouteAction<Claim>("/stashflow/prices/v1",(_,q,session,_,_)=>{
            try{
                var values=prices.GetAllFleaPrices().Where(x=>double.IsFinite(x.Value)&&x.Value>0&&x.Value<int.MaxValue)
                    .ToDictionary(x=>x.Key.ToString(),x=>x.Value);
                var stock=new Dictionary<string,string[]>();
                foreach(var preset in presets.GetDefaultWeaponPresets().Values){
                    var root=preset.Items?.FirstOrDefault(x=>x.Id==preset.Parent);
                    if(root==null)continue;
                    stock[root.Template.ToString()]=preset.Items.Where(x=>x.Id!=root.Id).Select(x=>x.Template.ToString()).ToArray();
                }
                return ValueTask.FromResult(System.Text.Json.JsonSerializer.Serialize(new{values,stock}));
            }catch(Exception ex){
                Console.WriteLine("[StashFlow] price snapshot failed "+ex.Message);
                return ValueTask.FromResult("{}");
            }
        }),
        new RouteAction<Claim>("/stashflow/reserve/v1",(_,q,session,_,_)=>{
            string result="rejected",reason="invalid request";
            try{
                if(q?.Probe==true)result="ready";
                else if(q!=null&&q.Price>0&&q.ItemId?.Length==24&&q.Template?.Length==24){
                    var pmc=profiles.GetPmcProfile(session);
                    var offer=pmc.RagfairInfo.Offers.SingleOrDefault(x=>x.Root.ToString()==q.ItemId);
                    if(offer==null)reason="offer not found";
                    else if(pmc.Inventory.Items.Any(x=>x.Id.ToString()==q.ItemId))reason="still in inventory";
                    else if(Schedule(offer,q,clock.GetTimeStamp(),x=>items.IsOfBaseclass(x.Template,BaseClasses.WEAPON),s=>reason=s))result="scheduled";
                }
            }catch(Exception ex){Console.WriteLine("[StashFlow] "+ex.Message);}
            if(result=="rejected")Console.WriteLine($"[StashFlow] reserve rejected id={q?.ItemId} price={q?.Price} reason={reason}");
            return ValueTask.FromResult("{\"sf16\":\""+result+"\"}");
        })
    }){}
    internal static bool Schedule(RagfairOffer o,Claim q,long now,Func<SPTarkov.Server.Core.Models.Eft.Common.Tables.Item,bool> eligible,Action<string> reject=null){
        bool Fail(string why){reject?.Invoke(why);return false;}
        if(q.Price<=0||o.Root.ToString()!=q.ItemId||o.Quantity!=1||o.SellInOnePiece!=false||
           o.Locked==true||o.StartTime is not long start||start>now||start<now-60||!(o.EndTime>now+5))return Fail("invalid timing, quantity or lock");
        var root=o.Items.FirstOrDefault();
        var req=o.Requirements.ToArray();
        if(root==null||root.Id!=o.Root||root.Template.ToString()!=q.Template||!eligible(root)||
            (root.Upd?.StackObjectsCount??1)!=1||req.Length!=1||req[0].TemplateId.ToString()!="5449016a4bdc2d6f028b456f"||
            req[0].Count!=q.Price)return Fail("weapon, currency or price mismatch");
        // Native SPT owns the sale, tax, inventory and payment. Never append a second payout.
        if(o.SellResults?.Any(x=>x.SellTime<=now+1)==true)return Fail("sale already pending");
        o.SellResults=[new SellResult{Amount=1,SellTime=now+1}];
        return true;
    }
}
