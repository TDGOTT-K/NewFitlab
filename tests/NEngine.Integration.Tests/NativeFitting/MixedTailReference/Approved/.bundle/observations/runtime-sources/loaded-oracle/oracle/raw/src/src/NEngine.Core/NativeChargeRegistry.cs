using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeChargeVariant(EveChargeGraphInput? Input,AbilityState Template)
{
    public EveCommandBurstChargeGraphInput? CommandBurstInput {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public EveChargeGraphPatch Patch=>Input is not null&&CommandBurstInput is null?Input.Patch:
        Input is null&&CommandBurstInput is not null?CommandBurstInput.Patch:throw new EngineException("NATIVE_CHARGE_REGISTRY","Exactly one source kind required.");
    [System.Text.Json.Serialization.JsonIgnore]
    public int ChargeTypeId=>Patch.After.TypeId;
}
public sealed record NativeChargeRegistry(string InitialPoolKey,Dictionary<string,NativeChargeVariant> Variants)
{
    public string Policy {get;init;}=NativeChargeRegistries.RuleVersion;
}

public static class NativeChargeRegistries
{
    public const string RuleVersion="native-charge-registry-v1";
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        if(binding.ChargeVariants is null||binding.ChargeVariants.Count>32)
            throw new EngineException("NATIVE_CHARGE_REGISTRY","Bounded charge registry required.");
        if(binding.AmmoCargo is {} cargo){
            if(cargo.Entries is null||cargo.Capacity is null||cargo.Entries.Count>128||cargo.Entries.Select(e=>e.PoolKey).Distinct(StringComparer.Ordinal).Count()!=cargo.Entries.Count
                ||cargo.Entries.Count!=ship.AmmoCargo.Count||cargo.Entries.Any(e=>e.TypeId<=0||e.PoolKey!=EveAmmoCargo.PoolKey(e.TypeId)||!ship.AmmoCargo.TryGetValue(e.PoolKey,out var count)||count!=e.Quantity
                    ||!double.IsFinite(e.UnitCubicMeters)||e.UnitCubicMeters is <=0 or >1e9||(decimal)e.UnitCubicMeters==0||e.UsedCubicMeters!=e.Quantity*(decimal)e.UnitCubicMeters)
                ||cargo.UsedCubicMeters!=cargo.Entries.Sum(e=>e.UsedCubicMeters))
                throw new EngineException("NATIVE_CHARGE_REGISTRY","Cargo metadata differs from initial inventory.");
            var capacity=binding.Snapshot.EvaluateBase(binding.Snapshot.Source).GetValueOrDefault("ship/38");
            if(capacity is null||capacity.UnitId!=9||Wire.Hash(capacity)!=Wire.Hash(cargo.Capacity)||cargo.UsedCubicMeters>(decimal)capacity.Value)
                throw new EngineException("NATIVE_CHARGE_REGISTRY","Cargo capacity differs from native fitting.");
        }else if(binding.ChargeVariants.Count!=0)throw new EngineException("NATIVE_CHARGE_REGISTRY","Charge exchanges require typed cargo volume metadata.");
        if(binding.ChargeVariants.Count==0)return;
        var baseline=binding.Snapshot.EvaluateBase(binding.Snapshot.Source);
        foreach(var (id,registry) in binding.ChargeVariants){
            var current=ship.Abilities.SingleOrDefault(a=>a.Id==id);
            if(current is null||registry is null||registry.Variants is null||registry.Variants.Count is <1 or >16
                ||registry.InitialPoolKey!=current.ReloadSettings?.CargoKey||!registry.Variants.ContainsKey(registry.InitialPoolKey))
                throw new EngineException("NATIVE_CHARGE_REGISTRY","Initial weapon and charge registry differ.");
            if(registry.Policy!=(binding.CommandBursts.ContainsKey(id)?NativeBurstChargeVariants.Policy:RuleVersion))
                throw new EngineException("NATIVE_CHARGE_REGISTRY","Source kind and registry policy differ.");
            foreach(var (key,variant) in registry.Variants){
                if(binding.CommandBursts.ContainsKey(id)) { NativeBurstChargeVariants.Validate(binding,ship,current,registry,key,variant);continue; }
                if(variant?.CommandBurstInput is not null)throw new EngineException("NATIVE_CHARGE_REGISTRY","Burst input on conventional weapon.");
                if(variant is null||variant.Input is null||variant.Input.Patch is null||variant.Input.AfterWeapon is null||variant.Template is null||variant.Template.AmmoConsumedByPool is null||!ship.AmmoCargo.ContainsKey(key)
                    ||variant.Input.Source!=binding.Snapshot.Source||variant.Input.BaseFitHash!=binding.Snapshot.FitHash
                    ||variant.Input.Patch.ChargeId!="charge."+id||variant.Template.Id!=id||variant.Template.ReloadSettings?.CargoKey!=key
                    ||key!=EveAmmoCargo.PoolKey(variant.Input.AfterWeapon.ChargeTypeId)||variant.Input.Patch.After.TypeId!=variant.Input.AfterWeapon.ChargeTypeId||variant.Template.Mechanism!=current.Mechanism
                    ||variant.Template.Ammo!=0||variant.Template.Active||variant.Template.ReadyAtUs!=0||variant.Template.Activations!=0
                    ||variant.Template.AmmoConsumedByPool.Count!=0||Wire.Hash(variant.Template.Reload)!=Wire.Hash(new ReloadState()))
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Charge variant identity, source or empty template is invalid.");
                var graph=EveChargeGraph.Apply(binding.Snapshot.Graph,variant.Input.Patch);
                if(NativeAutoTargeting.Group(variant.Input.Patch.After.GroupId)||current.AutoTargetingPolicy is not null||variant.Template.AutoTargetingPolicy is not null)
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Automatic acquisition cannot be flattened into an ordinary charge exchange.");
                if(!variant.Input.Patch.After.Attributes.TryGetValue(161,out var volume)||volume.Value!=binding.AmmoCargo!.Entries.Single(e=>e.PoolKey==key).UnitCubicMeters)
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Charge variant volume differs from its cargo pool.");
                var template=variant.Template;
                var normalized=template with{Damage=current.Damage,CycleUs=current.CycleUs,CapacitorCost=current.CapacitorCost,Range=current.Range,
                    Turret=current.Turret,Vorton=current.Vorton,MissileApplication=current.MissileApplication,MissileSpeed=current.MissileSpeed,MissileHp=current.MissileHp,MissileSignatureRadiusMeters=current.MissileSignatureRadiusMeters,
                    FlightLifetimeUs=current.FlightLifetimeUs,DamageProfile=current.DamageProfile,ReloadSettings=current.ReloadSettings};
                if(Wire.Hash(normalized)!=Wire.Hash(current with{Ammo=0}))throw new EngineException("NATIVE_CHARGE_REGISTRY","Variant changed unrelated ability state.");
                var projected=ship with{Abilities=ship.Abilities.Select(a=>a.Id==id?variant.Template:a).ToList()};
                var evaluator=new DogmaEvaluator(graph);evaluator.EvaluateAll();
                foreach(var attribute in binding.Snapshot.EvaluationKeys){var slash=attribute.LastIndexOf('/');evaluator.Evaluate(attribute[..slash],int.Parse(attribute[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
                NativeActivationCostGraph.Evaluate(binding,evaluator);NativeWeaponOutputGraph.Evaluate(projected,evaluator);NativeVorton.Evaluate(projected,evaluator);
                foreach(var field in NativeWeaponGraph.Bindings(projected))evaluator.Evaluate(field.ItemId,field.AttributeId);
                var traces=evaluator.Traces();
                if(baseline.Keys.Union(traces.Keys).Where(k=>!k.StartsWith("module."+id+"/",StringComparison.Ordinal)&&!k.StartsWith("charge."+id+"/",StringComparison.Ordinal))
                    .Any(k=>Wire.Hash(baseline.GetValueOrDefault(k))!=Wire.Hash(traces.GetValueOrDefault(k))))
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Variant changes attributes outside its weapon and charge.");
                NativeWeaponGraph.Validate(projected,traces);NativeWeaponOutputGraph.Validate(projected,traces);NativeVorton.Validate(binding,projected,traces,graph);
                var cost=binding.ActivationCosts.GetValueOrDefault(id)??throw new EngineException("NATIVE_CHARGE_REGISTRY","Missing activation metadata.");
                if(!traces.TryGetValue("module."+id+"/"+cost.AttributeId,out var payment)||payment.Value!=variant.Template.CapacitorCost)
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Charge activation payment differs from its graph.");
                double Read(string prefix,int attribute,int? unit){var value=evaluator.Evaluate(prefix+id,attribute);if(value.UnitId!=unit||!double.IsFinite(value.Value)||value.Value<0)throw new EngineException("NATIVE_CHARGE_REGISTRY","Invalid charge input unit or value.");return value.Value;}
                var magazine=EveReload.MagazineCharges(Read("module.",38,9),Read("charge.",161,9));
                if(template.ReloadSettings!.Capacity!=magazine||template.ReloadSettings.DurationUs!=checked((long)Math.Round(Read("module.",1795,101)*1000))
                    ||template.ReloadSettings.Automatic!=current.ReloadSettings!.Automatic||template.AmmoPerActivation!=Read("module.",56,null))
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Charge magazine or reload differs from native inputs.");
                if(template.Turret is {} turret&&turret.SignatureResolutionMeters!=Read("module.",620,1)
                    ||template.MissileApplication is {} missile&&(template.MissileHp!=Read("charge.",9,113)||template.MissileSignatureRadiusMeters!=Read("charge.",552,1)||missile.ReductionExponent!=Read("charge.",1353,null)
                        // Nominal path uses the native unrounded duration; the simulation deadline is separately rounded to microseconds.
                        ||template.Range!=Read("charge.",37,11)*(Read("charge.",281,101)/1000)))
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Charge application or projectile durability differs from native inputs.");
                if(key==registry.InitialPoolKey&&Wire.Hash(variant.Template)!=Wire.Hash(current with{Ammo=0}))
                    throw new EngineException("NATIVE_CHARGE_REGISTRY","Initial charge template differs from the actual weapon.");
            }
        }
    }
}
