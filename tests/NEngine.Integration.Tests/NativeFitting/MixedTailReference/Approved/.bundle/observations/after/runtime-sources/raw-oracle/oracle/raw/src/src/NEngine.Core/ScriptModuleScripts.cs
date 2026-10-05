namespace NEngine.Core;

public sealed record ScriptModuleScriptChoice(string Key,int? TypeId,string Operation,long ExchangeDurationUs,ScriptNumber AvailableItems);
public sealed record ScriptModuleScriptConfiguration(ScriptSupport Support,string ReasonCode,string? SelectedKey,string? SelectedMode,int? SelectedTypeId,
    string? PendingLifecycleId,long? StartedAtUs,long? DueAtUs,IReadOnlyList<ScriptModuleScriptChoice> Choices);
public sealed record ScriptModuleScriptExchangeDetails(string FromKey,string ToKey,string DestinationMode);

/// <summary>Equipment script items, unrelated to the player's JS controller or its Memory.</summary>
public static class ScriptModuleScripts
{
    public static ScriptModuleScriptConfiguration Describe(ShipState ship,AbilityState ability,Observation observation){
        var options=observation.ScriptOptions.Where(c=>c.ShipId==ship.Id&&c.AbilityId==ability.Id).ToArray();
        if(options.Length==0)return new(ScriptSupport.unsupported,"NO_REGISTERED_MODULE_SCRIPT_EXCHANGE",null,null,null,null,null,null,[]);
        var selected=options.Single(c=>c.Key==ship.ScriptSelections[ability.Id]);
        var pending=observation.PendingScriptChanges.SingleOrDefault(c=>c.ShipId==ship.Id&&c.AbilityId==ability.Id);
        return new(ScriptSupport.supported,"REGISTERED_MODULE_SCRIPT_EXCHANGE",selected.Key,selected.TypeId is null?"unloaded":"installed",selected.TypeId,
            pending?.Id,pending?.StartedAtUs,pending?.DueAtUs,options.Select(c=>new ScriptModuleScriptChoice(c.Key,c.TypeId,c.TypeId is null?"unload":"install",c.ReloadUs,
                c.TypeId is null?new(ScriptValueState.notApplicable,null,"UNLOAD_REQUIRES_NO_INVENTORY_ITEM"):ScriptNumber.Known(ship.AmmoCargo[c.Key]))).ToArray());
    }
    public static ScriptLifecycleRecord Record(ScriptChange c,long sequence,long eventSequence,long time,ScriptLifecyclePhase phase){
        var metric=phase==ScriptLifecyclePhase.started?"reservedScripts":phase==ScriptLifecyclePhase.completed?"installedScripts":null;
        return new(sequence,time,eventSequence,c.Id,"module_script_exchange",phase,c.ShipId,c.AbilityId,null,
            new("command",c.StartedAtUs,c.StartSequence,c.Submission!.Id,c.Submission.CommandId),null,
            phase==ScriptLifecyclePhase.ended?c.ReasonCode:null,metric,metric is null?null:"items",
            metric is null?new(ScriptValueState.notApplicable,null,"CANCELLED_SELECTION_UNCHANGED"):ScriptNumber.Known(c.ToKey=="none"?0:1)){
                ModuleScriptExchange=new(c.FromKey,c.ToKey,c.ToKey=="none"?"unloaded":"installed")};
    }
}
