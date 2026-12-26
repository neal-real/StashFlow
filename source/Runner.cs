using System;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using Grid=EFT.InventoryLogic.Grid;
using UnityEngine;
using Operation=Diz.LanguageExtensions.OperationResult;
namespace StashFlow;
internal sealed class Runner {
    readonly InventoryController controller;
    readonly Plan plan;
    Il2CppSystem.Threading.Tasks.Task<Comfort.Common.IResult> pending;
    float deadline, next;
    int tagIndex,index,moved,skipped,merged;
    Work partial;
    int before;
    int expectedX,expectedY,repacked,attempts,rejected;
    bool sameGrid;
    readonly HashSet<string> refused=new();
    static string Pos(Item item){
        var a=item.CurrentAddress?.TryCast<GridItemAddress>();
        return a==null?"-":$"{a.LocationInGrid.x},{a.LocationInGrid.y}";
    }
    static void Trace(string s)=>Entry.Logbook.LogInfo("SF-TRACE "+s);
    void MoveTo(Work w,GridItemAddress dest,Operation op){
        dispatched=w;target=dest.Grid.ParentItem.Id;
        sameGrid=target==w.Parent;
        expectedX=dest.LocationInGrid.x;expectedY=dest.LocationInGrid.y;
        Trace($"send #{index} {w.Kind.Fine} {w.Item.Id[^5..]} {Pos(w.Item)} -> {expectedX},{expectedY} same={sameGrid}");
        Dispatch(op);
    }
    string target,expectTag;
    Box writing;
    public bool Stop,Done;
    public string Status="";
    public Runner(InventoryController c,Plan p){controller=c;plan=p;}
    string Summary=>$"标签 {tagIndex}/{plan.Writes.Count}   入库 {moved}   移位 {repacked} 次   合并 {merged} 次   跳过 {refused.Count} 件";
    public void Finish(string why){
        Done=true;
        if(why=="完成"&&moved+merged+repacked+tagIndex==0)why="未变动";
        Trace($"end {why} attempts={attempts} rejected={rejected} jobs={index}/{plan.Jobs.Count} "+Summary);
        Status=why+"  "+Summary;
        Entry.Logbook.LogInfo(Status);
    }
    void Dispatch(Operation result){
        Trace($"dispatch index={index} tag={writing!=null} merge={partial!=null}");
        if(result.Failed)throw new Exception("Simulation rejected");
        deadline=Time.unscaledTime+12;
        pending=controller.TryRunNetworkTransaction(result,null);
        if(pending==null)throw new Exception("Missing transaction handle");
    }
    void Acknowledge(){
        var t=pending;pending=null;
        Trace($"ack fault={t.IsFaulted} canceled={t.IsCanceled}");
        if(t.IsFaulted||t.IsCanceled||t.Result==null||!t.Result.Succeed){
            Finish("服务器拒绝或操作失败，已停止");
            Entry.Logbook.LogWarning(t.IsFaulted||t.IsCanceled?"Task failed":t.Result?.Error);
            return;
        }
        if(writing!=null){
            if(Items.Tag(writing.Item)?.Name!=expectTag){Finish("标签未同步，已停止");return;}
            tagIndex++;writing=null;
        }else if(partial!=null){
            var i=partial.Item;
            if(i.CurrentAddress==null||i.StackObjectsCount<=0){index++;moved++;}
            else if(i.StackObjectsCount>=before){Finish("堆叠未同步，已停止");return;}
            merged++;partial=null;
        }else{
            if(dispatched.Item.CurrentAddress?.Container?.ParentItem?.Id!=target){
                Finish("目的地未同步，已停止");return;
            }
            var item=dispatched.Item;
            Trace($"ack #{index} actual={Pos(item)} expected={expectedX},{expectedY}");
            if(sameGrid){
                var actual=item.CurrentAddress?.TryCast<GridItemAddress>();
                if(actual==null||actual.LocationInGrid.x!=expectedX||actual.LocationInGrid.y!=expectedY){
                    Finish("格子未同步，已停止");return;
                }
                repacked++;
            }else{
                if(target==plan.StashId)plan.Remember(item,dispatched.Kind);
                moved++;
            }
            if(!planned)index++;
        }
    }
    bool Combined(Work w,Grid grid){
        var i=w.Item;
        if(!Options.Merge.Value||i.StackMaxSize<=1)return false;
        foreach(var j in Items.Read(grid)){
            if(i.Id==j.Id||i.StringTemplateId!=j.StringTemplateId||j.StackObjectsCount>=j.StackMaxSize||
                j.PinLockState!=EItemPinLockState.Free || j.QuestItem || plan.Excluded(j))continue;
            var op=ItemManipulator.TransferOrMerge(i,j,controller,true);
            if(op.Failed)continue;
            before=i.StackObjectsCount;partial=w;
            Dispatch(op);return true;
        }
        return false;
    }
    bool Place(Work w,Grid[] grids,bool merge){
        var i=w.Item;
        if(merge){
            foreach(var grid in grids)if(Combined(w,grid))return true;
            return false;
        }
        foreach(var g in grids){
            if(g.ParentItem.Id==w.Parent)continue;
            var dest=g.FindLocationForItem(i);
            if((w.Kind.Group is "杂物" or "弹药" or "身份牌" or "武器")&&dest==null)Trace($"case no destination item={i.Id[^5..]} kind={w.Kind.Fine} container={g.ParentItem.Id[^5..]}");
            if(dest==null||dest.Grid.ParentItem.Id!=g.ParentItem.Id)continue;
            var op=ItemManipulator.Move(i,dest,controller,true);
            if(w.Kind.Group is "杂物" or "弹药" or "身份牌" or "武器")Trace($"case simulate item={i.Id[^5..]} kind={w.Kind.Fine} container={g.ParentItem.Id[^5..]} rejected={op.Failed}");
            attempts++;if(op.Failed||op.Value.DestroysMainItem){rejected++;continue;}
            MoveTo(w,dest,op);return true;
        }
        return false;
    }
    bool Adjacent(Work w){
        // Prefer the nearest free spot beside a similar stack. Limit probes per frame.
        int attempt=0;
        var current=w.Item.CurrentAddress?.TryCast<GridItemAddress>();
        bool loose=w.Parent==plan.StashId;
        if(loose && current==null)return false;
        foreach(var key in new[]{w.Kind.Fine,w.Kind.Group}.Distinct()){
            if(!plan.Neighbors.TryGetValue(key,out var peers))continue;
            foreach(var peer in peers.AsEnumerable().Reverse()){
                if(peer.Id==w.Item.Id)continue;
                var address=peer.CurrentAddress?.TryCast<GridItemAddress>();
                if(address==null || address.Grid.ParentItem.Id!=plan.StashId)continue;
                var loc=address.LocationInGrid;
                if(loose){
                    var here=current.LocationInGrid;
                    if(current.Grid.Pointer!=address.Grid.Pointer || here.y<loc.y || (here.y==loc.y&&here.x<=loc.x))continue;
                    if(Math.Abs(here.y-loc.y)+Math.Abs(here.x-loc.x)<=1)return false;
                }
                int width=loc.r==ItemRotation.Horizontal?peer.Width:peer.Height;
                int height=loc.r==ItemRotation.Horizontal?peer.Height:peer.Width;
                foreach(var (x,y) in new[]{(loc.x+width,loc.y),(loc.x,loc.y+height),(loc.x-w.Item.Width,loc.y),(loc.x,loc.y-w.Item.Height)}){
                    if(x<0||y<0||x+w.Item.Width>address.Grid.GridWidth||y+w.Item.Height>address.Grid.GridHeight)continue;
                    if(loose && (y>current.LocationInGrid.y || (y==current.LocationInGrid.y&&x>=current.LocationInGrid.x)))continue;
                    if(++attempt>12)return false;
                    var dest=new GridItemAddress(address.Grid,new LocationInGrid(x,y,ItemRotation.Horizontal));
                    var op=ItemManipulator.Move(w.Item,dest,controller,true);
                    attempts++;if(op.Failed||op.Value.DestroysMainItem){rejected++;continue;}
                    MoveTo(w,dest,op);return true;
                }
            }
        }
        return false;
    }
    bool Compact(Work w){
        var a=w.Item.CurrentAddress?.TryCast<GridItemAddress>();
        if(a==null||a.Grid.ParentItem.Id!=plan.StashId)return false;
        var loc=a.LocationInGrid;
        var size=w.Item.CalculateRotatedSize(loc.r);
        int width=size.X,height=size.Y;
        var free=a.Grid.FindFreeSpaceInGrid(width,height,loc.r);
        if(free==null||!Rules.Earlier(free.x,free.y,loc.x,loc.y))return false;
        var dest=new GridItemAddress(a.Grid,new LocationInGrid(free.x,free.y,loc.r));
        var op=ItemManipulator.Move(w.Item,dest,controller,true);
        attempts++;
        if(op.Failed||op.Value.DestroysMainItem){rejected++;return false;}
        MoveTo(w,dest,op);return true;
    }
    bool TrySpare(Work w){
        var i=w.Item;
        foreach(var spare in plan.Spares){
            if(spare.Item.Id==i.Id||spare.Item.PinLockState!=spare.State||spare.Item.CurrentAddress?.Container?.ParentItem?.Id!=plan.StashId||
                (Items.Tag(spare.Item)?.Name??"")!=spare.Bin.Label)continue;
            var present=spare.Grids.SelectMany(Items.Read).Select(Items.Classify).ToList();
            if(w.Kind.Group=="弹药"&&Rules.WeaponCase(spare.Item.StringTemplateId))continue;
            if(!Rules.SpareAccepts(w.Kind,spare.Bin.Label,null)||present.Any(k=>!Rules.SpareAccepts(w.Kind,"",k)))continue;
            if(Place(w,spare.Grids,true)||Place(w,spare.Grids,false))return true;
        }
        return false;
    }
    bool Route(Work w){
        var i=w.Item;
        if(i.PinLockState!=EItemPinLockState.Free||i.QuestItem||i.CurrentAddress?.Container?.ParentItem?.Id!=w.Parent)return false;
        if(SmallCase.Known(i)&&!SmallCase.Move(i))return false;
        if(w.Kind.Family=="胸挂"&&!Items.EmptyStorage(i))return false;
        if(plan.Mode==14)return w.Left&&Place(w,plan.Root,false);
        bool triedSpares=false;
        var targets=plan.Targets(w.Kind).ToList();
        foreach(var group in targets.GroupBy(b=>Rules.Rank(w.Kind,b.Bin,plan.Labels[b.Item.Id]))){
            if(group.First().Bin.Overflow){
                triedSpares=true;
                if(TrySpare(w))return true;
            }
            foreach(var b in group){
                if(!b.AtPath(plan.StashId)||
                   (b.CanTag&&(Items.Tag(b.Item)?.Name??"")!=(b.Path.Length==0?plan.Labels[b.Item.Id]:b.Bin.Label))||
                   b.Item.PinLockState!=b.State)
                    throw new Exception("Box changed. Preview again.");
                if(b.Bin.Manual){
                    var now=b.Grids.SelectMany(Items.Read).Select(Items.Classify).ToList();
                    if(now.Count==0||now[0].Group!=b.Bin.Group||!Rules.Existing(now).SequenceEqual(b.Bin.Stock))
                        throw new Exception("Locked contents changed. Preview again.");
                }
                if(Place(w,b.Grids,true))return true;
            }
            if(group.Any(b=>b.Item.Id==w.Parent))return false;
            foreach(var b in group)if(Place(w,b.Grids,false))return true;
        }
        if(!triedSpares&&TrySpare(w))return true;
        if(SmallCase.Known(i))return w.Left&&Place(w,plan.Root,false);
        if(Items.Grids(i).Length>0)return false;
        if(w.Left||!w.InCase||plan.Mode==4){
            if(Place(w,plan.Root,true))return true;
            if(w.Left||w.InCase)return Adjacent(w)||Place(w,plan.Root,false);
            if(plan.Mode==4)return (!plan.LooseOnly&&Adjacent(w))||Compact(w);
        }
        return false;
    }
    record Shift(Work Work,Grid Grid,int X,int Y,int Tx,int Ty,ItemRotation Rotation);
    readonly Queue<Shift> shifts=new();
    int shiftTotal,noSpace;
    bool planned;
    Work dispatched;
    void PrepareGroups(){
        planned=true;
        var allowed=plan.Jobs.Select(w=>w.Item.Id).Except(refused).ToHashSet();
        foreach(var grid in plan.Root){
            var rows=Items.Read(grid).Where(i=>allowed.Contains(i.Id)&&!i.QuestItem&&
                !plan.Excluded(i)&&i.PinLockState==EItemPinLockState.Free&&SmallCase.Loose(i))
                .Select(i=>(i,a:i.CurrentAddress?.TryCast<GridItemAddress>()))
                .Where(t=>t.a!=null&&t.a.Grid.Pointer==grid.Pointer)
                .Select(t=>(item:t.i,loc:t.a.LocationInGrid,k:Items.Classify(t.i)))
                .OrderBy(t=>t.loc.y).ThenBy(t=>t.loc.x).ToArray();
            foreach(var group in rows.GroupBy(t=>{var v=t.item.CalculateRotatedSize(t.loc.r);return (v.X,v.Y);})){
                var entries=group.ToArray();
                var steps=LooseOrder.Steps(entries.Select(t=>t.k.Group+"|"+t.k.Fine+"|"+t.item.StringTemplateId).ToArray());
                if(steps.Count==0)continue;
                var (w,h)=group.Key;
                var free=grid.FindFreeSpaceInGrid(w,h,ItemRotation.Horizontal);
                if(free==null||free.x<0||free.y<0||free.x+w>grid.GridWidth||free.y+h>grid.GridHeight){
                    noSpace++;Trace($"no buffer {w}x{h}");continue;
                }
                var coords=entries.Select(t=>(t.loc.x,t.loc.y)).Append((free.x,free.y)).ToArray();
                foreach(var step in steps){
                    var t=entries[step.item];
                    var (x,y)=coords[step.from];var (tx,ty)=coords[step.to];
                    shifts.Enqueue(new Shift(new Work(t.item,t.k,plan.StashId,false,false),grid,x,y,tx,ty,t.loc.r));
                }
            }
        }
        shiftTotal=shifts.Count;
        Trace($"loose order steps={shiftTotal} noBuffer={noSpace}");
    }
    void StepGroup(){
        if(!planned)PrepareGroups();
        if(shifts.Count==0){Finish(noSpace>0?"部分尺寸缺空位":"完成");return;}
        var step=shifts.Dequeue();
        var item=step.Work.Item;
        var a=item.CurrentAddress?.TryCast<GridItemAddress>();
        if(a==null||a.Grid.Pointer!=step.Grid.Pointer||a.LocationInGrid.x!=step.X||a.LocationInGrid.y!=step.Y||
            a.LocationInGrid.r!=step.Rotation||item.PinLockState!=EItemPinLockState.Free||item.QuestItem||plan.Excluded(item)||!SmallCase.Loose(item)){
            Finish("物品已变化，停止分组");return;
        }
        var dest=new GridItemAddress(step.Grid,new LocationInGrid(step.Tx,step.Ty,step.Rotation));
        var op=ItemManipulator.Move(item,dest,controller,true);
        attempts++;
        if(op.Failed||op.Value.DestroysMainItem){rejected++;Trace($"shift rejected id={item.Id[^5..]} type={item.StringTemplateId} kind={step.Work.Kind.Fine} from={step.X},{step.Y} to={step.Tx},{step.Ty} rotation={step.Rotation}");
            // No transaction was sent. All old coordinates may depend on this hole.
            refused.Add(item.Id);
            shifts.Clear();noSpace=0;planned=false;
            Status=$"本轮已跳过 {refused.Count} 件，正在重新计算空位";
            Trace($"replan excluded={refused.Count}");
            next=Time.unscaledTime+.08f;
            return;
        }
        Status=$"仓库分组   第 {shiftTotal-shifts.Count} / {shiftTotal} 步   请勿拖动物品";
        MoveTo(step.Work,dest,op);
    }
    public void Tick(bool valid){
        if(!valid)Stop=true;
        if(pending!=null){
            if(Time.unscaledTime>deadline){Finish("响应超时，停止提交，请核对仓库");return;}
            if(!pending.IsCompleted)return;
            Acknowledge();next=Time.unscaledTime+.08f;return;
        }
        if(Stop){Finish("已停止");return;}
        if(Time.unscaledTime<next)return;
        if(controller.Locked){Finish("库存忙，请稍后重试");return;}
        Status=Summary+"   进度 "+index+"/"+plan.Jobs.Count;
        if(tagIndex<plan.Writes.Count){
            var b=plan.Writes[tagIndex];var tag=Items.Tag(b.Item);
            if(!b.AtPath(plan.StashId)||tag==null || b.Item.PinLockState!=b.State || (tag.Name??"")!=b.Bin.Label){
                Finish("箱子状态改变，已停止");return;
            }
            expectTag=plan.Labels[b.Item.Id];
            var op=tag.Set(expectTag,tag.Color,true);
            if(op.Failed){Finish("标签被游戏拒绝，请检查图钉和标签");return;}
            writing=b;Dispatch(op);return;
        }
        for(int n=0;n<4 && index<plan.Jobs.Count;n++){
            var work=plan.Jobs[index];
            int tries=attempts;
            if(Route(work))return;
            if(skipped<30)Trace($"unchanged #{index} {work.Item.Id[^5..]} {work.Kind.Fine} pos={Pos(work.Item)} left={work.Left} case={work.InCase} targets={plan.Targets(work.Kind).Count()} moveAttempts={attempts-tries}");
            skipped++;index++;
        }
        if(index>=plan.Jobs.Count){
            if(plan.Mode==2||plan.Mode==4)StepGroup();else Finish("完成");
        }
    }
}
