using System;
using System.IO;
using System.Threading.Tasks;
namespace StashFlow;

// One ordered queue per driver. Reads after reopening wait for queued writes.
internal sealed class Exclusions {
    Task tail=Task.CompletedTask;
    Task<string[]> reading;
    internal void Load(string path){
        reading=tail.ContinueWith(_=>File.Exists(path)?File.ReadAllLines(path):Array.Empty<string>(),
            TaskScheduler.Default);
        tail=reading;
    }
    internal bool Loaded(out string[] values){
        values=null;
        if(reading==null)return true;
        if(!reading.IsCompleted)return false;
        values=reading.GetAwaiter().GetResult();reading=null;return true;
    }
    internal void Save(string path,string[] values){
        tail=tail.ContinueWith(_=>{
            var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllLines(temp,values);File.Move(temp,path,true);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        },TaskScheduler.Default);
    }
    internal void Check(){
        if(tail.IsFaulted)throw tail.Exception.GetBaseException();
    }
}
