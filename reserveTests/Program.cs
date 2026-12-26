using StashFlow.Reserve;
using StashFlow;
using SPTarkov.Server.Core.Models.Eft.Ragfair;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using System.Text.Json;
string id="aaaaaaaaaaaaaaaaaaaaaaaa",tpl="bbbbbbbbbbbbbbbbbbbbbbbb";
var q=new Claim{ItemId=id,Template=tpl,Price=144736};
RagfairOffer Fresh(){
    var o=Activator.CreateInstance<RagfairOffer>();
    var item=Activator.CreateInstance<Item>();
    item.Id=id;item.Template=tpl;
    var req=Activator.CreateInstance<OfferRequirement>();
    req.TemplateId="5449016a4bdc2d6f028b456f";req.Count=q.Price;
    o.Items=[item];o.Root=item.Id;o.Quantity=1;o.Requirements=new[]{req};o.StartTime=98;o.EndTime=200;o.SellInOnePiece=false;
    return o;
}
foreach(var mode in new[]{"normal","wrong","late","expired","locked","quantity","category","pending","id","bundle","other","missing"}){
    var o=Fresh();
    switch(mode){
        case "wrong":o.Requirements.First().Count=100;break;
        case "late":o.StartTime=12;break;
        case "expired":o.EndTime=100;break;
        case "locked":o.Locked=true;break;
        case "quantity":o.Quantity=2;break;
        case "pending":o.SellResults=[new SellResult{Amount=1,SellTime=99}];break;
        case "id":o.Root=tpl;break;
        case "bundle":o.SellInOnePiece=true;break;
        case "other":o.Requirements.First().TemplateId=tpl;break;
        case "missing":o.Items.Clear();break;
    }
    if(ReserveRouter.Schedule(o,q,100,x=>mode!="category")!=(mode=="normal"))throw new Exception(mode);
    if(mode=="normal"&&(o.SellResults.Single().Amount!=1||o.SellResults.Single().SellTime!=101||ReserveRouter.Schedule(o,q,100,x=>true)))throw new Exception("duplicate");
}
if(!await ReserveClient.Request(null)||!await ReserveClient.Request(new(id,tpl,1,144736)))throw new Exception("transport");
Console.WriteLine("reserve checks passed");
namespace StashFlow{internal record Appraisal(string Id,string Template,int Count,int Unit);}
namespace SPTushonka.Common.Http{
    public static class RequestHandler{
        public static Task<string> PostJsonAsync(string url,string data){
            var q=JsonSerializer.Deserialize<Claim>(data);
            if(url!="/stashflow/reserve/v1"||!q.Probe&&q.Price!=144736)throw new Exception();
            return Task.FromResult(q.Probe?"{\"sf16\":\"ready\"}":"{\"sf16\":\"scheduled\"}");
        }
    }
}
