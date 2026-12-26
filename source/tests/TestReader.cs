using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT.InventoryLogic;
using Il2CppInterop.Runtime;
namespace StashFlow;

// Optional dependency. Never load another DLL from disk or parse localized tooltip strings.
internal sealed class TestReader : IPriceReader {
    const BindingFlags Static=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    readonly MethodInfo ready,tree,single;
    readonly object mode;
    public TestReader(Type cache,Type modes){
        mode=Enum.Parse(modes,"Flea");
        var number=typeof(double).MakeByRefType();
        MethodInfo Bind(string name,params Type[] args){
            var m=cache.GetMethod(name,Static,null,args,null);
            if(m?.ReturnType!=typeof(bool))throw new MissingMethodException(cache.FullName,name);
            return m;
        }
        ready=Bind("get_IsReady");
        tree=Bind("TryGetCurrentTreeValues",typeof(Item),modes,number,number);
        single=Bind("TryGetCurrentItemValue",typeof(Item),modes,number);
    }
    public bool Ready=>(bool)ready.Invoke(null,null);
    public bool Read(Item item,out double amount){
        amount=0;
        if(item==null||!Ready)return false;
        bool composite=item.TryCast<CompoundItem>()!=null;
        object[] args=composite?[item,mode,0d,0d]:[item,mode,0d];
        if(!(bool)(composite?tree:single).Invoke(null,args))return false;
        var v=(double)args[2]; // total already contains descendants, never add args[3]
        if(!double.IsFinite(v)||v<=0||v>int.MaxValue)return false;
        // The tree cache can omit unpriced children. Validate independently, never add to v.
        if(composite&&item.Template?.TryCast<WeaponTemplate>()!=null){
            double sum=0;
            var nodes=ItemExtensions.GetAllItems(item).GetEnumerator();
            try{
                while(nodes.MoveNext()){
                    object[] part={nodes.Current,mode,0d};
                    if(!(bool)single.Invoke(null,part)||!double.IsFinite((double)part[2])||(double)part[2]<=0)return false;
                    sum+=(double)part[2];
                }
            }finally{nodes.Dispose();}
            if(Math.Abs(sum-v)>.01)return false;
        }
        amount=v;return true;
    }
}
