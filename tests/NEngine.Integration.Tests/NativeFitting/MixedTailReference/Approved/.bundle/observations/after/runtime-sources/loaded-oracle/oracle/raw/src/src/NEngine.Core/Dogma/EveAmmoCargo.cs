using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveAmmoCargoEntry(int TypeId,int Quantity,double UnitCubicMeters,decimal UsedCubicMeters,string PoolKey);
public sealed record EveAmmoCargoInput(DogmaTrace Capacity,IReadOnlyList<EveAmmoCargoEntry> Entries,decimal UsedCubicMeters)
{
    public string RuleVersion=>EveAmmoCargo.RuleVersion;
    public string Scope=>"initial_ammunition_cargo_only_no_external_transfers";
}
public static class EveAmmoCargo
{
    public const string RuleVersion="eve-ammo-cargo-v2";
    public static string PoolKey(int typeId)=>"charge."+typeId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public static EveAmmoCargoInput Compile(SdeStore store,EveFitAnalysis fit,Dictionary<int,int> quantities,IReadOnlyDictionary<string,EveWeaponSupply> supplies,IReadOnlyDictionary<string,EveCommandBurstInput>? commandBursts=null,IReadOnlyDictionary<string,EveBreacherPodInput>? breacherPods=null,IReadOnlyDictionary<string,EveDefenderInput>? defenders=null)
    {
        if(quantities.Count>128||quantities.Any(p=>p.Key<=0||p.Value is <0 or >100000))
            throw new EngineException("EVE_AMMO_CARGO_INPUT","At most 128 explicit charge types and bounded nonnegative quantities required.");
        if(!fit.Attributes.TryGetValue("ship/38",out var capacity)||capacity.UnitId!=9||capacity.Origin=="declared_dogma_default"
            ||!double.IsFinite(capacity.Value)||capacity.Value is <0 or >1e9)
            throw new EngineException("EVE_AMMO_CARGO_CAPACITY","Explicit fitted cargo capacity in cubic meters required.");
        var entries=new List<EveAmmoCargoEntry>();
        foreach(var (typeId,quantity) in quantities.OrderBy(p=>p.Key)){
            var type=store.Read("types",typeId);
            var group=store.Read("groups",type.GetProperty("groupID").GetInt32());
            if(type.GetProperty("groupID").GetInt32() is 86 or 374 or 375)
                throw new EngineException("EVE_AMMO_CARGO_CRYSTAL","Laser crystals require physical inventory identities, not consumable ammunition pools.");
            if(group.GetProperty("categoryID").GetInt32()!=8||!type.TryGetProperty("volume",out var volumeJson)
                ||!volumeJson.TryGetDouble(out var volume)||!double.IsFinite(volume)||volume is <=0 or >1e9||(decimal)volume==0)
                throw new EngineException("EVE_AMMO_CARGO_TYPE","Explicit positive-volume charge type required: "+typeId);
            entries.Add(new(typeId,quantity,volume,(decimal)volume*quantity,PoolKey(typeId)));
        }
        foreach(var (id,weapon) in fit.Weapons){
            if(weapon.Crystal is not null){
                if(!supplies.TryGetValue(id,out var crystalSupply)||crystalSupply is null||crystalSupply.Loaded!=0||crystalSupply.Reserve!=0||crystalSupply.AutomaticReload)
                    throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","A crystal laser has no consumable magazine, private reserve or automatic ammunition reload: "+id);
                continue;
            }
            if(!quantities.ContainsKey(weapon.ChargeTypeId)||!supplies.TryGetValue(id,out var supply)||supply is null||supply.Reserve!=0)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Every weapon needs its loaded charge pool and zero private reserve: "+id);
            var entry=entries.Single(e=>e.TypeId==weapon.ChargeTypeId);
            if(weapon.Reload is null||weapon.Reload.ChargeCubicMeters!=entry.UnitCubicMeters)
                throw new EngineException("EVE_AMMO_CARGO_VOLUME","Fitted charge volume differs from admitted cargo volume: "+id);
        }
        foreach(var (id,bomb) in fit.BombLaunchers){
            if(!quantities.ContainsKey(bomb.ChargeTypeId)||!supplies.TryGetValue(id,out var supply)||supply is null||supply.Reserve!=0||entries.Single(e=>e.TypeId==bomb.ChargeTypeId).UnitCubicMeters!=bomb.ChargeCubicMeters)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Bomb needs its loaded charge pool, matching volume and zero private reserve.");
        }
        foreach(var (id,injector) in fit.CapacitorInjectors){
            if(!quantities.ContainsKey(injector.ChargeTypeId)||!supplies.TryGetValue(id,out var supply)||supply is null||supply.Reserve!=0
                ||entries.Single(e=>e.TypeId==injector.ChargeTypeId).UnitCubicMeters!=injector.Inputs["charge."+id+"/161"].Value)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Injector needs its loaded charge pool, matching volume and zero private reserve.");
        }
        foreach(var (id,repair) in fit.Repairs.Where(p=>NativeAncillaryRepair.Recognized(p.Value.EffectId))){
            if(repair.Ancillary?.ChargeTypeId is not int type||!quantities.ContainsKey(type)||!supplies.TryGetValue(id,out var supply)||supply is null||supply.Reserve!=0
                ||entries.Single(e=>e.TypeId==type).UnitCubicMeters!=fit.Attributes["charge."+id+"/161"].Value)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Ancillary repair needs its fixed fuel pool, matching source volume and zero private reserve.");
        }
        foreach(var (id,burst) in commandBursts??new Dictionary<string,EveCommandBurstInput>())
            if(!quantities.ContainsKey(burst.ChargeTypeId)||!supplies.TryGetValue(id,out var supply)||supply is null||supply.Reserve!=0)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Command burst needs its fixed charge pool and zero private reserve: "+id);
        var podIds=fit.Coverage.Where(c=>c.EffectId==101&&c.Status=="outside_static_projection"
            &&c.Reason==EveBreacherPodLoading.OutputUnavailable&&c.SourceId.StartsWith("module.",StringComparison.Ordinal))
            .Select(c=>c.SourceId["module.".Length..]).Order(StringComparer.Ordinal).ToArray();
        if(!podIds.SequenceEqual((breacherPods?.Keys??Array.Empty<string>()).Order(StringComparer.Ordinal)))
            throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Every online Breacher launcher requires its dedicated source binding, with no unrelated bindings.");
        foreach(var (id,pod) in breacherPods??new Dictionary<string,EveBreacherPodInput>()){
            if(pod is null||pod.ModuleId!=id||pod.Source is null||pod.Source.BuildNumber!=fit.BuildNumber
                ||pod.Source.ArchiveSha256!=fit.SourceSha256)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Breacher cargo source must bind this fitted module and native dataset: "+id);
            EveBreacherPod.Verify(store,pod);
            if(!quantities.ContainsKey(pod.ChargeTypeId)||!supplies.TryGetValue(id,out var supply)||supply is null
                ||supply.Reserve!=0||supply.Loaded<0||supply.Loaded>pod.Parameters.MagazineCapacity)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Breacher needs its fixed pod pool, bounded magazine and zero private reserve: "+id);
            var key="charge."+id+"/161";var entry=entries.Single(e=>e.TypeId==pod.ChargeTypeId);
            if(!pod.Inputs.TryGetValue(key,out var volume)||volume.UnitId!=9||volume.Origin=="declared_dogma_default"
                ||volume.Value!=entry.UnitCubicMeters||!fit.Attributes.TryGetValue(key,out var fittedVolume)
                ||fittedVolume.UnitId!=9||fittedVolume.Origin=="declared_dogma_default"||fittedVolume.Value!=entry.UnitCubicMeters)
                throw new EngineException("EVE_AMMO_CARGO_VOLUME","Source-bound fitted pod volume differs from admitted cargo volume: "+id);
        }
        var defenderIds=fit.Coverage.Where(c=>c.EffectId==103&&c.Status=="outside_static_projection"
            &&c.Reason==EveDefenderStock.InterceptionScope&&c.SourceId.StartsWith("charge.",StringComparison.Ordinal))
            .Select(c=>c.SourceId["charge.".Length..]).Order(StringComparer.Ordinal).ToArray();
        if(!defenderIds.SequenceEqual((defenders?.Keys??Array.Empty<string>()).Order(StringComparer.Ordinal)))
            throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Every online Defender needs its dedicated source binding, with no unrelated bindings.");
        foreach(var (id,defender) in defenders??new Dictionary<string,EveDefenderInput>()){
            if(defender is null||defender.ModuleId!=id||defender.Source is null||defender.Source.BuildNumber!=fit.BuildNumber
                ||defender.Source.ArchiveSha256!=fit.SourceSha256||defender.FitHash!=fit.FitHash)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Defender cargo source must bind this exact fitted module and native dataset: "+id);
            EveDefenderInputs.Verify(store,defender);
            if(!quantities.ContainsKey(defender.ChargeTypeId)||!supplies.TryGetValue(id,out var supply)||supply is null
                ||supply.Reserve!=0||supply.Loaded<0||supply.Loaded>defender.Parameters.MagazineCapacity)
                throw new EngineException("EVE_AMMO_CARGO_SUPPLIES","Defender needs its fixed charge pool, bounded magazine and zero private reserve: "+id);
            var key="charge."+id+"/161";var entry=entries.Single(e=>e.TypeId==defender.ChargeTypeId);
            if(!defender.Inputs.TryGetValue(key,out var volume)||volume.UnitId!=9||volume.Origin=="declared_dogma_default"
                ||volume.Value!=entry.UnitCubicMeters||!fit.Attributes.TryGetValue(key,out var fittedVolume)
                ||fittedVolume.UnitId!=9||fittedVolume.Origin=="declared_dogma_default"||fittedVolume.Value!=entry.UnitCubicMeters)
                throw new EngineException("EVE_AMMO_CARGO_VOLUME","Source-bound Defender volume differs from fitted cargo volume: "+id);
        }
        var used=entries.Sum(e=>e.UsedCubicMeters);
        if(used>(decimal)capacity.Value)throw new EngineException("EVE_AMMO_CARGO_OVERFLOW","Ammunition cargo exceeds fitted hold capacity.");
        return new(capacity,entries,used);
    }
}
