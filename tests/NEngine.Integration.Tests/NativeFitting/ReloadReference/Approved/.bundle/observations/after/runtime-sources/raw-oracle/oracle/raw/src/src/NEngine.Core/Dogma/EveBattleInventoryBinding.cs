using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveBattleInventoryBinding
{
    public const string RuleVersion="eve-fit-inventory-battle-binding-v1";
    static EngineException Missing(string message)=>new("STATIC_INVENTORY_RUNTIME_BINDING_REQUIRED",message);

    public static void Validate(SdeStore store,EveBattleParticipant participant)
    {
        var fit=participant.Fit;
        if(fit.Inventory is not {} inventory)return;
        if(inventory.Cargo is null||inventory.Magazines is null||inventory.Crystals is null
            ||inventory.Cargo.Any(c=>c is null)||inventory.Magazines.Any(m=>m is null))
            throw Missing("Explicit inventory arrays are required before native battle binding.");
        if(inventory.Crystals.Count!=0||inventory.SpareModules is {Count:>0}||inventory.SpecialHolds is {Count:>0})
            throw Missing("Physical crystals, spare modules and specialized holds require separate native custody policies.");
        if(participant.ChargeOptions is not {Count:0}||participant.ScriptOptions is not {Count:0})
            throw Missing("Declared static inventory currently admits fixed charge/script selection and finite reload only; variant stock binding is not verified.");

        var analysis=new EveFitting(store).Analyze(fit with{Items=fit.Items.Select(i=>i with{Active=false}).ToList()});
        if(analysis.Errors.Count!=0)
            throw Missing("Declared inventory must pass source-bound static validation without overflow or invalid mounted stock.");
        var defenders=fit.Items.Where(i=>i.Online&&EveDefenderStock.Pair(i.TypeId,i.ChargeTypeId??0)).ToArray();
        if(defenders.Length!=0){
            if(participant.DefenderExperiment is not {Policy:NativeDefender.Policy,SecurityClass:"nullsec",InsideForcefield:false})
                throw Missing("Declared Defender stock requires its exact explicit nullsec outside-forcefield runtime experiment.");
            foreach(var item in defenders)EveDefenderInputs.Compile(store,fit,item.Id);
        }
        var consumables=analysis.Weapons.Where(p=>p.Value.Crystal is null&&p.Value.Entropic is null&&p.Value.Vorton is null
                &&(p.Value.Turret is not null||p.Value.MissileApplication is not null))
            .Select(p=>p.Key).Concat(analysis.CapacitorInjectors.Keys).Concat(defenders.Select(i=>i.Id))
            .Concat(analysis.Repairs.Where(p=>NativeAncillaryRepair.Recognized(p.Value.EffectId)&&p.Value.Ancillary?.ChargeTypeId is not null).Select(p=>p.Key)).ToHashSet(StringComparer.Ordinal);
        var scripts=fit.Items.Where(i=>i.Online&&i.ChargeTypeId is not null
                &&(EveDisruption.IsModule(store,i.TypeId)||EveSensorBoost.IsModule(store,i.TypeId)
                    ||EveWeaponComputer.IsModule(store,i.TypeId)||EveRemoteTracking.IsModule(store,i.TypeId)))
            .Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        var mounted=consumables.Union(scripts).ToHashSet(StringComparer.Ordinal);
        if(fit.Items.Any(i=>i.ChargeTypeId is not null&&(!i.Online||!mounted.Contains(i.Id)))
            ||!inventory.Magazines.Select(m=>m.ModuleId).Order(StringComparer.Ordinal).SequenceEqual(mounted.Order(StringComparer.Ordinal)))
            throw Missing("Every supported online loaded module needs exactly one explicit magazine; offline or unsupported loaded stock is not mapped.");
        if(!participant.Supplies.Keys.Order(StringComparer.Ordinal).SequenceEqual(consumables.Order(StringComparer.Ordinal)))
            throw Missing("Finite supplies must cover exactly the declared conventional weapons, Defenders, capacitor injectors and ancillary repairs.");
        foreach(var magazine in inventory.Magazines){
            if(scripts.Contains(magazine.ModuleId)){
                if(magazine.Loaded!=1)throw Missing("A fitted script requires one declared mounted script; empty or unknown stock cannot create a live script.");
            }else if(!participant.Supplies.TryGetValue(magazine.ModuleId,out var supply)||supply is null
                ||supply.Loaded!=magazine.Loaded||supply.Reserve!=0)
                throw Missing("Initial loaded ammunition must equal its declared magazine, with no duplicate private reserve.");
        }

        // Stack identities stay in the native fit/snapshot; only fungible counts enter shared pools.
        var cargo=fit.Items.Where(i=>mounted.Contains(i.Id)).Select(i=>i.ChargeTypeId!.Value).Distinct().ToDictionary(t=>t,t=>0);
        foreach(var stack in inventory.Cargo){
            if(!cargo.ContainsKey(stack.TypeId))throw Missing("Cargo type is not bound to a supported fitted charge/script; unrelated stock cannot be dropped.");
            var total=(long)cargo[stack.TypeId]+stack.Quantity;
            if(total is <0 or >100000)throw Missing("Shared native charge pools require bounded counts of at most 100000 per type.");
            cargo[stack.TypeId]=(int)total;
        }
        if(participant.AmmunitionCargo is null?cargo.Count!=0:
            participant.AmmunitionCargo.Count!=cargo.Count||cargo.Any(p=>!participant.AmmunitionCargo.TryGetValue(p.Key,out var quantity)||quantity!=p.Value))
            throw Missing("Shared ammunition cargo must match every declared cargo stack exactly, including explicit empty pools for loaded types.");
    }
}
