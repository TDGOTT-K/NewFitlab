using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

internal static class DogmaDeclarativeModifiers
{
    internal static int Operation(JsonElement modifier){
        if(!modifier.TryGetProperty("operation",out var value))throw new EngineException("DOGMA_OPERATION","Modifier lacks a numeric operator.");
        var op=value.GetInt32();
        if(op is < -1 or >7)throw new EngineException("DOGMA_OPERATION",op.ToString());
        return op;
    }
    internal static DogmaModifier Bind(DogmaItem source,int effect,int ordinal,JsonElement modifier,DogmaItem target,int operation,bool penaltyEligible)
        =>new($"{source.Id}.{effect}.{ordinal}.{target.Id}",source.Id,SdeCompiler.Integer(modifier,"modifyingAttributeID"),
            target.Id,SdeCompiler.Integer(modifier,"modifiedAttributeID"),operation,penaltyEligible,effect,effect==2302?"damage_control":"default");
}
