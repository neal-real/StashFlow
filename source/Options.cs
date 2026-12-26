using System;
using BepInEx.Configuration;
using System.Reflection;
namespace StashFlow;

internal static class Options {
    internal static ConfigEntry<bool> MoveWallet,MoveKeys,SellWallet,SellKeys,Reserve,Quick,Enabled,Button,Menu,Pack,Rig,Pocket,Special,Nested,Merge;
    internal static ConfigEntry<int> DockOffset,DockY,DockScale;
    internal static ConfigEntry<int> DelayMs,PriceMinutes;
    internal static ConfigEntry<bool> RefreshPrices;
    internal static ConfigEntry<string> Operation;
    internal static readonly string[] Choices={"Select · 待选","Move to stash and sort into cases · 角色入库","Sort loose stash items · 仓库散件","Reset case tags · 重设标签","Organize all · 大整理","Move to stash without sorting · 仅入库"};
    static object manager;
    static PropertyInfo shown;
    static bool checkedManager;
    public static int Revision;
    static ConfigEntry<T> Bind<T>(ConfigFile cfg,string section,string key,string caption,T initial,ConfigDescription desc){
        var old=cfg.Bind(section,key,initial,desc);
        var prior=old.Value;
        cfg.Remove(old.Definition);
        string group=section switch{
            "00 总开关"=>"00 General · 总开关",
            "01 仓库整理"=>"01 Stash · 仓库整理",
            "02 角色入库范围"=>"02 Gear · 角色入库范围",
            "03 整理规则"=>"03 Sorting · 整理规则",
            "07 钱包与钥匙串"=>"07 Wallets and keys · 钱包与钥匙串",
            _=>"08 Flea · 跳蚤市场"
        };
        var current=cfg.Bind(group,caption+" · "+key,initial,desc);
        if(!Equals(prior,initial))current.Value=prior;
        return current;
    }
    internal static void Init(ConfigFile cfg){
        bool autoSave=cfg.SaveOnConfigSet;
        cfg.SaveOnConfigSet=false;
        try{
        Language.Init(cfg);
        DockScale=cfg.Bind("01 Stash · 仓库整理","Button scale (%) · 按钮组缩放",100,
            new ConfigDescription("Scale the whole button column including fonts and spacing. / 同步调整整列按钮的宽高、字号和间距。",
                new AcceptableValueRange<int>(80,160)));
        DockOffset=cfg.Bind("01 Stash · 仓库整理","Button offset · 按钮水平偏移",0,
            new ConfigDescription("Pixels. Negative moves left, positive moves right. / 单位为像素，负数左移，正数右移。",
                new AcceptableValueRange<int>(-8192,8192)));
        DockY=cfg.Bind("01 Stash · 仓库整理","Vertical offset · 按钮垂直偏移",0,
            new ConfigDescription("Drag the gold bar or adjust pixels. Negative moves up, positive moves down. / 拖动金色横条或设置像素偏移，负数向上，正数向下。",
                new AcceptableValueRange<int>(-8192,8192)));
        const string main="01 仓库整理",sources="02 角色入库范围",rules="03 整理规则";
        var legacy=cfg.Bind(main,"启用插件",true,"迁移旧设置");
        Enabled=Bind(cfg,"00 总开关","StashFlow 总开关","Master switch",legacy.Value,new ConfigDescription("Turn off sorting, sales and exclusions. Sent offers cannot be undone. / 关闭所有整理、售卖和排除。已发出的交易无法撤回。"));
        cfg.Remove(legacy.Definition);
        Operation=Bind(cfg,main,"选择预览","Preview action",Choices[0],new ConfigDescription("Select on the gear screen, then close F12. Confirm the preview to proceed. / 先进入角色装备页，选择一个操作并关闭 F12。预览后仍需确认。",new AcceptableValueList<string>(Choices)));
        Operation.Value=Choices[0];
        Button=Bind(cfg,main,"显示仓库按钮","Stash buttons",true,new ConfigDescription("Show the six buttons above the stash pin. / 在仓库图钉上方显示整理与散件售卖按钮。"));
        Menu=Bind(cfg,main,"显示右键排除","Context menu",true,new ConfigDescription("Show the exclusion toggle beside the item menu. / 在物品右键菜单旁显示不参与整理或恢复整理。"));
        Reserve=Bind(cfg,main,"整枪跳蚤保底回收","Gun buyback",true,new ConfigDescription("Requires StashFlow Reserve. Arranges sales of newly listed guns at the plugin estimate. Fees apply. Payment by mail. / 需要 StashFlow Reserve 服务端。仅本插件新上架的整枪，按当前跳蚤估值安排成交，正常收取手续费，邮件收款。关闭后按市场概率成交。"));
        DelayMs=Bind(cfg,"08 跳蚤市场","上架间隔毫秒","Listing delay (ms)",500,new ConfigDescription("Minimum delay between listings. / 上一件结束到下一件的最短间隔。",new AcceptableValueRange<int>(250,5000)));
        PriceMinutes=Bind(cfg,"08 跳蚤市场","价格刷新分钟","Price cache (min)",15,new ConfigDescription("Price cache lifetime. Prices load only for checks and sales. / 仅手动估值或售卖时按需加载，分钟数为参考价缓存期限。",new AcceptableValueRange<int>(1,120)));
        RefreshPrices=Bind(cfg,"08 跳蚤市场","立即刷新价格","Refresh prices",false,new ConfigDescription("Refresh once when the stash is idle, then reset. / 打开后在仓库空闲时执行一次，自动复位。"));
        Quick=Bind(cfg,main,"快速售卖","Quick sale",true,new ConfigDescription("Q + RMB lists one item. Q + MMB lists loose contents. Y confirms, N cancels, Esc stops future offers. Guns and ammo may sell to a trader without another prompt. / Q + 中键点容器上架第一层散件，点顶层散件上架该件。Q + 右键上架散件、空背包或空胸挂。整枪与估值上架取参考估值和原生均价较高者，整枪和弹药可能直接卖给商人，不再二次确认。容器内容需 Y 确认，N 取消。Esc 停止后续提交。"));
        Pack=Bind(cfg,sources,"背包","Backpack",true,new ConfigDescription("Move contents only. / 只取出背包内的物品。"));
        Rig=Bind(cfg,sources,"战术胸挂","Rig",true,new ConfigDescription("Keep equipped rig. / 保留已装备的胸挂。"));
        Pocket=Bind(cfg,sources,"口袋","Pockets",true,new ConfigDescription("Move loose pocket items. / 处理口袋内散件。"));
        Special=Bind(cfg,sources,"特殊栏容器内部","Special slots",true,new ConfigDescription("Keep equipped items in special slots. / 保留直接装备在特殊栏的物品。"));
        Nested=Bind(cfg,sources,"嵌套容器内部","Nested containers",true,new ConfigDescription("Include nested gear except secure containers. / 递归处理角色携带的子容器，不含安全箱。"));
        Merge=Bind(cfg,rules,"合并兼容堆叠","Merge stacks",true,new ConfigDescription("Merge only compatible items. / 仅合并游戏允许的物品。"));
        const string small="07 钱包与钥匙串";
        const string move="Include empty items in transfers and sorting. Pin to keep as storage. / 参与角色入库、仅入库和仓库整理。仓库主网格内可移动的空本体不再自动收纳。固定常用容器可保留收纳用途。";
        const string sell="Include empty items in sales. Pinned, locked, excluded and non-empty items are skipped. / 允许 Q + 右键单卖、估值上架和批量上架空本体。批量包括容器第一层。锁定、固定、排除及非空本体跳过。";
        MoveWallet=Bind(cfg,small,"钱包 · 移动空本体","Move empty wallets",true,new ConfigDescription(move));
        MoveKeys=Bind(cfg,small,"钥匙串 · 移动空本体","Move empty key tools",true,new ConfigDescription(move));
        SellWallet=Bind(cfg,small,"钱包 · 售卖空本体","Sell empty wallets",false,new ConfigDescription(sell));
        SellKeys=Bind(cfg,small,"钥匙串 · 售卖空本体","Sell empty key tools",false,new ConfigDescription(sell));
        }finally{cfg.SaveOnConfigSet=autoSave;}
        if(autoSave)cfg.Save();
        CaseData.Start(BepInEx.Paths.GameRootPath);
        foreach(var value in new[]{Enabled,Pack,Rig,Pocket,Special,Nested,Merge,MoveWallet,MoveKeys,SellWallet,SellKeys})
            value.SettingChanged+=(_,_)=>Revision++;
    }
    internal static bool? Visible(){
        try{
            if(!checkedManager){
                checkedManager=true;
                foreach(var p in BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins.Values){
                    if(!p.Metadata.GUID.Contains("configurationmanager",StringComparison.OrdinalIgnoreCase)&&
                       !p.Metadata.Name.Replace(" ","").Contains("ConfigurationManager",StringComparison.OrdinalIgnoreCase))continue;
                    var pi=p.Instance?.GetType().GetProperty("DisplayingWindow",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
                    if(pi==null||pi.PropertyType!=typeof(bool))continue;
                    shown=pi;manager=p.Instance;break;
                }
            }
            return shown==null?null:(bool)shown.GetValue(manager);
        }catch{return null;}
    }
}
