using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
namespace StashFlow;
internal static class CaseData{
    internal static bool PosterContainer(string name)=>name!=null&&name.Contains("poster",StringComparison.OrdinalIgnoreCase)&&
        new[]{"tube","case","container","storage","cylinder"}.Any(x=>name.Contains(x,StringComparison.OrdinalIgnoreCase));
    static string Norm(string n)=>Regex.Replace(n.ToLowerInvariant(),"[^a-z0-9]","");
    static string root;
    internal static void Start(string folder){
        root=folder;
        Task.Run(new Action(LoadNames));
    }
    static void LoadNames(){
        try{
            foreach(string dir in new[]{"SPT_Runtime/SPT_Data/database","SPT_Data/database","SPT_Data/Server/database","SPT_Runtime/SPT_Data/Server/database"}){
                var path=Path.Combine(root,dir,"locales/global/en.json");
                if(!File.Exists(path))continue;
                var posters=new HashSet<string>();
                var wifi=new HashSet<string>();
                ReadNames(path,posters,wifi);
                Items.Posters=posters;
                Items.Wifi=wifi;
                break;
            }
        }catch(Exception e){Console.WriteLine("[StashFlow] Locale fallback: "+e.Message);}
    }
    internal static void ReadNames(string path,HashSet<string> posters,HashSet<string> wifi){
        using var en=JsonDocument.Parse(File.ReadAllText(path));
        foreach(var kv in en.RootElement.EnumerateObject()){
            if(kv.Name.Length!=29||!kv.Name.EndsWith(" Name")||kv.Value.ValueKind!=JsonValueKind.String)continue;
            string title=kv.Value.GetString();
            var key=Norm(title);
            if(key.Contains("wifi")&&key.Contains("camera"))wifi.Add(kv.Name[..24]);
            if(Regex.IsMatch(title,@"\bposters?\b",RegexOptions.IgnoreCase)&&!PosterContainer(title))posters.Add(kv.Name[..24]);
        }
    }
}
