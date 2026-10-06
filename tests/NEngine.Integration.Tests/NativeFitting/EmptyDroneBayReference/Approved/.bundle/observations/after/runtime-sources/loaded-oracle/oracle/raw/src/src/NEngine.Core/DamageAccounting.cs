namespace NEngine.Core;

public sealed record DamageRequestReceipt(long Sequence,string SourceId,string CauseId,double Amount);
public sealed record DamageBatchReceipt(long TimeUs,long ResolutionSequence,string TargetId,string DefenseKind,
    IReadOnlyList<DamageRequestReceipt> Requests,double Requested,double Adjusted,double ModeReduction,
    double ResistanceReduction,double OverkillRaw,double AppliedHitpoints)
{ public double BreacherProtection {get;init;} }
public sealed record TargetDamageTotal(string TargetId,int Batches,double Requested,double Adjusted,double ModeReduction,
    double ResistanceReduction,double OverkillRaw,double AppliedHitpoints,double? ReceivedHpPerSecond)
{ public double BreacherProtection {get;init;} }
public sealed record DamageAccountingReport(string Version,long StartSequenceExclusive,long EndSequenceInclusive,long StartUs,long EndUs,
    string EventHash,IReadOnlyList<DamageBatchReceipt> Batches,IReadOnlyList<TargetDamageTotal> Targets,
    IReadOnlyDictionary<string,int> ProjectileEvents,
    string Scope="recorded_damage_pipeline_not_counterfactual_prevention_or_net_hp_change");

/// <summary>Reads complete contiguous event segments; does not reroll, mutate the world, or invent causal credit.</summary>
public static class DamageAccounting
{
    public const string Version="damage-ledger-v2";
    static void Require(bool value){if(!value)throw new EngineException("DAMAGE_ACCOUNTING","Incomplete or inconsistent damage event segment.");}
    static double Finite(double value){Require(double.IsFinite(value));return value;}
    static double Amount(CombatEvent e){Require(e.Amount is >=0);return Finite(e.Amount!.Value);}
    static void Near(double a,double b)=>Require(double.IsFinite(a)&&double.IsFinite(b)&&Math.Abs(a-b)<=1e-8*Math.Max(1,Math.Max(Math.Abs(a),Math.Abs(b))));
    static void VectorNear(DamageVector a,DamageVector b){a.Validate();b.Validate();Near(a.Em,b.Em);Near(a.Explosive,b.Explosive);Near(a.Kinetic,b.Kinetic);Near(a.Thermal,b.Thermal);}

    static double VerifyLayered(LayeredDamageResult result)
    {
        Require(result.RuleVersion==LayeredDamage.RuleVersion&&result.Layers.Count==3);
        var before=result.Defense with{Layers=result.Defense.Layers.Select((l,i)=>l with{Hitpoints=result.Layers[i].Before}).ToList()};
        var recomputed=LayeredDamage.Apply(before,result.Incoming);
        Require(Wire.Hash(recomputed.Layers)==Wire.Hash(result.Layers)&&Wire.Hash(recomputed.Defense)==Wire.Hash(result.Defense));
        VectorNear(recomputed.OverkillRaw,result.OverkillRaw);
        return result.AppliedHitpoints;
    }

