using System;
using System.IO;
using BepInEx.Configuration;
using StashFlow;
var temp=Directory.CreateTempSubdirectory();
try{
 var path=Path.Combine(temp.FullName,"test.cfg");
 File.WriteAllText(path,"[01 仓库整理]\n快速售卖 = false\n[08 跳蚤市场]\n上架间隔毫秒 = 1500\n[07 钱包与钥匙串]\n钱包 · 售卖空本体 = true\n");
 var cfg=new ConfigFile(path,false);
 Options.Init(cfg);
 if(Options.Quick.Value || Options.DelayMs.Value!=1500 || !Options.SellWallet.Value || Options.SellKeys.Value)throw new Exception("cfg migration");
 var language=cfg.Bind("00 Language · 语言","Language · 语言","Auto");
 Language.Update();
 if(Words.English)throw new Exception("auto CH");
 language.Value="English";Language.Update();
 if(!Words.English)throw new Exception("switch EN");
 Options.DelayMs.Value=800;
 Options.DockScale.Value=125;
 Options.DockOffset.Value=-60;Options.DockY.Value=122;
 cfg=new ConfigFile(path,false);
 Options.Init(cfg);
 if(Options.DockScale.Value!=125||Options.DockOffset.Value!=-60||Options.DockY.Value!=122)throw new Exception("scale reload");
 if(Options.DelayMs.Value!=800||Options.Quick.Value||cfg.Bind("00 Language · 语言","Language · 语言","Auto").Value!="English")throw new Exception("reload");
 cfg.Bind("00 Language · 语言","Language · 语言","Auto").Value="简体中文";Language.Update();
 if(Words.English)throw new Exception("switch ZH");
 Console.WriteLine("F12 migration, Auto, English, reload and Chinese passed.");
}finally{temp.Delete(true);}
namespace StashFlow{internal static class CaseData{public static void Start(string path){}}}
namespace EFT{internal class LocalizationManager{internal static LocalizationManager Instance=new(); public string Culture=>"ch";}}
