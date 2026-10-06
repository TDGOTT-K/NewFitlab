using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>Static loading only; probe deployment and scanning are not simulated.</summary>
public static class EveProbeLoading
{
    public static void ValidatePair(SdeStore store, DogmaItem module, DogmaItem charge)
    {
        if(module.CategoryId!=7 || module.GroupId!=481 || charge.CategoryId!=8 || charge.GroupId!=479
            || !EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==charge.GroupId)
            || !SdeCompiler.Array(store.Read("typeDogma",charge.TypeId),"dogmaEffects").Any(e=>SdeCompiler.Integer(e,"effectID")==3793&&e.GetProperty("isDefault").GetBoolean()))
            throw new EngineException("EVE_PROBE_CHARGE", "Scanner probe must match the launcher's declared charge groups.");
        if(!module.Attributes.TryGetValue(38,out var capacity)||!charge.Attributes.TryGetValue(161,out var volume))
            throw new EngineException("EVE_PROBE_VOLUME", "Explicit launcher capacity and probe volume required.");
        // Core and combat probes share a group; magazine volume distinguishes core-only launchers.
        _=EveReload.MagazineCharges(capacity.Value,volume.Value);
    }
}
