using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCrystalStockInput(EveCrystalWearInput WearInput,CrystalStockItem Item,string VolumeOrigin,string VolumeUnit="m3");

public static class EveCrystalInventory
{
    public static EveCrystalStockInput Read(SdeStore store,int typeId,string instanceId,decimal initialDamage,string? moduleId=null)
    {
        var wear=EveCrystalWearExperiment.Read(store,typeId);
        var type=store.Read("types",typeId);
        if(!type.TryGetProperty("volume",out var raw)||!raw.TryGetDouble(out var volume)||!double.IsFinite(volume)||volume is <=0 or >1e9||(decimal)volume<=0)
            throw new EngineException("EVE_CRYSTAL_VOLUME","Explicit positive crystal volume from the type record is required.");
        var definition=new InstalledCrystal(instanceId,typeId,wear.Settings,initialDamage,CrystalRuntime.Policy);
        var state=CrystalWear.Create(wear.Settings,instanceId,initialDamage);
        var item=new CrystalStockItem(definition,(decimal)volume,state,moduleId);
        CrystalInventory.Validate(new(0,new(){{instanceId,item}}));
        return new(wear,item,$"types:{typeId}:volume");
    }
}
