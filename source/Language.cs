using System;
using BepInEx.Configuration;
namespace StashFlow;
internal static class Language {
    static ConfigEntry<string> lang;
    static long nextCheck;
    internal static void Init(ConfigFile cfg){
        nextCheck=0;
        lang=cfg.Bind("00 Language · 语言","Language · 语言","Auto",
            new ConfigDescription("Auto follows the game language. UI updates when F12 closes. / 自动跟随游戏语言，关闭 F12 后查看。",
                new AcceptableValueList<string>("Auto","简体中文","English")));
        lang.SettingChanged+=(_,_)=>nextCheck=0;
    }
    internal static void Update(){
        long now=Environment.TickCount64;
        if(lang==null||now<nextCheck)return;
        nextCheck=now+1000;
        string culture=null;
        if(lang.Value=="Auto"){
            try{culture=EFT.LocalizationManager.Instance.Culture.ToString();}catch{}
            if(string.IsNullOrWhiteSpace(culture))culture=System.Globalization.CultureInfo.CurrentUICulture.Name;
        }
        Words.English=Words.IsEnglish(lang.Value,culture);
    }
}