    public static DamageAccountingReport Analyze(IReadOnlyList<CombatEvent> events,long startSequence,long endSequence,long startUs,long endUs)
    {
        Require(startSequence>=0&&endSequence>=startSequence&&startUs>=0&&endUs>=startUs);
        var sequence=startSequence;var time=startUs;var batches=new List<DamageBatchReceipt>();
        var pending=new List<DamageRequestReceipt>();string? target=null;long batchTime=0;double? adjusted=null;
        var projectileKinds=new[]{"MissileLaunched","ProjectileDestroyed","MissileExpired","MissileTargetLost","MissileImpacted"};
        var projectiles=projectileKinds.ToDictionary(k=>k,_=>0,StringComparer.Ordinal);
        foreach(var e in events){
            Require(e.Sequence==sequence+1&&e.TimeUs>=time&&e.TimeUs<=endUs);sequence=e.Sequence;time=e.TimeUs;
            if(e.Kind=="BreacherTickResolved"){
                Require(pending.Count==0&&e.BreacherTick is not null&&e.SourceId is not null&&e.TargetId is not null&&e.CauseId is not null);
                var t=e.BreacherTick!;var r=t.Damage;
                Require(t.Sequence==e.Sequence&&t.TimeUs==e.TimeUs&&t.SourceId==e.SourceId&&t.TargetId==e.TargetId&&t.ActivationId==e.CauseId&&r.RuleVersion==BreacherDamage.RuleVersion
                    &&t.ReceiverTrace.Key=="ship/6255"&&t.ReceiverTrace.Value==r.ReceiverMultiplier&&r.Layers.Count is 0 or 3);
                var before=r.Defense with{Layers=r.Defense.Layers.Select((l,i)=>l with{Hitpoints=r.Layers.Count==0?l.Hitpoints:r.Layers[i].Before}).ToList()};
                Require(Wire.Hash(BreacherDamage.Apply(before,r.RequestedHitpoints,r.ReceiverMultiplier))==Wire.Hash(r));
                Near(r.AppliedHitpoints,Amount(e));
                batches.Add(new(e.TimeUs,e.Sequence,e.TargetId!,"breacher_hp_only",[new(e.Sequence,e.SourceId!,e.CauseId!,r.RequestedHitpoints)],
                    r.RequestedHitpoints,r.RequestedHitpoints*r.ReceiverMultiplier,0,0,r.OverkillHitpoints,r.AppliedHitpoints){BreacherProtection=r.ProtectedHitpoints});
                continue;
            }
            if(projectiles.ContainsKey(e.Kind))projectiles[e.Kind]++;
            if(e.Kind=="DamageRequested"){
                Require(adjusted is null&&!string.IsNullOrWhiteSpace(e.TargetId)&&!string.IsNullOrWhiteSpace(e.SourceId)&&!string.IsNullOrWhiteSpace(e.CauseId));
                if(pending.Count==0){target=e.TargetId;batchTime=e.TimeUs;}else Require(target==e.TargetId&&batchTime==e.TimeUs);
                pending.Add(new(e.Sequence,e.SourceId!,e.CauseId!,Amount(e)));continue;
            }
            if(e.Kind=="DamageAdjusted"){
                Require(pending.Count>0&&adjusted is null&&e.TargetId==target&&e.TimeUs==batchTime);adjusted=Amount(e);continue;
            }
            if(e.Kind is not ("HitpointsChanged" or "LayeredDamageResolved" or "FighterDamageResolved")){
                // Damage requests, adjustment and resolution are an atomic batch in the current event contract.
                Require(pending.Count==0);continue;
            }
            Require(pending.Count>0&&adjusted is not null&&e.TargetId==target&&e.TimeUs==batchTime);
            var hp=Amount(e);double overkill;string kind;
            if(e.Kind=="LayeredDamageResolved"){
                Require(e.LayeredDamage is not null);var result=e.LayeredDamage!;
                Near(result.Incoming.Total,adjusted!.Value);Near(VerifyLayered(result),hp);overkill=result.OverkillRaw.Total;kind="layered";
            }else if(e.Kind=="FighterDamageResolved"){
                Require(e.FighterDamage is not null);var result=e.FighterDamage!;
                Require(result.SquadronId==target&&result.TimeUs==e.TimeUs&&result.Sequence==e.Sequence);
                Near(result.Incoming.Total,adjusted!.Value);var remaining=result.Incoming;double total=0;
                foreach(var hit in result.Hits){VectorNear(hit.Damage.Incoming,remaining);total+=VerifyLayered(hit.Damage);remaining=hit.Damage.OverkillRaw;}
                VectorNear(remaining,result.OverkillRaw);Near(total,hp);overkill=result.OverkillRaw.Total;kind="fighter_members";
            }else{
                Require(hp<=adjusted!.Value);overkill=adjusted.Value-hp;kind="scalar";
            }
            var requested=Finite(pending.Sum(r=>r.Amount));var incoming=adjusted!.Value;
            batches.Add(new(batchTime,e.Sequence,target!,kind,pending.ToArray(),requested,incoming,Finite(requested-incoming),
                Finite(incoming-overkill-hp),overkill,hp));
            pending.Clear();adjusted=null;target=null;
        }
        Require(sequence==endSequence&&pending.Count==0);
        var duration=(endUs-startUs)/1e6;
        var totals=batches.GroupBy(b=>b.TargetId).OrderBy(g=>g.Key,StringComparer.Ordinal).Select(g=>new TargetDamageTotal(g.Key,g.Count(),
            Finite(g.Sum(b=>b.Requested)),Finite(g.Sum(b=>b.Adjusted)),Finite(g.Sum(b=>b.ModeReduction)),Finite(g.Sum(b=>b.ResistanceReduction)),
            Finite(g.Sum(b=>b.OverkillRaw)),Finite(g.Sum(b=>b.AppliedHitpoints)),duration==0?null:Finite(g.Sum(b=>b.AppliedHitpoints)/duration)){BreacherProtection=Finite(g.Sum(b=>b.BreacherProtection))}).ToArray();
        return new(Version,startSequence,endSequence,startUs,endUs,Wire.Hash(events),batches,totals,projectiles);
    }
}
