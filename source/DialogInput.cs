namespace StashFlow;

internal enum DismissAction { Pass, Close, StopAndClose, CancelOffer }
internal static class DialogInput {
    internal static DismissAction Resolve(bool active,bool sameScreen,bool settings,bool open,bool reviewing,bool moving){
        if(!active||!sameScreen||settings)return DismissAction.Pass;
        if(reviewing)return DismissAction.CancelOffer;
        if(!open)return DismissAction.Pass;
        return moving?DismissAction.StopAndClose:DismissAction.Close;
    }
}
