using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
namespace StashFlow;
internal static class ReserveClient {
    static Func<string,string,Task<string>> post;
    internal static Task<string> Post(string url,string data){
            if(post==null){
                var handler=AppDomain.CurrentDomain.GetAssemblies().Select(x=>x.GetType("SPTushonka.Common.Http.RequestHandler")).First(x=>x!=null);
                post=handler.GetMethod("PostJsonAsync",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,null,[typeof(string),typeof(string)],null)
                    .CreateDelegate<Func<string,string,Task<string>>>();
            }
            return post(url,data);
    }
    internal static async Task<bool> Request(Appraisal row){
        try{
            static bool Valid(string id)=>id?.Length==24&&id.All(Uri.IsHexDigit);
            if(row!=null&&(!Valid(row.Id)||!Valid(row.Template)||row.Count!=1))return false;
            string payload=row==null?"{\"Probe\":true}":$"{{\"ItemId\":\"{row.Id}\",\"Template\":\"{row.Template}\",\"Price\":{row.Unit}}}";
            var answer=await Post("/stashflow/reserve/v1",payload).ConfigureAwait(false);
            return answer?.Trim()==(row==null?"{\"sf16\":\"ready\"}":"{\"sf16\":\"scheduled\"}");
        }catch{return false;}
    }
}
