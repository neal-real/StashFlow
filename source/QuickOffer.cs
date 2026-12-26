using System;
using System.Collections.Generic;
using System.Linq;
using EFT.UI;
using EFT.UI.Ragfair;
using EFT.InventoryLogic;
using UnityEngine;
using Il2CppInterop.Runtime;
namespace StashFlow;

// Only one native offer may be in flight. Never resubmit an uncertain transaction.
internal sealed class QuickOffer{
    enum Phase{Idle,Review,Next,Checking,Parts,Ammo,Trading,Loading,Priced,Sent,Confirming}
    Phase phase;
    LiveParts parts;
    internal readonly List<string> Report=new();
    internal int ReportVersion;
    string gun;
    readonly List<string> blocked=new();
    void RecordGun(string outcome){
        if(gun==null)return;
        var title=gun;
        gun=null;
        foreach(var note in blocked.Concat(parts?.Notes??Enumerable.Empty<string>()).DefaultIfEmpty("")){
            var line=$"{title}  ·  {outcome}"+(note==""?"":"  |  "+note);
            Report.Add(line);
            Log($"report id={lot.Id} {line}");
        }
        ReportVersion++;
    }
    int lastGunPrice,traded;
    long observedFee;
    bool ammo;
    volatile int tradeResult;
    System.Threading.Tasks.TaskCompletionSource<float> ammoMarket;
    Action traderCall;
    void Trade(InventoryController ctl,ItemUiContext ui,string why){
        var parent=source.Resolve(ctl.Inventory.Stash,excluded);
        if(parent==null){Stop("容器已变化");return;}
        var item=Items.Grids(parent).SelectMany(Items.Read).FirstOrDefault(x=>x.Id==lot.Id);
        bool weapon=gun!=null;
        if(phase is Phase.Sent or Phase.Confirming or Phase.Trading||ctl.Locked||!lot.Matches(item,parent.Id,excluded)||
            (weapon?item.Template?.TryCast<WeaponTemplate>()==null||lot.Count!=1||parts!=null&&!parts.Matches(item)
                   :!ammo||item.Template?.TryCast<AmmoTemplate>()==null)||
            item.Id!=lot.Id||item.StackObjectsCount!=lot.Count||!MarketState.Valid(item.Id,item.StringTemplateId)){
            Advance("物品状态已变化");return;
        }
        int ticket=serial+1;
        tradeResult=0;
        try{
            traderCall=AmmoTrader.Prepare(ui,item,ok=>{if(ticket==serial){tradeResult=ok?1:-1;ack=ticket;}},Log);
        }catch(Exception e){Log("trader unavailable "+e.Message);traderCall=null;}
        if(traderCall==null){Advance(weapon?why+"，无可用商人报价":"无可用商人报价");return;}
        Close();
        if(ctl.Locked||!lot.Matches(item,parent.Id,excluded)||Lobby.RaidBlocked||MarketState.Blocked||
            !Options.Quick.Value||!Options.Enabled.Value){traderCall=null;Stop("商人交易前状态已变化");return;}
        serial=ticket;phase=Phase.Trading;waiting="等待商人回执";deadline=Time.unscaledTime+ReplyLimit;
        Log($"trade id={lot.Id} ticket={ticket} reason={why}");
        traderCall();
    }
    FleaPlan plan;
    Appraisal appraisal,submitted;
    bool raised;
    IPriceReader pricing,activeReader;
    internal QuickOffer(IPriceReader reader=null){pricing=reader;}
    Queue<Lot> queue;
    Lot lot;
    string stashId;
    SalePath source;
    bool inside=>source!=null&&source.Ids.Length!=0;
    HashSet<string> excluded;
    AddOfferWindow window;
    int total,done,skipped,serial;
    volatile int ack;
    bool awaitingReply;
    float resumeAt;
    const float LoadLimit=12,QuoteLimit=12,ReplyLimit=22,ReserveLimit=12;
    float deadline,next,price,hide,started,openedAt;
    bool adjusted,reserve,refreshed,rewritten;
    float refreshAt;
    string waiting="",lastSkip="";
    string Detail(AddOfferWindow w){
        try{
            var tip=w._addOfferButton?w._addOfferButton._disabledTooltip:"missing";
            return $"id={lot.Id} price={price} fee={w._taxPrice?.text} disabled={tip} slots={w._ragfair?.MyOffersCount}/{w._ragfair?.MaxOffersCount} count={w.OfferItemCount}";
        }catch{return $"id={lot.Id} price={price}";}
    }
    // A mounted part cannot be tested as an independent stash selection.
    // Inspect the game's item tree without detaching anything.
    bool BlockedWeapon(Item root,InventoryController ctl,ItemUiContext ui,bool allowTrade=false){
        if(root.Template?.TryCast<WeaponTemplate>()==null)return false;
        string reason=null;bool onlyRestricted=true;
        try{
            var tree=ItemExtensions.GetAllItems(root).GetEnumerator();
            try{
                while(tree.MoveNext()){
                    var part=tree.Current;
                    if(part!=null&&part.Id==root.Id)continue;
                    string cause=part==null||!MarketState.Valid(part.Id,part.StringTemplateId)?"invalid-id":
                        part.QuestItem?"quest":!part.CanSellOnRagfair?"restricted":null;
                    if(cause==null)continue;
                    if(cause!="restricted")onlyRestricted=false;
                    bool ammo=part?.Template?.TryCast<AmmoTemplate>()!=null;
                    Log($"weapon-skip id={root.Id} child={part?.Id} tpl={part?.StringTemplateId} ammo={ammo} cause={cause}");
                    reason=cause=="invalid-id"?"枪内物品 ID 无效":ammo?"枪内弹药受限":"枪械配件受限";
                    blocked.Add($"{LiveParts.Name(part)} · {reason}");
                }
            }finally{tree.Dispose();}
        }catch(Exception e){
            Log($"weapon-skip id={root.Id} inspect={e.Message}");
            onlyRestricted=false;reason="无法确认枪内物品";
        }
        if(reason==null)return false;
        if(onlyRestricted&&allowTrade)Trade(ctl,ui,reason);
        else Advance(reason);
        return true;
    }
    int scheduled,unconfirmed;
    float listedAt;
    System.Threading.Tasks.Task<bool> request;
    internal bool Busy=>phase!=Phase.Idle;
    internal bool Reviewing=>phase==Phase.Review;
    internal string PromptName{get;private set;}
    internal int PromptCount=>total;
    internal void Decide(bool yes){
        if(!Reviewing)return;
        if(!yes){Stop("已取消");return;}
        phase=Phase.Next;started=Time.unscaledTime;next=Math.Max(started+.2f,resumeAt);deadline=next+10;
    }
    internal string Banner=>Reviewing?"":Busy?$"{(waiting==""?"跳蚤上架":waiting)}  {done}/{total}   跳过 {skipped}   Esc 停止":Time.unscaledTime<hide?result:"";
    string result="";
    static void Log(string s)=>Entry.Logbook.LogInfo("SF-OFFER "+s);
    void Close(){
        var w=window;window=null;
        if(w&&w.gameObject.activeInHierarchy){
            Log($"close id={lot?.Id} openSec={Time.unscaledTime-openedAt:F2}");
            w.Close();
        }
    }
    internal void Stop(string why){
        bool sent=phase is Phase.Sent or Phase.Confirming or Phase.Trading;
        if((phase is Phase.Sent or Phase.Trading)&&ack!=serial)awaitingReply=true;
        RecordGun(sent?"已提交，待核对":why);
        if(sent)resumeAt=Time.unscaledTime+MarketState.Delay;
        request=null;
        if(Busy)Log($"end reason={why} remaining={queue?.Count} id={lot?.Id} phase={phase} wait={waiting} ack={phase==Phase.Sent&&ack==serial}");
        waiting="";
        phase=Phase.Idle;parts=null;ammoMarket=null;traderCall=null;queue?.Clear();source=null;plan=null;appraisal=submitted=null;activeReader=null;
        result=$"{why}   已上架 {done}  已安排回收 {scheduled}  跳过 {skipped}"+(traded>0?$"  商人 {traded} 组":"")+(lastGunPrice>0?$"  末枪 {lastGunPrice:N0} ₽":"")+(unconfirmed>0?$"   回收未确认 {unconfirmed}":"")+(sent?"   最后一笔请查我的报价":"");
        hide=Time.unscaledTime+12;Log(result);
        try{Close();}catch(Exception e){Log(e.Message);}
    }
    internal void Start(Inventory inv,HashSet<string> ignored,string only,Item container=null,FleaPlan requested=null){
        if(Busy)return;
        if(MarketState.Blocked){done=scheduled=unconfirmed=skipped=0;Stop("市场 ID 异常，已暂停自动上架，请重启客户端");return;}
        traded=lastGunPrice=0;lastSkip=waiting="";scheduled=unconfirmed=done=skipped=0;excluded=ignored;stashId=inv.Stash.Id;
        if(awaitingReply&&ack!=serial){Stop("上笔提交未回执，请核对报价或重启客户端");return;}
        awaitingReply=false;
        source=SalePath.Capture(container??inv.Stash,inv.Stash,ignored);
        var parent=source?.Resolve(inv.Stash,ignored);
        if(parent==null||(container!=null&&(!inside||only!=null||container.Id!=parent.Id))){
            total=0;Stop("仅限个人仓库中未锁定、未排除的容器");return;
        }
        queue=new Queue<Lot>(Lot.Scan(parent,ignored,only));
        total=queue.Count;
        if(total==0){
            var why=only==null?"没有可上架的散件":Lot.Why(Items.Grids(parent).SelectMany(Items.Read).FirstOrDefault(x=>x.Id==only),parent.Id,ignored);
            Log($"excluded id={only} reason={why}");Stop(why);return;
        }
        plan=requested;
        if(plan!=null&&(plan.Stash!=stashId||plan.Container!=inside||plan.Target!=(container?.Id??only)||
           plan.Rows.Count!=total||queue.Any(x=>!plan.Rows.TryGetValue(x.Id,out var row)||row.Count!=x.Count||row.Template!=x.Template))){
            Stop("清单已变化，请重新估值");return;
        }
        Report.Clear();ReportVersion++;
        phase=Phase.Next;started=Time.unscaledTime;next=Math.Max(started,resumeAt);deadline=next+10;
        if(inside){
            phase=Phase.Review;deadline=started+60;
            PromptName=parent.ShortName;
        }
        Log($"start candidates={total} single={only!=null} depth={source.Ids.Length} parent={parent.Id}");
    }
    void Advance(string why){
        RecordGun(why==""?phase==Phase.Trading?"已卖给商人":$"已上架 {price:N0} ₽":"跳过 · "+(why.StartsWith("price mismatch")?"报价不一致":why.StartsWith("restricted")?"游戏限制上架":why));
        if(why!=""){
            skipped++;
            if(!why.StartsWith("timeout")&&!why.StartsWith("price mismatch")&&!why.StartsWith("restricted"))
                lastSkip=why.StartsWith("不可选择")?"市场拒绝选择，请查日志":why;
            Log($"skip {lot.Id} tpl={lot.Template} {why}");
        }
        else if(phase==Phase.Trading){traded++;traderCall=null;Log($"traded {lot.Id}");}
        else {done++;if(parts!=null)lastGunPrice=checked((int)price);Log($"listed {lot.Id}");}
        // Once the native callback and inventory agree, settlement can overlap the inter-item delay.
        parts=null;var baseTime=phase==Phase.Confirming&&inside?listedAt:Time.unscaledTime;
        waiting="";phase=Phase.Next;Close();resumeAt=next=Math.Max(Time.unscaledTime,baseTime+MarketState.Delay);deadline=next+10;
        if(queue.Count==0)Stop(inside?"处理完毕 · End 明细":lastSkip==""?"售卖结束":lastSkip);
    }
    internal void Tick(InventoryController ctl,bool ready){
        if(!Busy)return;
        if(MarketState.Blocked){Stop("市场 ID 异常，已停止，请核对报价并重启客户端");return;}
        try{
            if(Reviewing){
                if(!ready||Lobby.RaidBlocked||!Options.Enabled.Value||!Options.Quick.Value||
                   ctl?.Inventory?.Stash?.Id!=stashId||Time.unscaledTime>deadline||
                   Input.GetKeyDown(KeyCode.F12))Decide(false);
                return;
            }
            if(!ready||Lobby.RaidBlocked||!Options.Enabled.Value||!Options.Quick.Value||ctl?.Inventory?.Stash?.Id!=stashId||
                Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.F12)||Input.GetMouseButtonDown(0)||(Time.unscaledTime!=started&&(Input.GetMouseButtonDown(1)||(Input.GetMouseButtonDown(2)&&!(inside&&Input.GetKey(KeyCode.Q)))))){
                Stop("已停止");return;
            }
            var ui=ItemUiContext.Instance;
            if(!ui||ui._dragItemContext!=null){Stop("仓库已变化");return;}
            var now=Time.unscaledTime;
            if(now<next)return;
            Item Parent()=>source?.Resolve(ctl.Inventory.Stash,excluded);
            if(phase==Phase.Trading){
                next=now+.1f;
                if(ack==serial&&tradeResult==1){
                    var after=Parent();
                    if(after==null){Stop("交易后容器已变化");return;}
                    if(!Items.Grids(after).SelectMany(Items.Read).Any(i=>i.Id==lot.Id)){Advance("");return;}
                }
                if(tradeResult<0&&ack==serial&&gun!=null){
                    var ownerAfter=Parent();
                    if(ownerAfter!=null&&Items.Grids(ownerAfter).SelectMany(Items.Read).Any(i=>lot.Matches(i,ownerAfter.Id,excluded))){
                        Advance("商人拒收");return;
                    }
                }
                if(tradeResult<0||now>deadline)Stop("商人交易未确认，请核对库存和余额");
                return;
            }
            if(phase==Phase.Confirming){
                if(!request.IsCompleted&&now<=deadline)return;
                if(!request.IsCompletedSuccessfully||!request.Result){
                    Log($"reserve unconfirmed id={lot.Id} status={request.Status} remaining={queue.Count} inside={inside}");
                    if(!inside){done++;Stop("回收未确认，请查报价和邮件");return;}
                    // Only reached after ack AND removal. Never send another offer or claim for this ID.
                    unconfirmed++;request=null;Advance("");return;
                }
                scheduled++;Log($"scheduled {lot.Id} rub={submitted.Unit}");Advance("");return;
            }
            if(phase==Phase.Sent){
                if(now>deadline&&ack!=serial){Stop("等待上架回执超时");return;}
                next=now+.1f;
                if(ack!=serial)return;
                var after=Parent();
                if(after==null){Stop("容器已变化");return;}
                if(!Items.Grids(after).SelectMany(Items.Read).Any(i=>i.Id==lot.Id)){
                    Log($"ack ticket={serial} id={lot.Id} elapsedMs={(now-deadline+ReplyLimit)*1000:F0}");
                    if(!reserve){Advance("");return;}
                    listedAt=now;waiting="等待回收确认";phase=Phase.Confirming;deadline=now+(inside?3f:ReserveLimit);
                    request=ReserveClient.Request(submitted);
                }else if(now>deadline)Stop("已回执但库存未同步");
                return;
            }
            var market=ui._ragfair;
            if(!OfferGuard.Ready){Stop("上架保护未加载，已取消提交");return;}
            if(market==null){Stop("跳蚤市场不可用");return;}
            string pause=!market.Available||RagFair.IsAddOffersTemporaryDisabled()?"等待市场恢复":
                market.MyOffersCount>=market.MaxOffersCount?"等待空余上架栏位":
                phase!=Phase.Next?null:ctl.Locked?"等待库存解锁":
                ui._addOfferWindow&&ui._addOfferWindow.gameObject.activeInHierarchy?"等待上架窗口关闭":null;
            if(pause!=null){
                if(waiting!=pause)Log($"pause {pause} slots={market.MyOffersCount}/{market.MaxOffersCount}");
                waiting=pause;next=now+.2f;
                if(now>deadline)Stop(pause+"超时");
                return;
            }
            if(phase==Phase.Next){
                if(now>deadline){Stop("库存忙");return;}
                lot=queue.Dequeue();
                Log($"next id={lot.Id} remaining={queue.Count} slots={market.MyOffersCount}/{market.MaxOffersCount}");
                var parent=Parent();
                if(parent==null){Stop("容器已移动或锁定");return;}
                phase=Phase.Checking;
                if(!MarketState.Valid(lot.Id,lot.Template)){Advance("无效物品 ID");return;}
                var i=Items.Grids(parent).SelectMany(Items.Read).FirstOrDefault(x=>x.Id==lot.Id);
                if(!lot.Matches(i,parent.Id,excluded)){Advance("物品已变化");return;}
                blocked.Clear();
                if(i.Template?.TryCast<WeaponTemplate>()!=null){
                    gun=$"#{total-queue.Count} {LiveParts.Name(i)} · {lot.Id[^Math.Min(6,lot.Id.Length)..]}";
                }
                if(BlockedWeapon(i,ctl,ui,true))return;
                ammo=i.Template?.TryCast<AmmoTemplate>()!=null;observedFee=-1;
                if(!ammo&&!market.CanBeSelectedAtRagfair(i,ctl,out var reason)){
                    if(gun!=null)Trade(ctl,ui,"跳蚤不可选");else Advance($"不可选择 {reason}");
                    return;
                }
                appraisal=submitted=null;raised=false;
                bool weapon=i.Template?.TryCast<WeaponTemplate>()!=null;
                activeReader=plan?.Reader??pricing??MarketState.Current;
                reserve=Options.Reserve.Value&&weapon;
                if(ammo){
                    phase=Phase.Ammo;waiting="查询子弹行情";deadline=now+8;
                    var sink=ammoMarket=new(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
                    market.GetMarketPrices(lot.Template,(Action<ItemMarketPrices>)(row=>{
                        try{
                            if(row==null)sink.TrySetResult(-1);
                            else if(row.min==0&&row.max==0&&row.avg==0)sink.TrySetResult(0);
                            else sink.TrySetResult(Lot.ValidPrice((float)row.avg,(float)row.min,(float)row.max)?(float)row.avg:-1);
                        }catch{sink.TrySetResult(-1);}
                    }));
                }else if(weapon&&activeReader is Prices){
                    phase=Phase.Parts;deadline=now+2;waiting="查询原厂清单";
                }else if(plan!=null||weapon){
                    appraisal=Appraisal.Read(i,activeReader);
                    if(appraisal==null||plan!=null&&appraisal!=plan.Rows[lot.Id]){
                        Advance(appraisal==null?"估值缺失或不完整":"估值变化，请重新查看");return;
                    }
                }
            }
            if(phase is Phase.Checking or Phase.Parts or Phase.Ammo){
                var parent=Parent();
                if(parent==null){Stop("容器已变化");return;}
                var i=Items.Grids(parent).SelectMany(Items.Read).FirstOrDefault(x=>x.Id==lot.Id);
                if(!lot.Matches(i,parent.Id,excluded)){Advance("物品已变化");return;}
                if(phase==Phase.Ammo){
                    if(now>deadline){Advance("子弹行情超时，已保留");return;}
                    if(!ammoMarket.Task.IsCompleted||ctl.Locked){next=now+.1f;return;}
                    if(ui._addOfferWindow&&ui._addOfferWindow.gameObject.activeInHierarchy){Stop("已有上架窗口");return;}
                    var avg=ammoMarket.Task.Result;
                    if(avg<0){Advance("子弹行情异常，已保留");return;}
                    if(avg==0){Trade(ctl,ui,"no-market");return;}
                    if(!market.CanBeSelectedAtRagfair(i,ctl,out var denied)){Advance($"不可选择 {denied}");return;}
                }
                if(phase==Phase.Parts){
                    if(now>deadline&&(parts!=null||ctl.Locked)){Advance(waiting+"超时");return;}
                    if(ctl.Locked)return;
                    if(parts==null){
                        if(plan==null&&pricing==null){
                            MarketState.Tick(true);
                            if(MarketState.Pending&&now<deadline){next=now+.1f;return;}
                            activeReader=MarketState.Current;
                        }
                        if(plan!=null&&Appraisal.Read(i,activeReader)!=plan.Rows[lot.Id]){Advance("估值已变化");return;}
                        parts=LiveParts.Create(i,(Prices)activeReader);
                        if(parts==null){Advance("原厂清单或物品数据缺失");return;}
                        deadline=now+5+3f*parts.Types;
                    }
                    waiting="查询配件均价";
                    var status=parts.Step(market,Log);
                    if(status==null){waiting=$"{gun}  查价 {parts.CurrentName}";next=now+.04f;return;}
                    
                    if(!parts.Matches(i)){Advance("配件变化");return;}
                    if(ui._addOfferWindow&&ui._addOfferWindow.gameObject.activeInHierarchy){Stop("已有上架窗口");return;}
                }
                request=reserve?ReserveClient.Request(null):null;
                waiting="等待市场价格";adjusted=false;phase=Phase.Loading;openedAt=now;deadline=now+(inside?8f:LoadLimit);next=now+.2f;
                ui.ShowAddOfferWindow(i);
                window=ui._addOfferWindow;
                return;
            }
            if(reserve){
                if(!request.IsCompleted&&now<=deadline)return;
                if(!request.IsCompletedSuccessfully||!request.Result||!Options.Reserve.Value||lot.Count!=1){
                    if(lot.Count!=1){Advance("整枪数量异常");return;}
                    reserve=false;Log($"reserve offline id={lot.Id} normal flea only");
                }
            }
            next=now+.12f; // poll native UI only for an active transaction
            if(!ui._addOfferWindow){Advance("上架窗口不可用");return;}
            if(ui._addOfferWindow!=window){window=null;Stop("上架窗口已切换");return;}
            var w=window;
            if(!w||!w.gameObject.activeInHierarchy){
                if(w&&phase==Phase.Loading&&now<=deadline){waiting="等待上架窗口激活";return;}
                Advance("上架窗口未激活");return;
            }
            if(now>deadline){
                lastSkip=waiting+"超时";
                Log($"timeout {waiting} {Detail(w)}");
                var selected=w._offerContext?.SelectedItemsIds;
                if((inside||gun!=null)&&!ctl.Locked&&selected!=null&&selected.Length==1&&selected[0]==lot.Id&&
                    (waiting is "等待上架按钮" or "等待报价写入" or "等待报价同步" or "等待行情加载" or "等待有效均价" or "等待手续费")&&
                    w._ragfair?.Pointer==market.Pointer&&w._inventoryController?.Pointer==ctl.Pointer&&
                    w._selectedItem?.Id==lot.Id&&Parent()!=null){
                    if(gun!=null&&(waiting is "等待上架按钮" or "等待有效均价")){
                        Trade(ctl,ui,lastSkip);return;
                    }
                    Advance(lastSkip);return;
                }
                Stop(lastSkip+"，已停止本批");return;
            }
            if(w._ragfair==null||w._inventoryController==null){waiting="等待市场绑定";return;}
            if(w._ragfair.Pointer!=market.Pointer||w._inventoryController.Pointer!=ctl.Pointer){
                Log("context mismatch "+Detail(w));Stop("市场或库存已切换，请重进仓库");return;
            }
            if(w._selectedItem==null||w._offerContext==null){waiting="等待物品选中";return;}
            if(phase==Phase.Loading&&w._selectedItem.Id!=lot.Id){waiting="等待切换到当前物品";return;}
            if(!lot.Matches(w._selectedItem,inside?source.Ids[^1]:stashId,excluded)){Advance("选中物品不一致");return;}
            var ids=w._offerContext.SelectedItemsIds;
            if(ids==null||ids.Length==0){waiting="等待物品选中";return;}
            if(!lot.Exact(w._selectedItem.Id,ids.Length,ids[0])){
                if(!adjusted&&phase==Phase.Loading&&w._offerContext.AutoSelectSimilar){
                    adjusted=true;w.AutoSelectSimilarChanged(false);next=now+.15f;return;
                }
                Advance("游戏多选了其他物品");return;
            }
            var p=w._pricesPanel;
            if(!p||!p._pricesPanel||!p._pricesPanel.activeInHierarchy||p._loader&&p._loader.activeInHierarchy){waiting="等待行情加载";return;}
            var average=p.Average;
            if(!Lot.ValidPrice(average,p.Minimum,p.Maximum)){waiting="等待有效均价";return;}
            var exact=Math.Ceiling(Math.Max(average,ammo?ammoMarket.Task.Result:0)+(parts?.Total??0d));
            if(exact>=int.MaxValue||(double)(float)exact!=exact){Advance("报价超出精度范围");return;}
            var floor=(float)exact;
            if(floor>=int.MaxValue){Advance("均价超出范围");return;}
            if(phase==Phase.Loading||price<floor){
                if(phase==Phase.Priced){
                    if(raised){Advance("均价持续上涨，请重试");return;}
                    raised=true;
                }
                if(w._sellInOnePiece)w.SetSellInOnePiece(false);
                observedFee=-1;
                price=Math.Max(floor,appraisal?.Unit??0);
                Log($"price id={lot.Id} tpl={lot.Template} min={p.Minimum} avg={average} max={p.Maximum} cache={appraisal?.Unit} extras={parts?.Total} target={price}");
                w.PricesPanelOnOnPriceClick(price);
                phase=Phase.Priced;next=now+.15f;deadline=now+(inside?5f:QuoteLimit);
                rewritten=refreshed=false;refreshAt=now+.75f;waiting="等待报价校验";return;
            }
            if(ctl.Locked){waiting="等待库存解锁";return;}
            var req=w.Requirements;
            if(w._sellInOnePiece){
                Advance("整组出售状态变化");return;
            }
            if(req==null||req.Length==0||req.Length==1&&(req[0]==null||req[0].count==0)){
                waiting="等待报价写入";
                if(!rewritten&&now>=refreshAt+.5f){
                    rewritten=true;Log("retry empty quote "+Detail(w));
                    w.PricesPanelOnOnPriceClick(price);next=now+.2f;
                }
                return;
            }
            if(req.Length!=1||req[0].count!=price||!Lot.Rubles(req[0]._tpl,req[0].count,price)){
                if(req.Length==1&&req[0]._tpl=="5449016a4bdc2d6f028b456f"){
                    if(waiting!="等待报价同步")Log($"quote mismatch actual={req[0].count} "+Detail(w));
                    waiting="等待报价同步";return;
                }
                lastSkip="报价币种或数量异常，已跳过";Advance("price mismatch "+Detail(w));return;
            }
            if(ammo){
                if(!AmmoRules.Fee(w._taxPrice?.text,out var fee)){
                    waiting="等待手续费";return;
                }
                if(observedFee!=fee){observedFee=fee;waiting="等待手续费";next=now+.15f;return;}
                long gross=checked((long)price*lot.Count);
                if(fee>gross){Trade(ctl,ui,$"fee={fee} gross={gross}");return;}
            }
            if(waiting=="等待报价同步")Log("quote synced "+Detail(w));
            if(!w._addOfferButton||!w._addOfferButton.Interactable){
                waiting="等待上架按钮";
                if(!refreshed&&now>=refreshAt&&w._addOfferButton){
                    refreshed=true;
                    Log("refresh disabled "+Detail(w));
                    w.UpdateMoneyCount();
                    w.SetPrices();
                    next=now+.2f;
                }
                return;
            }
            var restriction=w.CheckRestrictions();
            if(restriction?.Succeed!=true){
                if(gun!=null&&restriction!=null){Trade(ctl,ui,"游戏限制上架");return;}
                lastSkip="游戏限制上架";Advance($"restricted {restriction?.Error} {Detail(w)}");return;
            }
            var owner=Parent();
            if(owner==null){Stop("容器已移动或锁定");return;}
            var live=Items.Grids(owner).SelectMany(Items.Read).FirstOrDefault(x=>x.Id==lot.Id);
            if(!lot.Matches(live,owner.Id,excluded)){Advance("物品位置已变化");return;}
            if(BlockedWeapon(live,ctl,ui))return;
            if(parts!=null&&!parts.Matches(live)){Advance("枪械配件变化");return;}
            if(appraisal!=null&&Appraisal.Read(live,activeReader)!=appraisal){Advance("估值变化，请重新查看");return;}
            if(Lobby.RaidBlocked||!Options.Enabled.Value||!Options.Quick.Value){Stop("停止上架");return;}
            if(MarketState.Blocked||!MarketState.Valid(ids[0],live.StringTemplateId)){Stop("市场或物品 ID 异常");return;}
            if(!Lot.ValidPrice(p.Average,p.Minimum,p.Maximum)||price<p.Average+(parts?.Total??0d)){Advance("均价已变化");return;}
            submitted=parts!=null?new Appraisal(lot.Id,lot.Template,lot.Count,checked((int)price)):appraisal==null?null:appraisal with{Unit=checked((int)price)};
            waiting="等待上架回执";phase=Phase.Sent;deadline=now+ReplyLimit;int ticket=++serial;
            Log($"send id={lot.Id} ticket={serial} tpl={lot.Template} stack={lot.Count} source={(parts!=null?"live+parts":appraisal==null||price>appraisal.Unit?"average":"SPT-cache")} price={price} rub={req[0].count}");
            OfferGuard.Send(market,ticket,callback=>market.AddOffer(false,ids,req,callback),()=>{if(ticket==serial)ack=ticket;});
        }catch(Exception e){
            Log(e.ToString());
            if(phase==Phase.Loading&&window==null)window=ItemUiContext.Instance?._addOfferWindow;
            if((phase is Phase.Checking or Phase.Parts or Phase.Ammo)&&lot!=null){
                try{Advance("单件检查异常");return;}catch(Exception closeError){Log(closeError.Message);}
            }
            Stop("上架异常，已停止");
        }
    }
}
