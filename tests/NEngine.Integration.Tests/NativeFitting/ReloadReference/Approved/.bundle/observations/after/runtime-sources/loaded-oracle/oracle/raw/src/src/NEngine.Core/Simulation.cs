using System.Text.Json;

namespace NEngine.Core;

/// <summary>Synthetic teaching profile, not EVE rules. Fixed 100ms motion upper bound, 1s decisions.</summary>
public sealed partial class Simulation
{
    public const string EngineVersion = "0.398.0-burst.projector1";
    public const long DecisionIntervalUs = 1_000_000;
    public const long MotionStepUs = 100_000;
    public WorldState World { get; }
    public List<CombatEvent> Events { get; } = [];
    public SimulationBudget Budget { get; }
    public int EmittedEvents { get; private set; }
    public int ProcessedBoundaries { get; private set; }
    public bool BudgetExhausted { get; private set; }
    private readonly IReadOnlyDictionary<string, IController> controllers;
    private readonly CapabilityReuse? capabilityReuse;
    internal RecordedDecisionReplay? DecisionReplay {get;init;}
    private readonly Func<WorldState,string,CapabilitySnapshot>? capabilityQuery;
    public Simulation(WorldState world, IReadOnlyDictionary<string, IController> controllers,bool reuseCapabilities=false,SimulationBudget? budget=null)
        :this(world,controllers,reuseCapabilities,false,budget) { }
    internal Simulation(WorldState world,IReadOnlyDictionary<string,IController> controllers,bool reuseCapabilities,bool reuseSyntheticCapabilities,SimulationBudget? budget=null)
    {
        Budget=budget??new();Budget.Validate();
        World=world;this.controllers=controllers;
        if(ModeEventHistory.Required(world)&&world.ModeEventJournal is null){
            if(world.TimeUs!=0||world.EventSequence!=0)throw new EngineException("MODE_EVENT_HISTORY","Cannot invent missing historical mode events.");
            world.ModeEventJournal=new();
        }
        if(reuseCapabilities){
            capabilityReuse=new();
            capabilityQuery=(w,id)=>reuseSyntheticCapabilities||w.FittingGraphs.ContainsKey(id)?capabilityReuse.Query(w,id):EffectSystem.Query(w,id);
        }
    }

    public void RunUntil(long endUs)
    {
        if(BudgetExhausted)throw new EngineException("SIMULATION_ABORTED","Budget exhaustion invalidated this simulation instance; discard its partial world.");
        using var profile = PerformanceProbe.Measure("simulation.run");
        if(World.TimeLimitUs is long limit&&endUs>limit)throw new EngineException("SCENARIO_TIME_LIMIT","Requested run exceeds the input snapshot validity horizon.");
        if (endUs < World.TimeUs || endUs > 3600_000_000L) throw new EngineException("TIME_RANGE", "End must be between now and one hour.");
        if (endUs % DecisionIntervalUs != 0) throw new EngineException("TIME_ALIGNMENT", "Public checkpoints require whole decision-second boundaries.");
        while (true)
        {
            if(ProcessedBoundaries>=Budget.MaximumBoundaries)Exhaust("SIMULATION_BOUNDARY_BUDGET");
            ProcessedBoundaries++;
            Boundary();
            if (World.TimeUs == endUs) return;
            var next = Math.Min(endUs, checked(World.TimeUs + MotionStepUs));
            next = Math.Min(next, World.NextDecisionUs);
            foreach(var p in World.StasisProbes.Where(p=>!StasisProbes.Ended(p)&&p.DetonateAtUs>World.TimeUs))next=Math.Min(next,p.DetonateAtUs);
            foreach(var p in World.BurstProjectorShots){if(p.Status=="pending"&&p.ResolveAtUs>World.TimeUs)next=Math.Min(next,p.ResolveAtUs);if(p.Status=="resolved"&&p.ExpiresAtUs>World.TimeUs)next=Math.Min(next,p.ExpiresAtUs.Value);}
            foreach(var p in World.WarpProbes.Where(p=>!WarpProbes.Ended(p)&&p.ExpiresAtUs>World.TimeUs))next=Math.Min(next,p.ExpiresAtUs);
            foreach(var p in World.ProbeEntities.Where(p=>p.Life.ReturnedAtUs is null&&p.UnresolvedReason is null&&p.Life.ExpiresAtUs>World.TimeUs))next=Math.Min(next,p.Life.ExpiresAtUs);
            if(World.Ships.Any(s=>DroneSystem.InSpace(s)&&s.Navigation?.Status=="active"))
                next=Math.Min(next,checked((World.TimeUs/NavigationSystem.SampleIntervalUs+1)*NavigationSystem.SampleIntervalUs));
            foreach(var repair in World.NaniteRepairs.Where(j=>j.Status=="pending"&&j.DueAtUs>World.TimeUs))next=Math.Min(next,repair.DueAtUs);
            foreach(var collection in World.CollectionCycles.Where(c=>c.Status=="pending"&&c.DueAtUs>World.TimeUs))next=Math.Min(next,collection.DueAtUs);
            next = MiningSurvey.Next(World,Interdiction.Next(World,SpatialTransit.Next(World,next)));
            foreach(var s in World.Ships.Where(s=>s.Observatory?.Life is not null)){
                var r=s.Observatory!;if(Observatories.NextPulseAt(r.Plan.Input.Settings,r.Life!) is long pulse&&pulse>World.TimeUs)next=Math.Min(next,pulse);
                var expiry=r.Life!.DeployedAtUs+r.Plan.Input.Settings.LifetimeUs;if(expiry>World.TimeUs)next=Math.Min(next,expiry);
            }
            foreach(var jump in World.ShipJumps.Where(j=>j.Status=="preparing"&&j.DueAtUs>World.TimeUs))next=Math.Min(next,jump.DueAtUs);
            foreach(var jump in World.ShipJumps.Where(j=>CapitalMicroJump.Field(j.Settings)&&j.Status=="completed")){
                var expiry=checked(jump.EndedAtUs!.Value+jump.Settings.Group!.PostJumpScrambleUs);
                if(expiry>World.TimeUs)next=Math.Min(next,expiry);
            }
            foreach(var cycle in CycleModeRuntime.All(World).Where(c=>c.Status=="active"&&c.DueAtUs>World.TimeUs))next=Math.Min(next,cycle.DueAtUs);
            foreach(var cycle in World.ReactiveArmorCycles.Where(c=>c.Status=="pending"&&c.DueAtUs>World.TimeUs))next=Math.Min(next,cycle.DueAtUs);
            foreach(var jump in World.FighterJumps.Where(j=>j.Status=="preparing"&&j.DueAtUs>World.TimeUs))next=Math.Min(next,jump.DueAtUs);
            foreach(var c in World.WeaponHeatCycles.Where(c=>c.Status=="pending"&&c.DueAtUs>World.TimeUs))next=Math.Min(next,c.DueAtUs);
            foreach(var (_,a) in NativeEmergencyHull.Pending(World).Where(p=>p.Ability.ReadyAtUs>World.TimeUs))next=Math.Min(next,a.ReadyAtUs);
            foreach(var (_,a) in NativeBreachControl.Pending(World).Where(p=>p.Ability.ReadyAtUs>World.TimeUs))next=Math.Min(next,a.ReadyAtUs);
            foreach(var a in World.BreacherAttachments.Where(a=>a.Status=="active"&&a.ExpiresAtUs>World.TimeUs))next=Math.Min(next,a.ExpiresAtUs);
            foreach(var (id,clock) in World.BreacherClocks.Where(p=>p.Value.NextTickAtUs>World.TimeUs&&World.BreacherAttachments.Any(a=>a.TargetId==p.Key&&a.Status=="active")))next=Math.Min(next,clock.NextTickAtUs);
            foreach(var a in World.Ships.Where(s=>DroneSystem.InSpace(s)).SelectMany(s=>s.Abilities).Where(a=>a.Reload.DueAtUs>World.TimeUs))
                next=Math.Min(next,a.Reload.DueAtUs!.Value);
            foreach(var change in World.ChargeChanges.Where(c=>c.Status=="pending"&&c.DueAtUs>World.TimeUs))next=Math.Min(next,change.DueAtUs);
            foreach(var ship in World.Ships)if(ship.CrystalLedger is {} crystalLedger)foreach(var pending in crystalLedger.Schedule.Pending.Values.Where(p=>p.DueAtUs>World.TimeUs))next=Math.Min(next,pending.DueAtUs);
            foreach(var change in World.ScriptChanges.Where(c=>c.Status=="pending"&&c.DueAtUs>World.TimeUs))next=Math.Min(next,change.DueAtUs);
            foreach(var bomb in World.Bombs.Where(b=>b.Status=="inFlight"&&b.DetonateAtUs>World.TimeUs))next=Math.Min(next,bomb.DetonateAtUs);
            foreach(var ship in World.Ships.Where(DroneSystem.InSpace))foreach(var a in ship.Abilities.Where(a=>a.ReadyAtUs>World.TimeUs&&a.ReloadSettings?.Automatic==true&&a.Activations>0))
                if(NativeBomb.Source(World,ship,a) is not null||NativeDefender.Is(a)||NativeAncillaryRepair.StoppedReload(a))next=Math.Min(next,a.ReadyAtUs);
            foreach(var transport in World.TransportDoomsdayShots){
                foreach(var due in new[]{transport.Status=="pending"?transport.Plan.ExperimentalResolveAtUs:0,transport.ImmobileUntilUs,transport.RestrictedUntilUs}.Concat(transport.Receivers.Select(r=>r.WarpRestrictedUntilUs??0)))if(due>World.TimeUs)next=Math.Min(next,due);
            }
            foreach(var beam in World.BeamDoomsdayShots){
                var pulse=beam.Status=="pending"?PeriodicPulseSchedule.Next(beam.Plan.FirstAtUs,beam.Plan.IntervalUs,beam.Plan.EndExclusiveUs,beam.PulsesIssued):null;
                foreach(var due in new[]{pulse??0,beam.Status=="pending"?beam.Plan.EndExclusiveUs:0,beam.ImmobileUntilUs,beam.RestrictedUntilUs})if(due>World.TimeUs)next=Math.Min(next,due);
            }
            foreach(var shot in World.DoomsdayShots){foreach(var due in new[]{shot.Status=="pending"?shot.DueAtUs:0,shot.ImmobileUntilUs,shot.RestrictedUntilUs})if(due>World.TimeUs)next=Math.Min(next,due);}
            foreach(var repair in World.Repairs.Where(r=>r.Status=="pending"&&r.DueAtUs>World.TimeUs))next=Math.Min(next,repair.DueAtUs);
            foreach(var service in World.FighterServices.Where(s=>s.Status=="pending"&&s.DueAtUs>World.TimeUs))next=Math.Min(next,service.DueAtUs);
            foreach (var a in World.Ships.Where(s => DroneSystem.InSpace(s)).SelectMany(s => s.Abilities).Where(a => a.Active && ActivationScheduling.Due(a) > World.TimeUs))
                next = Math.Min(next, ActivationScheduling.Due(a));
            foreach (var missile in World.Missiles.Where(m => m.Status == "inFlight" && m.ExpiresAtUs > World.TimeUs))
                next = Math.Min(next, missile.ExpiresAtUs);
            foreach (var effect in World.Effects.Where(e => e.Status == "active" && e.ExpiresAtUs > World.TimeUs))
                next = Math.Min(next, effect.ExpiresAtUs);
            foreach (var readyAt in World.Ships.Where(s => DroneSystem.InSpace(s)).SelectMany(s => s.Locks.Values).Where(t => t > World.TimeUs))
                next = Math.Min(next, readyAt);
            Advance(next);
        }
    }
    private void ResolveInterdictionFields(){
        foreach(var f in World.InterdictionFields.OrderBy(f=>f.Plan.Id,StringComparer.Ordinal)){
            if(f.Status=="scheduled"&&World.TimeUs>=f.Plan.StartsAtUs){f.Status="active";f.StartSequence=Emit(CombatEventKind.InterdictionFieldStarted,entity:f.Plan.Id,reason:Interdiction.RuleVersion).Sequence;Events[^1]=Events[^1] with{InterdictionField=Wire.Clone(f)};}
            if(f.Status=="active"&&World.TimeUs>=f.Plan.EndsAtUs){f.Status="expired";f.EndSequence=Emit(CombatEventKind.InterdictionFieldExpired,entity:f.Plan.Id,reason:Interdiction.RuleVersion).Sequence;Events[^1]=Events[^1] with{InterdictionField=Wire.Clone(f)};}
        }
    }
    private void ResolveSpatialTransit()
    {
        foreach(var trip in World.SpatialTrips.Where(t=>t.Status=="scheduled"&&t.Plan.DepartAtUs==World.TimeUs||t.Status=="inTransit"&&t.ArrivalUs==World.TimeUs)
            .OrderBy(t=>t.Plan.Id,StringComparer.Ordinal)){
            var ship=World.Ships.Single(s=>s.Id==trip.Plan.ShipId);
            if(trip.Status=="scheduled"){
                if(ship.Destroyed){trip.Status="cancelled";trip.ResolutionSequence=Emit(CombatEventKind.SpatialTripCancelled,ship.Id,entity:trip.Plan.Id,reason:"SOURCE_DESTROYED").Sequence;Events[^1]=Events[^1] with{SpatialTrip=Wire.Clone(trip)};continue;}
                if(Doomsdays.Restricted(World,ship.Id)){trip.Status="cancelled";trip.ResolutionSequence=Emit(CombatEventKind.SpatialTripCancelled,ship.Id,entity:trip.Plan.Id,reason:"DOOMSDAY_DEPARTURE_CLOAK_BLOCKED").Sequence;Events[^1]=Events[^1] with{SpatialTrip=Wire.Clone(trip)};continue;}
                if(CapitalMicroJump.WarpRestriction(World,ship.Id,World.TimeUs,World.EventSequence+1) is not null){trip.Status="cancelled";trip.ResolutionSequence=Emit(CombatEventKind.SpatialTripCancelled,ship.Id,entity:trip.Plan.Id,reason:"CAPITAL_POSTJUMP_WARP_BLOCKED").Sequence;Events[^1]=Events[^1] with{SpatialTrip=Wire.Clone(trip)};continue;}
                if(TransportDoomsdays.WarpRestriction(World,ship.Id,World.TimeUs,World.EventSequence+1) is not null){trip.Status="cancelled";trip.ResolutionSequence=Emit(CombatEventKind.SpatialTripCancelled,ship.Id,entity:trip.Plan.Id,reason:"TRANSPORT_RECEIVER_WARP_BLOCKED").Sequence;Events[^1]=Events[^1] with{SpatialTrip=Wire.Clone(trip)};continue;}
                if(WarpPayment.Enabled(trip.Plan)){
                    if(trip.Plan.PartialRoute is {} route&&ship.Position!=route.DeparturePosition)throw new EngineException("PARTIAL_WARP_DEPARTURE","Local departure position differs from the bound route.");
                    ResourceSystem.Materialize(ship,World.TimeUs);
                    var sample=trip.Plan.NativePayment?NativeWarpPayment.Sample(World,ship.Id,World.EventSequence+1):null;
                    var payment=WarpPayment.Describe(trip.Plan,ship.Capacitor,World.EventSequence+1,sample);
                    var travel=trip.Plan.NativeTravelDistanceMeters is not null&&(payment.Paid||trip.Plan.PartialRoute is null)?NativeWarpTravel.Sample(World,trip.Plan,World.EventSequence+1,payment:payment):null;
                    trip.Payment=payment;trip.Travel=travel;trip.Endpoint=PartialWarp.Endpoint(trip.Plan,payment);
                    if(!payment.Paid){
                        trip.Status="rejected";trip.ResolutionSequence=Emit(CombatEventKind.WarpPaymentRejected,ship.Id,entity:trip.Plan.Id,reason:PartialWarp.Rejection(trip.Plan,payment)).Sequence;
                        Events[^1]=Events[^1] with{WarpPayment=Wire.Clone(payment),SpatialTrip=Wire.Clone(trip)};continue;
                    }
                    if(ship.CapacitorRecharge is not null)ResourceSystem.SetCapacitor(ship,payment.AfterGJ,World.TimeUs);else ship.Capacitor=payment.AfterGJ;
                    Emit(CombatEventKind.WarpPaid,ship.Id,entity:trip.Plan.Id,amount:payment.Budget.ProjectedSpentGJ,reason:WarpPayment.RuleVersion);
                    Events[^1]=Events[^1] with{WarpPayment=Wire.Clone(payment)};
                }
                trip.DeparturePosition=ship.Position;trip.Status="inTransit";ship.SpatialPresence="inTransit";
                if(CarriedEntities.Carrier(ship))trip.CarrierTransit=CarriedEntities.Capture(World,ship);
                trip.DepartureSequence=Emit(CombatEventKind.SpatialDeparture,ship.Id,entity:trip.Plan.Id,reason:SpatialTransit.RuleVersion).Sequence;
                Events[^1]=Events[^1] with{SpatialTrip=Wire.Clone(trip)};
                DepartCarriedEntities(ship,trip);
                ClearNavigation(ship,"SOURCE_NOT_IN_SPACE");ship.CommandedVelocity=Vec3.Zero;MotionSystem.Stop(ship,World.TimeUs);
                foreach(var a in ship.Abilities){a.Active=false;a.Retry=null;ResetSpool(ship,a,"SOURCE_NOT_IN_SPACE");}
                ResolveReactiveArmorCycles(ship.Id);
            }else{
                trip.Status="arrived";ship.SpatialPresence="local";ship.Position=trip.ArrivalPosition;ship.CommandedVelocity=Vec3.Zero;MotionSystem.Stop(ship,World.TimeUs);
                trip.ResolutionSequence=Emit(CombatEventKind.SpatialArrival,ship.Id,entity:trip.Plan.Id,reason:SpatialTransit.RuleVersion).Sequence;
                Events[^1]=Events[^1] with{SpatialTrip=Wire.Clone(trip)};
                EndCarriedTransit(ship,trip);
            }
        }
    }
    private HashSet<string>? pendingRenewalEffects;

    private void Boundary()
    {
        var firstEvent=Events.Count;
        LockLifecycles.Seed(World);
        ExpireObservatories();
        ReconcileJumpCloaks();
        ReconcileCloaks();
        ResolveInterdictionFields();
        // Already scheduled departures/arrivals define which entities exist for renewal.
        // Newly eligible warp requests are evaluated below, against settled effects.
        ResolveSpatialTransit();
        ResolveProbes();ExpireWarpProbes();ResolveStasisProbes();
        var dueHeat=WeaponOverload.Due(World).ToArray();
        foreach(var c in dueHeat)FinishHeatCycle(c,false);
        ResolveThermalDamage(dueHeat);
        foreach(var (ship,a) in NativeEmergencyHull.Pending(World).Where(p=>p.Ability.ReadyAtUs<=World.TimeUs).ToArray())BurnModule(ship,a.Id,NativeEmergencyHull.Policy);
        foreach(var (ship,a) in NativeBreachControl.Pending(World).Where(p=>p.Ability.ReadyAtUs<=World.TimeUs).ToArray())BurnModule(ship,a.Id,NativeBreachControl.Policy);
        foreach(var c in WeaponOverload.Cancelled(World))FinishHeatCycle(c,true);
        WeaponOverload.Select(World);
        ResolveReactiveArmorCycles();
        ResolveBurstProjectors();
        var reactiveRenewals=World.Ships.Where(DroneSystem.InSpace).SelectMany(s=>s.Abilities
            .Where(a=>NativeReactiveArmor.Is(a)&&a.Active&&a.Activations>0&&ActivationScheduling.Due(a)<=World.TimeUs)
            .Select(a=>(s.Id,a.Id))).ToHashSet();
        if(reactiveRenewals.Count>0){ReconcileEffectsAndLocks();ActivateDueAbilities(reactiveRenewals);}
        RenewInterdictionEmitters();
        capabilityReuse?.Prune(World);
        if(World.BastionCycles.Count+World.CycleModes.Count>50000)throw new EngineException("SIMULATION_BUDGET","Bastion cycle history exceeds the prototype budget.");
        var bastionRenewals=ResolvePaidModes();
        if(bastionRenewals.Count>0)ActivateDueAbilities(bastionRenewals);
        if (World.EventSequence > 200000 || World.Missiles.Count > 50000 || World.Commands.Count > 100000 || World.Effects.Count > 50000 || World.Repairs.Count>50000 || World.Bombs.Count>50000||World.FighterJumps.Count>50000||World.ShipJumps.Count>50000||World.FighterActivations.Count>50000||World.FighterDamageHistory.Count>50000||World.FighterServices.Count>50000)
            throw new EngineException("SIMULATION_BUDGET", "Run exceeds prototype budget; no complete result was produced.");
        if(World.BreacherAttachments.Count>50000||World.BreacherTicks.Count>100000)throw new EngineException("BREACHER_HISTORY_BUDGET","Bounded attachment and tick history required.");
        var renewals=World.Ships.Where(DroneSystem.InSpace).SelectMany(ship=>ship.Abilities
            .Where(a=>a.Active&&a.Activations>0&&ActivationScheduling.Due(a)<=World.TimeUs
                &&(a.Mechanism is "effect" or "selfEffect" or "commandBurst" or "phenomena")&&!a.Effects.Any(e=>e.Emitter is not null))
            .Select(a=>(Ship:ship.Id,Ability:a.Id))).ToHashSet();
        if(renewals.Count!=0){
            pendingRenewalEffects=World.Effects.Where(e=>e.Status=="active"&&e.ExpiresAtUs==World.TimeUs
                &&renewals.Contains((e.SourceId,e.AbilityId))).Select(e=>e.Id).ToHashSet(StringComparer.Ordinal);
            ReconcileEffectsAndLocks();
            ActivateDueAbilities(renewals);
            pendingRenewalEffects=null;
        }
        ReconcileEffectsAndLocks();
        // Paid effects can change the speed limit at this boundary. Entry evidence
        // must use guidance reconciled against those settled capabilities.
        ResolveTransportDoomsdays();
        UpdateWarpGuidance();
        PrepareWarpEntries();
        ResolveSpatialTransit();
        ReconcileEffectsAndLocks();
        ResolveRepairs();
        ResolveReloads();
        var doomsdayDamage=ResolveDoomsdays();
        var beamDamage=ResolveBeamDoomsdays();
        ResolveNanite();
        ResolveCollections();
        ResolveMiningSurveys();
        ResolveCollectionCargo();
        if (World.TimeUs >= World.NextDecisionUs)
        {
            var decisions = new List<(string Team, Decision Decision)>();
            foreach (var team in World.Ships.Select(s => s.Team).Distinct().Order(StringComparer.Ordinal))
            {
                controllers.TryGetValue(team, out var controller);
                if(DecisionReplay is not null?!DecisionReplay.Has(World.TimeUs,team):controller is null)continue;
                Observation observation;
                using (PerformanceProbe.Measure("simulation.observation"))
                observation = SensorSystem.Observe(World,team);
                var decision=DecisionReplay is not null?DecisionReplay.Read(observation,World.Memory[team]):controller!.Decide(observation,World.Memory[team]);
                if(World.ReplayJournal is not null)decision=Wire.Clone(decision);
                try{WorldReplay.Record(World,observation,World.Memory[team],decision);}catch(EngineException){BudgetExhausted=true;throw;}
                decisions.Add((team,decision));
            }
            foreach (var (team, decision) in decisions)
            {
                void Fault(string reason,ScriptDiagnostic? diagnostic=null)
                {
                    Emit(CombatEventKind.ControllerFault,team,reason:reason);
                    Events[^1]=Events[^1] with{ScriptDiagnostic=diagnostic??ScriptDiagnostic.Create(reason,
                        ScriptDiagnosticPhase.controllerValidation,"Controller decision rejected.")};
                }
                if (decision.Fault is not null) { Fault(decision.Fault,decision.Diagnostic); continue; }
                if (decision.Intents.Count > 128 || decision.Memory.Length > 16384)
                { Fault("OUTPUT_BUDGET"); continue; }
                try { using var memory = JsonDocument.Parse(decision.Memory,new JsonDocumentOptions{AllowDuplicateProperties=false,MaxDepth=64}); }
                catch (JsonException) { Fault("INVALID_MEMORY"); continue; }
                World.Memory[team] = decision.Memory;
                foreach (var intent in decision.Intents) ApplyIntent(team, intent);
            }
            WeaponOverload.Select(World);
            ResolveReactiveArmorCycles();
            ReconcileEffectsAndLocks();
            ResolveScripts();
            World.NextDecisionUs = checked(World.TimeUs + DecisionIntervalUs);
        }
        // Navigation has its own absolute simulation clock, never the controller invocation count.
        // Sample after this boundary's commands/settled renewals and before ordinary new activations.
        UpdateDroneTasks();
        UpdatePointGuidance();
        UpdateNavigation();
        ReconcileEffectsAndLocks();
        var bastionStarts=World.Ships.SelectMany(s=>s.Abilities.Where(a=>CycleModeRuntime.IsMode(a)&&a.Active&&ActivationScheduling.Due(a)<=World.TimeUs).Select(a=>(s.Id,a.Id))).ToHashSet();
        if(bastionStarts.Count>0)ActivateDueAbilities(bastionStarts);
        var reactiveStarts=World.Ships.SelectMany(s=>s.Abilities.Where(a=>NativeReactiveArmor.Is(a)&&a.Active&&ActivationScheduling.Due(a)<=World.TimeUs).Select(a=>(s.Id,a.Id))).ToHashSet();
        if(reactiveStarts.Count>0){ActivateDueAbilities(reactiveStarts);ReconcileEffectsAndLocks();}
        var (damage,pulses) = ActivateDueAbilities();
        damage.AddRange(doomsdayDamage);
        damage.AddRange(beamDamage);
        // Explicit synthetic ordering: pulse damage/interception precedes arrivals at the same boundary.
        var projectileDamage = new Dictionary<string, List<DamageRequest>>(StringComparer.Ordinal);
        var bombDamage = new Dictionary<string,List<DamageRequest>>(StringComparer.Ordinal);
        var probeDamage = new Dictionary<string,List<DeployedProbeDamagePacket>>(StringComparer.Ordinal);
        var stasisDamage = new Dictionary<string,List<DeployedProbeDamagePacket>>(StringComparer.Ordinal);
        var destroyedWarpField=false;
        void ApplyPulses(IEnumerable<PulseRequest> wave)
        {
          foreach(var pulse in wave) {
            Emit(CombatEventKind.AreaPulse, pulse.SourceId, entity: pulse.SourceId, amount: pulse.Radius, cause: pulse.CauseId);
            double Applied(string target,double? signature,IReadOnlyList<EffectContribution>? effects=null){
                if(pulse.ExplosionRadiusMeters is not double radius)return pulse.Damage;
                var result=BombApplication.Apply(pulse.Damage,signature??throw new EngineException("BOMB_TARGET_SIGNATURE","Signature-scaled blast requires an explicit receiver signature."),radius) with{TargetEffects=effects??[]};
                var ev=Emit(CombatEventKind.BombApplicationResolved,pulse.SourceId,target,amount:result.AppliedBeforeResistances,cause:pulse.CauseId);Events[^1]=ev with{BombApplication=result};return result.AppliedBeforeResistances;
            }
            foreach (var ship in World.Ships.Where(s => DroneSystem.InSpace(s) && (pulse.IncludeSource||s.Id != pulse.SourceId)))
                if ((ship.Position - pulse.Position).Length() <= pulse.Radius)
                    damage.Add(new(pulse.SourceId, ship.Id, Applied(ship.Id,ship.Capabilities!.SignatureRadiusMeters,ship.Capabilities.Contributions.Where(e=>e.Channel is EffectChannel.SignatureRadius or EffectChannel.Propulsion).ToArray()), pulse.CauseId,pulse.Profile));
            foreach (var missile in World.Missiles.Where(m => m.Status == "inFlight"))
                if ((missile.Position - pulse.Position).Length() <= pulse.Radius)
                {
                    if (!projectileDamage.TryGetValue(missile.Id, out var hits)) projectileDamage[missile.Id] = hits = [];
                    hits.Add(new(pulse.SourceId, missile.Id, Applied(missile.Id,missile.SignatureRadiusMeters), pulse.CauseId));
                }
            foreach(var bomb in World.Bombs.Where(b=>b.Status=="inFlight"))
                if((bomb.Position-pulse.Position).Length()<=pulse.Radius){
                    if(!bombDamage.TryGetValue(bomb.Id,out var hits))bombDamage[bomb.Id]=hits=[];
                    hits.Add(new(pulse.SourceId,bomb.Id,Applied(bomb.Id,bomb.Body?.SignatureRadiusMeters),pulse.CauseId,pulse.Profile));
                }
            // Only producers with a verified native bomb or smartbomb source grant this eligibility.
            if(pulse.ProbeDamageOrigin is {} origin)foreach(var probe in World.WarpProbes.Where(p=>WarpProbes.AliveAt(p,World.TimeUs,World.EventSequence+1)&&World.WarpProbeLaunchers[p.OwnerId].Policy==WarpProbes.DestructiblePolicy))
                if((probe.Position-pulse.Position).Length()<=pulse.Radius){
                    if(!probeDamage.TryGetValue(probe.Id,out var hits))probeDamage[probe.Id]=hits=[];
                    hits.Add(new(origin,DamageVector.From(Applied(probe.Id,probe.SignatureRadiusMeters),pulse.Profile??throw new EngineException("WARP_PROBE_TYPED_DAMAGE","Explicit native typed pulse required."))));
                }
            if(pulse.ProbeDamageOrigin is {} stasisOrigin)foreach(var probe in World.StasisProbes.Where(p=>StasisProbes.AliveAt(p,World.TimeUs,World.EventSequence+1)&&World.StasisProbeLaunchers[p.OwnerId].Policy==StasisProbes.PhysicalPolicy))
                if((probe.Position-pulse.Position).Length()<=pulse.Radius){
                    if(!stasisDamage.TryGetValue(probe.Id,out var hits))stasisDamage[probe.Id]=hits=[];
                    hits.Add(new(stasisOrigin,DamageVector.From(Applied(probe.Id,probe.SignatureRadiusMeters),pulse.Profile??throw new EngineException("STASIS_PROBE_TYPED_DAMAGE","Explicit native typed pulse required."))));
                }
          }
        }
        void ResolveBombDamage(){
            foreach(var hit in BombSystem.Damage(World,bombDamage)){
                var intercepted=AttributeDefenderDamage(hit);
                Emit(CombatEventKind.BombDamaged,target:hit.BombId,entity:hit.BombId,amount:hit.Applied,bombDamage:hit);
                if(hit.After==0)Emit(CombatEventKind.BombDestroyed,entity:hit.BombId,reason:intercepted?"DAMAGE":"AOE");
            }
            bombDamage.Clear();
            destroyedWarpField|=DamageWarpProbes(probeDamage);probeDamage.Clear();DamageStasisProbes(stasisDamage);stasisDamage.Clear();
        }
        ApplyPulses(pulses);
        // Defender AOE survival and all arrived packets settle together with the initial wave, before any fuse.
        ResolveDefenderProjectiles(projectileDamage,bombDamage);ResolveBombDamage();
        var blasts=new List<PulseRequest>();
        foreach(var bomb in World.Bombs.Where(b=>b.Status=="inFlight"&&b.DetonateAtUs<=World.TimeUs).OrderBy(b=>b.Id,StringComparer.Ordinal)){
            bomb.Status="detonated";bomb.EndedAtUs=World.TimeUs;
            var detonation=Emit(CombatEventKind.BombDetonated,bomb.SourceId,entity:bomb.Id,amount:bomb.Damage,cause:bomb.CauseId);
            if(bomb.Body?.NeutralizationGj is not null){
                var origin=DetachedEnergy.Origin(bomb);Events[^1]=detonation with{DetachedEnergyOrigin=origin};bomb.EnergyDetonationSequence=detonation.Sequence;
                var targets=World.Ships.Where(s=>DroneSystem.InSpace(s)&&s.Observatory is null&&!NativeJumpCloaking.Protected(s,World.TimeUs)&&(s.Position-bomb.Position).Length()<=bomb.Radius).OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();
                if(World.DetachedEnergyDeliveries.Count+targets.Length>100000)throw new EngineException("DETACHED_ENERGY_BUDGET","Detached delivery history budget reached.");
                bomb.EnergyTargetIds=targets.Select(s=>s.Id).ToList();
                foreach(var target in targets){
                    var outcome=DetachedEnergy.Resolve(World,origin,target);var delivered=Emit(CombatEventKind.DetachedEnergyResolved,bomb.SourceId,target.Id,bomb.Id,outcome.AppliedGj,cause:bomb.CauseId);
                    var receipt=new DetachedEnergyReceipt(delivered.Sequence,detonation.Sequence,outcome);Events[^1]=delivered with{DetachedEnergy=receipt};World.DetachedEnergyDeliveries.Add(receipt);
                }
            }
            if(bomb.Body?.LockbreakerStrengths is not null){
                var targets=World.Ships.Where(s=>DroneSystem.InSpace(s)&&s.Observatory is null&&!NativeJumpCloaking.Protected(s,World.TimeUs)&&(s.Position-bomb.Position).Length()<=bomb.Radius).OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();
                if(World.BombLockbreakAttempts.Count+targets.Length>100000)throw new EngineException("BOMB_LOCKBREAK_BUDGET","Burst attempt history budget reached.");
                bomb.LockbreakDetonationSequence=detonation.Sequence;bomb.LockbreakTargetIds=targets.Select(s=>s.Id).ToList();
                var samples=targets.Select(s=>BombLockbreaking.Capture(World,bomb,s,detonation.Sequence)).ToArray();
                foreach(var sample in samples){
                    var result=sample with{Sequence=World.EventSequence+1};var ev=Emit(CombatEventKind.BombLockbreakResolved,bomb.SourceId,result.TargetId,bomb.Id,result.Application.Chance,result.Rejection,bomb.CauseId);
                    Events[^1]=ev with{BombLockbreak=result};World.BombLockbreakAttempts.Add(result);
                    if(result.Applied){var target=World.Ships.Single(s=>s.Id==result.TargetId);foreach(var id in result.ClearedTargets)ReleaseLock(target,id,"BOMB_LOCKBREAK",bomb.Id);}
                }
                ReconcileEffectsAndLocks();
            }
            var nativeBomb=World.FittingGraphs.GetValueOrDefault(bomb.SourceId) is {} bombBinding&&NativeBomb.Manages(bombBinding,bomb.AbilityId);
            blasts.Add(new(bomb.SourceId,bomb.Position,bomb.Radius,bomb.Damage,bomb.CauseId,bomb.Profile,true,bomb.Body?.ExplosionRadiusMeters){
                ProbeDamageOrigin=nativeBomb?new("bomb",bomb.SourceId,bomb.AbilityId,long.Parse(bomb.CauseId,System.Globalization.CultureInfo.InvariantCulture),bomb.Id):null});
        }
        ApplyPulses(blasts);ResolveDefenderProjectiles(projectileDamage,bombDamage);ResolveBombDamage();
        foreach (var missile in World.Missiles.Where(m => m.Status == "inFlight"&&m.Defender is null))
        {
            if (projectileDamage.TryGetValue(missile.Id, out var hits))
            {
                foreach (var hit in hits) Emit(CombatEventKind.ProjectileDamaged, hit.SourceId, missile.Id, missile.Id, hit.Amount, cause: hit.CauseId);
                missile.Hitpoints = Math.Max(0, missile.Hitpoints - hits.Sum(h => h.Amount));
                if (missile.Hitpoints == 0)
                {
                    missile.Status = "destroyed"; missile.ReadyToImpact = false;
                    Emit(CombatEventKind.ProjectileDestroyed, target: missile.TargetId, entity: missile.Id, reason: "AOE", cause: missile.ActivationId);
                    continue;
                }
            }
            if (missile.ExpiresAtUs <= World.TimeUs)
            { missile.Status = "expired"; missile.ReadyToImpact = false; Emit(CombatEventKind.MissileExpired, missile.SourceId, missile.TargetId, missile.Id); continue; }
            var target = World.Ships.First(s => s.Id == missile.TargetId);
            if (!DroneSystem.InSpace(target))
            { missile.Status = "targetLost"; missile.ReadyToImpact = false; Emit(CombatEventKind.MissileTargetLost, missile.SourceId, missile.TargetId, missile.Id); continue; }
            if (missile.ReadyToImpact)
            {
                missile.Status = "impacted"; missile.ReadyToImpact = false;
                if(missile.Breacher is not null){AttachBreacher(missile);continue;}
                var applied=missile.Damage;
                if(missile.Application is not null) {
                    var result=MissileMath.Apply(missile.Application,target.Capabilities!.SignatureRadiusMeters??throw new EngineException("MISSILE_TARGET","Target signature absent at impact."),target.Velocity.Length(),missile.Damage)
                        with{TargetEffects=target.Capabilities.Contributions.Where(e=>e.Channel is EffectChannel.SignatureRadius or EffectChannel.MaxSpeed or EffectChannel.Mass or EffectChannel.InertiaModifier or EffectChannel.Propulsion).ToArray(),SourceEffectIds=missile.LaunchEffectIds};
                    applied=result.AppliedBeforeResistances;
                    Emit(CombatEventKind.MissileApplicationResolved,missile.SourceId,missile.TargetId,missile.Id,applied,result.LimitingFactor,missile.ActivationId,missileApplication:result);
                }
                damage.Add(new(missile.SourceId, missile.TargetId, applied, missile.ActivationId,missile.DamageProfile));
                Emit(CombatEventKind.MissileImpacted, missile.SourceId, missile.TargetId, missile.Id, applied, cause: missile.ActivationId);
            }
        }
        // Resolve all scheduled damage against one pre-damage state; no attacker-first death advantage.
        foreach (var group in damage.GroupBy(d => d.TargetId).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var target = World.Ships.First(s => s.Id == group.Key);
            if (!DroneSystem.InSpace(target)) continue;
            if(NativeJumpCloaking.Protected(target,World.TimeUs)){
                foreach(var hit in group)Emit(CombatEventKind.DamageBlocked,hit.SourceId,target.Id,amount:hit.Amount,reason:"JUMP_CLOAK_PROTECTED",cause:hit.CauseId);
                continue;
            }
            foreach (var hit in group) Emit(CombatEventKind.DamageRequested, hit.SourceId, target.Id, amount: hit.Amount, cause: hit.CauseId);
            var requested = group.Sum(d => d.Amount);
            var applied = requested * target.Capabilities!.DamageTakenMultiplier;
            Emit(CombatEventKind.DamageAdjusted, target: target.Id, amount: applied, reason: "MODE_DAMAGE_TAKEN");
            if(target.Fighter is not null){
                var contributions=group.OrderBy(h=>h.SourceId,StringComparer.Ordinal).ThenBy(h=>h.CauseId,StringComparer.Ordinal).Select(h=>new TypedDamageContribution(h.SourceId,h.CauseId,
                    DamageVector.From(h.Amount,h.Profile??throw new EngineException("DAMAGE_PROFILE","Fighter members require typed damage.")).Scale(target.Capabilities.DamageTakenMultiplier))).ToList();
                var vector=DamageVector.Zero;foreach(var c in contributions)vector+=c.Damage;
                var result=FighterSystem.Damage(World,target,vector,contributions,World.EventSequence+1);
                Emit(CombatEventKind.FighterDamageResolved,target:target.Id,amount:result.Hits.Sum(h=>h.Damage.AppliedHitpoints),fighterDamage:result);continue;
            }
            if(target.Defense is not null)
            {
                var vector=DamageVector.Zero;
                var contributions=new List<TypedDamageContribution>();
                foreach(var hit in group.OrderBy(h=>h.SourceId,StringComparer.Ordinal).ThenBy(h=>h.CauseId,StringComparer.Ordinal))
                {
                    if(hit.Profile is null)throw new EngineException("DAMAGE_PROFILE","Layered target requires typed damage.");
                    var components=DamageVector.From(hit.Amount,hit.Profile).Scale(target.Capabilities.DamageTakenMultiplier);
                    vector+=components;contributions.Add(new(hit.SourceId,hit.CauseId,components));
                }
                var baseDefense=target.Defense;
                var effectiveDefense=baseDefense with{Layers=baseDefense.Layers.Select(l=>l with{Resonances=target.Capabilities.DefenseResonances[l.Name]}).ToList()};
                var result=LayeredDamage.Apply(effectiveDefense,vector) with{Contributions=contributions,
                    DefenseEffects=target.Capabilities.Contributions.Where(c=>EffectSystem.DefenseAttribute(c.Channel) is not null).ToList()};
                var previousShield=target.Defense.Layers[0].Hitpoints;
                target.Defense=result.Defense with{Layers=result.Defense.Layers.Select((l,i)=>l with{Resonances=baseDefense.Layers[i].Resonances}).ToList()};
                target.Hitpoints=target.Defense.TotalHitpoints;
                ResourceSystem.ShieldChanged(target,previousShield,World.TimeUs);
                Emit(CombatEventKind.LayeredDamageResolved,target:target.Id,amount:result.AppliedHitpoints,layered:result);
                NativeReactiveArmor.Accumulate(World,target,result,World.EventSequence);
                continue;
            }
            var effective = Math.Min(target.Hitpoints, applied);
            target.Hitpoints -= effective;
            Emit(CombatEventKind.HitpointsChanged, target: target.Id, amount: effective, reason: $"overkill={applied - effective:R}");
        }
        ResolveBreacherDamage();
        foreach (var ship in World.Ships.Where(s => !s.Destroyed && (DroneSystem.InSpace(s)||s.SpatialPresence=="inTransit") && (s.Defense?.Destroyed ?? s.Hitpoints <= 0)))
        {
            ship.Destroyed = true; MotionSystem.Stop(ship,World.TimeUs);
            if(ship.Motion is not null)Emit(CombatEventKind.MotionAnchored,ship.Id,reason:"SOURCE_DESTROYED",motion:ship.Motion);
            ResourceSystem.Stop(ship,World.TimeUs);
            foreach (var ability in ship.Abilities) { ability.Active = false; ResetSpool(ship, ability, "SOURCE_DESTROYED"); }
            var death=Emit(CombatEventKind.ShipDestroyed, target: ship.Id);
            if(ship.Fighter is null&&ship.Drone is null)World.ShipDestructions.Add(new(ship.Id,World.TimeUs,death.Sequence));
            foreach(var trip in World.SpatialTrips.Where(t=>t.Plan.ShipId==ship.Id&&t.Status=="inTransit")){
                trip.Status="interrupted";trip.InterruptedAtUs=World.TimeUs;trip.ResolutionSequence=Emit(CombatEventKind.SpatialTripInterrupted,ship.Id,entity:trip.Plan.Id,reason:"SOURCE_DESTROYED").Sequence;
                Events[^1]=Events[^1] with{SpatialTrip=Wire.Clone(trip)};ship.SpatialPresence="local";
                EndCarriedTransit(ship,trip);
            }
            foreach(var attached in World.BreacherAttachments.Where(a=>a.TargetId==ship.Id&&a.Status=="active").OrderBy(a=>a.AttachmentSequence).ToArray())EndBreacher(attached,"TARGET_DESTROYED");
        }
        ResolveReloads();
        ResolveReactiveArmorCycles();
        foreach(var c in WeaponOverload.Cancelled(World))FinishHeatCycle(c,true);
        WeaponOverload.Reconcile(World);
        ReconcileEffectsAndLocks();
        ResolveReloads();
        ResolveRepairs();
        ResolveFighterJumps();
        var displacedWarpField=ResolveShipJumps();ResolveHacking();
        var stasisResolved=ResolveStasisProbes(late:true);if(stasisResolved)ReconcileEffectsAndLocks();
        ResolveBurstProjectors(cancellationsOnly:true);
        // Actual probe destruction or opt-in displacement creates an entry boundary after all serial jumps.
        // Re-evaluate pending requests only; already submitted trips retain their earlier cursor.
        if(displacedWarpField||destroyedWarpField||stasisResolved){UpdateWarpGuidance();PrepareWarpEntries(interdictionChanged:true);ResolveSpatialTransit();ReconcileEffectsAndLocks();}
        ResolvePaidModes();
        if(ResolveObservatories())ReconcileEffectsAndLocks();
        UpdateWarpGuidance();
        foreach(var lifecycle in World.ActiveLockLifecycles.Values.Select(id=>World.LockLifecycles[id]).ToArray()){
            var ship=World.Ships.Single(s=>s.Id==lifecycle.EntityId);
            if(ship.Locks.ContainsKey(lifecycle.TargetId))continue;
            var reason=ship.Drone is not null?"DRONE_CONTROL_RESET":ship.Fighter is not null?"FIGHTER_CONTROL_RESET":throw new EngineException("LOCK_LIFECYCLE_STATE","Unexplained lock removal.");
            var ended=LockLifecycles.End(World,ship,lifecycle.TargetId,World.EventSequence+1,reason,null,null);
            Emit(CombatEventKind.LockLost,ship.Id,lifecycle.TargetId,reason:reason);Events[^1]=Events[^1] with{LockLifecycle=ended};
        }
        ResolveNanite();
        ResolveCollections();
        ResolveMiningSurveys();
        ResolveCollectionCargo();
        ResolveMiningRenewals();
        ResolveSalvageRenewals();
        ResolveDoomsdays(cancellationsOnly:true);
        ResolveBeamDoomsdays(cancellationsOnly:true);
        ResolveTransportDoomsdays(cancellationsOnly:true);
        ScriptExecutions.Publish(World,Events.Skip(firstEvent));
        ScriptLifecycles.Publish(World,Events.Skip(firstEvent));
        try{ModeEventHistory.Append(World,Events.Skip(firstEvent));WorldReplay.AppendEvents(World,Events.Skip(firstEvent));}
        catch(EngineException){BudgetExhausted=true;throw;}
    }

    // Only the renewal transaction may sample a just-expired paid effect. It never reaches
    // controllers, navigation, warp entry, damage delivery, or a persisted checkpoint.
    private void EndPendingRenewalEffects(HashSet<(string Ship,string Ability)>? selected)
    {
        if(pendingRenewalEffects is null)return;
        foreach(var e in World.Effects.Where(e=>pendingRenewalEffects.Contains(e.Id)
            &&(selected is null||selected.Contains((e.SourceId,e.AbilityId))))){
            if(e.Status=="active")EffectSystem.End(e,World.TimeUs,"EXPIRED");
            pendingRenewalEffects.Remove(e.Id);
        }
    }
    private (List<DamageRequest> Damage,List<PulseRequest> Pulses) ActivateDueAbilities(HashSet<(string Ship,string Ability)>? selected=null)
    {
        var damage = new List<DamageRequest>();
        var pulses = new List<PulseRequest>();
        var effects = new List<EffectRequest>();
        var energy = new List<EnergyRequest>();
        var burstJammers = new List<BurstJammerRequest>();
        var defenderCandidates=selected is null?NativeDefender.Candidates(World):Array.Empty<DefenderBombCandidate>();
        var reservedPropulsion=World.Effects.Where(e=>e.Status=="active"&&e.Channel==EffectChannel.Propulsion&&pendingRenewalEffects?.Contains(e.Id)!=true).Select(e=>e.TargetId).ToHashSet(StringComparer.Ordinal);
        var scrambleRenewals=WarpScrambler.Renewals(World);
        scrambleRenewals.UnionWith(World.Effects.Where(e=>e.Scrambler is not null&&pendingRenewalEffects?.Contains(e.Id)==true).Select(e=>(e.SourceId,e.AbilityId)));
        // Explicit renewal policy: resolve payment and replacement of an existing scramble before other payments.
        // Failed renewal leaves the expired effect ended; new applications still use the ordinary simultaneous phase.
        for(var phase=0;phase<2;phase++){
        foreach (var ship in World.Ships.Where(s => DroneSystem.InSpace(s)).OrderBy(s => s.Id, StringComparer.Ordinal))
        foreach (var a in ship.Abilities.Where(a => a.Active && ActivationScheduling.Due(a) <= World.TimeUs&& (selected is null || selected.Contains((ship.Id,a.Id)))&&scrambleRenewals.Contains((ship.Id,a.Id))==(phase==0)).OrderBy(a => a.Id, StringComparer.Ordinal))
        {
            if(a.Reload.DueAtUs is not null||a.ChargeChangeId is not null||ScriptSwitching.Pending(World,ship.Id,a.Id))continue;
            if(ModuleThermal.IsBurned(ship,a.Id)){a.Active=false;a.Retry=null;continue;}
            if(NativeEmergencyHull.ActivationFailure(World,ship,a) is string usedFailure){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,a.CycleUs,usedFailure);continue;}
            if(NativeBreachControl.ActivationFailure(World,ship,a) is string controlFailure){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,a.CycleUs,controlFailure);continue;}
            var stats = ship.Capabilities!.Abilities[a.Id];
            EndDuePaidMode(ship,a);
            if(CrystalSwitching.Failure(ship,a) is string crystalFailure){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,crystalFailure);continue;}
            if(NativeBomb.Failure(World,ship,a) is string bombFailure){a.Active=false;EmitActivationFailure(ship,a,stats.CycleUs,bombFailure);continue;}
            if(NativeDefender.ActivationFailure(World,ship,a) is string defenderFailure){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,defenderFailure);continue;}
            if(a.BombAimPoint is {} aim&&aim==ship.Position){a.Active=false;EmitActivationFailure(ship,a,stats.CycleUs,"BOMB_AIM_AT_SOURCE");continue;}
            if(FighterSystem.ActivationFailure(World,ship,a) is string fighterFailure){
                a.Active=false;EmitActivationFailure(ship,a,stats.CycleUs,fighterFailure);continue;
            }
            if(ActionConstraintSystem.ActivationFailure(World,ship,a) is string inhibited){
                a.Active=false;ResetSpool(ship,a,inhibited);EmitActivationFailure(ship,a,stats.CycleUs,inhibited);continue;
            }
            if(!NativeAncillaryRepair.Is(a)&&!AmmunitionSystem.HasEnough(a)&&a.ReloadSettings?.Automatic==true&&AmmoCargoSystem.Available(a,ship.AmmoCargo)>0){StartReload(ship,a);continue;}
            var automatic=NativeAutoTargeting.Is(a);
            var defender=NativeDefender.Is(a);
            var defenderTarget=defender?NativeDefender.Select(World,ship,defenderCandidates):null;
            var target = automatic?NativeAutoTargeting.Select(World,ship,a,stats.Range):Mechanisms.SelfTargeted(a) ? ship : World.Ships.FirstOrDefault(s => s.Id == a.TargetId && DroneSystem.InSpace(s));
            string? failure = a.FighterJump is not null&&!FighterJump.DirectionValid(a.FighterJumpDirection)?"FIGHTER_JUMP_DIRECTION":!NativeAncillaryRepair.Is(a)&&!AmmunitionSystem.HasEnough(a) ? "NO_AMMO" : ship.Capacitor < stats.CapacitorCost ? "INSUFFICIENT_CAPACITOR"
                : PropulsionSystem.IsPropulsion(a)&&reservedPropulsion.Contains(ship.Id)?"PROPULSION_ACTIVE_LIMIT"
                : a.Effects.Any(e=>EffectSystem.DefenseAttribute(e.Channel) is not null)&&target is not null&&target.Defense is null&&target.Fighter is null ? "LAYERED_TARGET_REQUIRED"
                : a.Effects.Any(e=>e.Channel==EffectChannel.SignatureRadius)&&target is not null&&target.SignatureRadiusMeters is null ? "TARGET_SIGNATURE_REQUIRED"
                : a.Effects.Any(e=>e.Channel==EffectChannel.ScanResolution)&&target is not null&&target.Targeting is null ? "TARGET_SCAN_RESOLUTION_UNAVAILABLE"
                : a.Effects.Any(e=>e.SensorDampening)&&target is not null&&target.SensorDampeningReceiver is null?"TARGET_SENSOR_DEFENSE_REQUIRED"
                : target is not null&&a.Effects.Select(e=>NativeFighterSupportControl.TargetFailure(target,e)).FirstOrDefault(f=>f is not null) is string supportFailure?supportFailure
                : target is not null&&a.Effects.Select(e=>NativeFighterInterception.TargetFailure(World,target,e)).FirstOrDefault(f=>f is not null) is string interceptionFailure?interceptionFailure
                : target is not null&&a.Effects.Select(e=>ModuleActivationBlocks.TargetFailure(World,target,e)??FighterJump.TargetFailure(target,e)??WarpDisruption.TargetFailure(World,target,e)).FirstOrDefault(f=>f is not null) is string warpFailure?warpFailure
                : target is not null&&a.Effects.Select(e=>EcmSystem.Failure(ship,target,e)).FirstOrDefault(f=>f is not null) is string ecmFailure?ecmFailure
                : target is not null&&a.Effects.Select(e=>SensorStrength.Failure(target,e)??SensorBoosting.Failure(World,target,e,ship.Id)??RemoteTrackingBoosting.TargetFailure(World,target,e)).FirstOrDefault(f=>f is not null) is string sensorSupportFailure?sensorSupportFailure
                : NativeFighterRockets.Failure(World,ship,a,target,stats.Range) is string rocketFailure?rocketFailure
                : a.Mechanism is "burstProjector" or "reactiveArmor" or "defender" or "phenomena" or "burstJammer" or "transportDoomsday" or "beamDoomsday" or "commandBurst" or "selfEffect" or "fighterJump" or "shipMicroJump" or "bastion" or "cycleMode" ? null
                : a.Repair is not null ? RepairSystem.TargetFailure(World,ship,target,a.Repair,stats.Range)
                : stats.Energy is not null ? EnergySystem.TargetFailure(World,ship,target,stats.Energy,stats.Range)
                : a.Mechanism is "pulse" or "bomb" ? null : target is null ? automatic?"NO_AUTO_TARGETING_TARGET":"TARGET_UNAVAILABLE"
                : a.Vorton is not null&&target.Id==ship.Id?"SELF_TARGET_FORBIDDEN"
                : !automatic&&EffectSystem.LockFailure(World, ship, target) is string lockFailure ? lockFailure
                : !automatic&&(!ship.Locks.TryGetValue(target.Id, out var lockedAt) || lockedAt > World.TimeUs) ? "TARGET_NOT_LOCKED"
                : (a.Turret is not null||a.MissileApplication is not null||a.Vorton is not null||a.FighterAttack is not null)&&target.Capabilities!.SignatureRadiusMeters is null?"TARGET_SIGNATURE_REQUIRED"
                : a.Turret is not null&&(target.Position-ship.Position).Length()==0?"COINCIDENT_GEOMETRY"
                : a.FighterAttack?.ReceiverAttributeId is not null&&target.Capabilities!.FighterMissileReceiverTrace is null?"FIGHTER_MISSILE_RECEIVER_REQUIRED"
                : a.Turret is null&&a.FighterAttack is null&&(target.Position - ship.Position).Length() > RangedEffects.ActivationRange(stats.NativeEffects is null?a:a with{Effects=stats.NativeEffects.ToList()},stats.Range) ? "OUT_OF_RANGE" : null;
            if(failure is null)failure=NativeCommandBurst.ActivationFailure(World,ship,a);
            if(failure is null)failure=NativePhenomena.ActivationFailure(World,ship,a,stats);
            if(failure is null)failure=NativeBurstJammer.ActivationFailure(World,ship,a,stats.Range);
            if(failure is null&&a.Mechanism=="burstProjector")failure=NativeBurstProjector.ActivationFailure(World,ship,a);
            if(failure is null&&a.Breacher is not null)failure=NativeBreacherPod.TargetFailure(World,ship,target);
            if(failure is null&&a.Mechanism=="transportDoomsday")failure=TransportDoomsdays.ActivationFailure(World,ship,a);
            if(failure is null&&a.Mechanism=="beamDoomsday")failure=BeamDoomsdays.ActivationFailure(World,ship,a);
            if(failure is null&&a.Mechanism=="doomsday")failure=Doomsdays.TargetFailure(World,ship,target);
            if(failure is null&&a.Mechanism=="doomsday"&&World.DoomsdayShots.Count>=10000)failure="DOOMSDAY_HISTORY_BUDGET";
            if(failure is null&&target is not null&&stats.Vorton is {} vorton)failure=NativeVorton.TargetFailure(ship,target,World.Ships,vorton);
            if (failure is not null)
            {
                if(CycleModeRuntime.IsMode(a)||a.Mechanism is "burstProjector" or "phenomena" or "doomsday" or "beamDoomsday" or "transportDoomsday")a.Active=false;
                if(NativeEntropic.Manages(World,ship,a))a.Active=false;
                if(NativeMutadaptiveRepair.Is(a))a.Active=false;
                if(NativeReactiveArmor.Is(a)){a.Active=false;NativeReactiveArmor.Reset(a);}
                if(a.Breacher is not null)a.Active=false;
                if(defender)a.Active=false;
                if (failure is "NO_AMMO" or "TARGET_UNAVAILABLE" or "NO_AUTO_TARGETING_TARGET") a.Active = false;
                if(failure=="OUT_OF_RANGE"&&a.Energy?.FalloffMeters is not null)a.Active=false;
                EmitActivationFailure(ship,a,stats.CycleUs,failure);
                ResetSpool(ship, a, failure);
                continue;
            }
            if (a.Spool.TargetId is not null && a.Spool.TargetId != target?.Id
                ||a.MutadaptiveProgress?.TargetId is {} repairTarget&&repairTarget!=target?.Id) ResetSpool(ship, a, "TARGET_CHANGED");
            ModeResourcePayment? doomsdayPayment=null;
            ModeResourcePayment? beamPayment=null;
            ModeResourcePayment? transportPayment=null;
            ModeResourcePayment? phenomenaPayment=null;
            ModeResourcePayment? projectorPayment=null;
            if(a.Mechanism=="burstProjector"){
                var failed=BattleFuelAccounts.TryPay(World,ship,a,BattleFuelAccounts.Cost(World,ship,a,stats.CapacitorCost),[],out projectorPayment);
                if(failed is not null){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,failed=="INSUFFICIENT_MODE_FUEL"?"BURST_PROJECTOR_FUEL_INSUFFICIENT":failed);continue;}
            }else if(a.Mechanism=="phenomena"){
                var failed=BattleFuelAccounts.TryPay(World,ship,a,BattleFuelAccounts.Cost(World,ship,a,stats.CapacitorCost),[],out phenomenaPayment);
                if(failed is not null){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,failed=="INSUFFICIENT_MODE_FUEL"?"PHENOMENA_FUEL_INSUFFICIENT":failed);continue;}
            }else if(a.Mechanism=="doomsday"){
                var input=World.DoomsdayBindings[ship.Id].Input.Parameters;
                var failed=BattleFuelAccounts.TryPay(World,ship,a,new(ScriptNumber.Known(stats.CapacitorCost),input.FuelTypeId,input.FuelQuantity,ModeResources.ExactFuel),World.DoomsdayFuel.GetValueOrDefault(ship.Id)??[],out doomsdayPayment);
                if(failed is not null){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,failed=="INSUFFICIENT_MODE_FUEL"?"DOOMSDAY_FUEL_INSUFFICIENT":failed);continue;}
            }else if(a.Mechanism=="beamDoomsday"){
                var input=World.BeamDoomsdayBindings[ship.Id].Parameters;
                var failed=BattleFuelAccounts.TryPay(World,ship,a,new(ScriptNumber.Known(stats.CapacitorCost),input.FuelTypeId,input.FuelQuantity,ModeResources.ExactFuel),World.BeamDoomsdayFuel.GetValueOrDefault(ship.Id)??[],out beamPayment);
                if(failed is not null){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,failed=="INSUFFICIENT_MODE_FUEL"?"BEAM_FUEL_INSUFFICIENT":failed);continue;}
            }else if(a.Mechanism=="transportDoomsday"){
                var input=World.TransportDoomsdayBindings[ship.Id].Input.Parameters;
                var failed=BattleFuelAccounts.TryPay(World,ship,a,new(ScriptNumber.Known(stats.CapacitorCost),input.FuelTypeId,input.FuelQuantity,ModeResources.ExactFuel),World.TransportDoomsdayFuel.GetValueOrDefault(ship.Id)??[],out transportPayment);
                if(failed is not null){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,failed=="INSUFFICIENT_MODE_FUEL"?"TRANSPORT_FUEL_INSUFFICIENT":failed);continue;}
            }else if(CycleModeRuntime.IsMode(a)){
                // Source-known mode fuel and explicit legacy Bastion cost share one atomic transaction.
                var paymentFailure=ModePayments.TryPay(World,ship,a,CycleModeRuntime.Cost(a));
                if(paymentFailure is not null){a.Active=false;a.Retry=null;EmitActivationFailure(ship,a,stats.CycleUs,paymentFailure);continue;}
            }else ResourceSystem.SpendCapacitor(ship,stats.CapacitorCost,World.TimeUs);
            var ammunition=defender&&defenderTarget is null?new AmmunitionSpend(a.Ammo,0,a.Ammo):NativeAncillaryRepair.Consume(a);a.Activations++;
            if(NativeEmergencyHull.Is(World,ship,a))a.Active=false;
            if(NativeBreachControl.Is(World,ship,a)||a.Breacher is not null)a.Active=false;
            if(NativeCloaking.Hidden(ship))a.Active=false;
            a.ReadyAtUs=checked(World.TimeUs+stats.CycleUs);a.Retry=null;
            if(PropulsionSystem.IsPropulsion(a))reservedPropulsion.Add(ship.Id);
            var activation = Emit(CombatEventKind.Activated, ship.Id, target?.Id, a.Id, stats.CapacitorCost);
            if(projectorPayment is not null){StartBurstProjector(ship,a,activation.Sequence,projectorPayment);continue;}
            if(CycleModeRuntime.IsMode(a))StartPaidMode(ship,a,activation);
            if(doomsdayPayment is not null)StartDoomsday(ship,a,target!,activation.Sequence,doomsdayPayment,stats.Damage);
            if(transportPayment is not null)StartTransportDoomsday(ship,a,activation.Sequence,transportPayment,energy);
            if(beamPayment is not null)StartBeamDoomsday(ship,a,activation.Sequence,beamPayment,stats.Damage,energy);
            NativeBomb.Fired(World,ship,a,activation.Sequence);
            StartHeatCycle(ship,a,activation.Sequence);
            if(NativeReactiveArmor.Is(a)){
                var cycle=NativeReactiveArmor.Paid(World,ship,a,activation.Sequence,stats.CycleUs,stats.CapacitorCost);
                cycle.StartSequence=Emit(CombatEventKind.ReactiveArmorCycleStarted,ship.Id,entity:a.Id,cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),reason:NativeReactiveArmor.Policy).Sequence;
                Events[^1]=Events[^1] with{ReactiveArmorCycle=Wire.Clone(cycle)};continue;
            }
            if(ship.Fighter is not null)Emit(CombatEventKind.FighterAbilitySampled,ship.Id,target?.Id,a.Id,cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),fighterActivation:FighterSystem.Sample(World,ship,a,activation.Sequence));
            if(ammunition.Consumed>0)Emit(CombatEventKind.AmmunitionConsumed,ship.Id,entity:a.Id,amount:ammunition.Consumed,
                cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),ammunition:ammunition);
            if(defender){RecordDefender(ship,a,stats,activation.Sequence,defenderTarget,ammunition);continue;}
            var multiplier = Spooling.Multiplier(a);
            var priorSpoolCycles=a.Spool.CompletedCycles;
            var sampled = a with { Damage = AttributeEvaluator.Finite(stats.Damage * multiplier), CycleUs = stats.CycleUs,
                Breacher=stats.Breacher,
                Range = stats.Range, CapacitorCost = stats.CapacitorCost,BurstJammer=stats.BurstJammer,Energy=stats.Energy,Turret=stats.Turret,Vorton=stats.Vorton,MissileApplication=stats.MissileApplication,
                MissileSpeed=stats.MissileSpeed,FlightLifetimeUs=stats.FlightLifetimeUs,FighterAttack=stats.FighterAttack,
                Effects=(stats.NativeEffects??a.Effects).Select(e=>e.Channel==EffectChannel.Propulsion?e with{Propulsion=stats.Propulsion}:e).ToList() };
            if (Mechanisms.IsDamage(a.Mechanism)) Emit(CombatEventKind.WeaponSampled, ship.Id, target?.Id, a.Id, sampled.Damage,
                cause: activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
                weapon: new(a.Damage, stats.Damage, multiplier, sampled.Damage, stats.CycleUs, ship.CurrentModeId, a.Spool.CompletedCycles));
            if (a.SpoolSettings is not null){NativeEntropic.Record(World,ship,a,"fired",target!.Id,a.Spool.CompletedCycles);Spooling.Fired(a, target.Id, World.TimeUs);}
            var context = new ActivationContext(World.TimeUs, activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Wire.Clone(ship), target is null ? null : Wire.Clone(target), Wire.Clone(sampled),World.Seed,
                a.Vorton is null&&a.Mechanism is not ("phenomena" or "commandBurst" or "burstJammer")?null:
                    World.Ships.Where(s=>a.Mechanism!="phenomena"||World.FittingGraphs.ContainsKey(s.Id)).Select(Wire.Clone).ToArray(),PriorSpoolCycles:priorSpoolCycles){
                        MutadaptivePayment=NativeMutadaptiveRepair.Is(a)?NativeMutadaptiveRepair.Paid(World,ship,a,target!.Id,activation.Sequence):null,
                        AncillaryPayment=NativeAncillaryRepair.Is(a)?new(ammunition.Consumed>0,ammunition,stats.CapacitorCost){
                            RuleVersion=NativeAncillaryRepair.PaymentPolicy(a.AncillaryRepair!.EffectId)}:null};
            var plan=ship.Fighter is null?Mechanisms.Registry[a.Mechanism].Activate(context):FighterSystem.Activate(context);
            if(phenomenaPayment is not null){
                var emission=NativePhenomena.Record(World,ship,a,activation.Sequence,phenomenaPayment,stats,plan);
                Emit(CombatEventKind.PhenomenaEmitted,ship.Id,entity:a.Id,cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),reason:NativePhenomena.Policy);
                Events[^1]=Events[^1] with{Phenomena=emission};
            }
            if(plan.ShipJump is {} shipJump){World.ShipJumps.Add(shipJump);a.ReactivationReadyAtUs=0;a.ReadyAtUs=checked(shipJump.DueAtUs+shipJump.Settings.ReactivationDelayUs);EmitShipJump(CombatEventKind.ShipJumpPreparing,shipJump);}
            if(plan.FighterJump is {} jump){World.FighterJumps.Add(jump);Emit(CombatEventKind.FighterJumpPreparing,ship.Id,entity:jump.Id,cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture));Events[^1]=Events[^1] with{FighterJump=Wire.Clone(jump)};}
            if(plan.FighterAttack is not null)Emit(CombatEventKind.FighterAttackResolved,ship.Id,target?.Id,a.Id,plan.FighterAttack.DamageBeforeLayers??plan.FighterAttack.AppliedBeforeResistances,
                cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),fighterAttack:plan.FighterAttack);
            foreach(var shot in plan.FighterShots)Emit(CombatEventKind.FighterTurretResolved,ship.Id,target?.Id,a.Id,shot.Shot.AppliedBeforeResistances,
                cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),fighterShot:shot);
            if(plan.Vorton is not null)Emit(CombatEventKind.VortonResolved,ship.Id,target!.Id,a.Id,plan.Vorton.TotalBeforeResistances,
                cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),vorton:plan.Vorton);
            if(plan.Turret is not null)Emit(CombatEventKind.TurretResolved,ship.Id,target!.Id,a.Id,plan.Turret.AppliedBeforeResistances,
                plan.Turret.Hit?plan.Turret.Wrecking?"WRECKING":"HIT":"MISS",activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),turret:plan.Turret);
            damage.AddRange(plan.Damage);
            var nativeSmartbomb=World.FittingGraphs.GetValueOrDefault(ship.Id) is {} pulseBinding&&NativeSmartbomb.Manages(pulseBinding,a.Id);
            pulses.AddRange(plan.Pulses.Select(p=>p with{ProbeDamageOrigin=nativeSmartbomb?new("smartbomb",ship.Id,a.Id,activation.Sequence,null):null}));effects.AddRange(plan.Effects);
            if(CrystalSwitching.Fired(World,ship,a,activation.Sequence) is {} wear){
                var wearEvent=Emit(wear.Destroyed?CombatEventKind.CrystalDestroyed:CombatEventKind.CrystalWearSampled,ship.Id,entity:a.Id,amount:(double)(wear.After-wear.Before),cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Events[^1]=wearEvent with{CrystalWear=wear};
            }
            energy.AddRange(plan.Energy);
            burstJammers.AddRange(plan.BurstJammers);
            foreach(var bomb in plan.Bombs){World.Bombs.Add(bomb);Emit(CombatEventKind.BombLaunched,ship.Id,entity:bomb.Id,amount:bomb.Damage,cause:bomb.CauseId);}
            foreach(var repair in plan.Repairs) {
                World.Repairs.Add(repair);Emit(CombatEventKind.RepairScheduled,ship.Id,repair.TargetId,repair.Id,repair.Payload.AmountSampling=="activation"?repair.ActivationSample.Amount:null,repair.Payload.Timing,repair.CauseId);
            }
            foreach (var missile in plan.Missiles)
            {
                World.Missiles.Add(missile);
                Emit(missile.Breacher is null?CombatEventKind.MissileLaunched:CombatEventKind.BreacherPodLaunched, ship.Id, missile.TargetId, missile.Id, missile.Breacher is null?missile.Damage:null, cause: missile.ActivationId);
                if(missile.Breacher is not null)Events[^1]=Events[^1] with{BreacherPod=missile.Breacher};
            }
        }
        if(phase==0&&scrambleRenewals.Count!=0){
            EndPendingRenewalEffects(scrambleRenewals);
            ApplyEffectRequests(effects);effects.Clear();ReconcileEffectsAndLocks();
            reservedPropulsion=World.Effects.Where(e=>e.Status=="active"&&e.Channel==EffectChannel.Propulsion&&pendingRenewalEffects?.Contains(e.Id)!=true).Select(e=>e.TargetId).ToHashSet(StringComparer.Ordinal);
        }
        }
        foreach(var request in energy) {
            var result=EnergySystem.Resolve(World,request);
            Emit(CombatEventKind.EnergyResolved,request.SourceId,request.TargetId,request.AbilityId,result.Applied,result.Reason,request.CauseId,energy:result);
        }
        // Completion deliveries must never sample the private pending-expiry view.
        // The boundary resolves them after the renewal transaction has committed.
        if(selected is null)ResolveRepairs();
        ResolveBurstJammers(burstJammers);
        // New applications do not retroactively cancel this boundary's shots.
        EndPendingRenewalEffects(selected);
        ApplyEffectRequests(effects);
        ReconcileEffectsAndLocks();
        return (damage,pulses);
    }

    private void ResolveRepairs()
    {
        foreach(var r in RepairSystem.Resolve(World)){
            Emit(r.Status=="applied"?CombatEventKind.RepairApplied:CombatEventKind.RepairCancelled,r.SourceId,r.TargetId,r.RepairId,r.Applied,r.Reason,r.CauseId,repair:r);
            NativeMutadaptiveRepair.Resolved(World,r);
            if(r.Status=="cancelled"&&r.MutadaptivePayment is {} payment){
                var ship=World.Ships.Single(s=>s.Id==r.SourceId);var ability=ship.Abilities.Single(a=>a.Id==r.AbilityId);
                if(ability.MutadaptiveProgress is {} progress&&progress.Generation==payment.Generation&&progress.TargetId==payment.TargetId){
                    ability.Active=false;ability.Retry=null;ResetSpool(ship,ability,r.Reason!);
                }
            }
        }
    }

    private void ApplyEffectRequests(IEnumerable<EffectRequest> effects)
    {
        foreach(var request in effects){
            var roll=EffectSystem.Apply(World,request);
            Emit(CombatEventKind.EffectAttempted,request.SourceId,request.TargetId,roll.EffectId,reason:roll.Rejection,cause:request.CauseId,roll:roll);
            if(roll.Applied)World.Effects[^1].StartEventSequence=Emit(CombatEventKind.EffectStarted,request.SourceId,request.TargetId,roll.EffectId,
                World.Effects[^1].Percent,request.Payload.Channel.ToString(),request.CauseId).Sequence;
        }
    }
    private void ReconcileEffectsAndLocks()
    {
        ReconcileCloaks();
        foreach(var change in DroneSystem.Reconcile(World))Emit(CombatEventKind.DroneStateChanged,change.OwnerId,change.DroneId,reason:change.Reason,drone:change);
        foreach(var change in FighterSystem.Reconcile(World))Emit(CombatEventKind.FighterStateChanged,change.OwnerId,change.SquadronId,reason:change.Reason,fighter:change);
        foreach(var service in World.FighterServices){
            var owner=World.Ships.Single(s=>s.Id==service.SquadronId).Fighter!.Settings.OwnerId;
            if(service.StartSequence is null){service.StartSequence=World.EventSequence+1;Emit(CombatEventKind.FighterServiceStarted,owner,service.SquadronId,service.Id,reason:FighterServiceSystem.RuleVersion,fighterService:Wire.Clone(service));}
            if(service.Status!="pending"&&service.EndSequence is null){service.EndSequence=World.EventSequence+1;
                Emit(service.Status=="completed"?CombatEventKind.FighterServiceCompleted:CombatEventKind.FighterServiceCancelled,owner,service.SquadronId,service.Id,reason:service.Reason,fighterService:Wire.Clone(service));}
        }
        foreach(var ship in World.Ships.Where(s=>s.Navigation?.Status=="active")){
            var target=World.Ships.Single(s=>s.Id==ship.Navigation!.Request.TargetId);
            var reason=ship.Destroyed?"SOURCE_DESTROYED":target.Destroyed?"TARGET_DESTROYED":!DroneSystem.InSpace(target)?"TARGET_NOT_IN_SPACE":null;
            if(reason is not null){ship.Navigation=ship.Navigation! with{Status="ended",EndReason=reason,EndTripId=reason=="TARGET_NOT_IN_SPACE"?World.SpatialTrips.SingleOrDefault(t=>t.Plan.ShipId==target.Id&&t.Status=="inTransit")?.Plan.Id:null};ship.CommandedVelocity=Vec3.Zero;
                Emit(CombatEventKind.NavigationEnded,ship.Id,target.Id,reason:reason,navigation:ship.Navigation);}
            else if(!SensorSystem.Visible(World,ship.Team,target)){ClearNavigation(ship,"TARGET_NOT_VISIBLE");ship.CommandedVelocity=Vec3.Zero;}
        }
        var previousMotion=World.Ships.ToDictionary(s=>s.Id,s=>s.Motion);
        EffectSystem.Reconcile(World,capabilityQuery,pendingRenewalEffects);
        ActivationScheduling.Reconcile(World);
        foreach(var ship in World.Ships.Where(s=>DroneSystem.InSpace(s)&&s.Motion is not null&&s.Motion!=previousMotion[s.Id]))
            Emit(CombatEventKind.MotionAnchored,ship.Id,reason:previousMotion[ship.Id] is {} prior&&prior.ResponseSeconds!=ship.Motion!.ResponseSeconds?"RESPONSE_CHANGED":"DESIRED_VELOCITY_CHANGED",motion:ship.Motion);
        foreach (var effect in World.Effects.Where(e => e.Status == "ended" && e.EndEventSequence is null))
            effect.EndEventSequence = Emit(CombatEventKind.EffectEnded, effect.SourceId, effect.TargetId, effect.Id,
                reason: effect.EndReason, cause: effect.EndCauseEffectId??effect.CauseId).Sequence;
        foreach(var stop in World.FighterAbilityStops.Where(s=>s.Sequence is null)){
            stop.Sequence=World.EventSequence+1;var activation=World.FighterActivations.Single(a=>a.Sequence==stop.ActivationSequence);
            Emit(CombatEventKind.FighterAbilityStopped,activation.SquadronId,entity:activation.AbilityId,cause:stop.BlockerEffectId,reason:FighterMwd.RuleVersion);
            Events[^1]=Events[^1] with{FighterAbilityStop=Wire.Clone(stop)};
        }
        // Inhibition can end a paid MWD inside effect reconciliation. Stop heat at this same boundary.
        var cancelledHeat=WeaponOverload.Cancelled(World).ToArray();
        foreach(var cycle in cancelledHeat)FinishHeatCycle(cycle,true);
        if(cancelledHeat.Length!=0){WeaponOverload.Reconcile(World);EffectSystem.Reconcile(World,capabilityQuery,pendingRenewalEffects);}
        foreach(var ship in World.Ships)
            if(FighterShieldSystem.Reconcile(World,ship) is {} shieldChange){
                var ev=Emit(CombatEventKind.FighterShieldParametersChanged,ship.Id,ship.Id,reason:FighterShieldSystem.Policy);
                Events[^1]=ev with{FighterShieldChange=shieldChange};
            }
        foreach(var ship in World.Ships)
            if(DefenseCapacitySystem.Reconcile(World,ship) is {} defenseChange){
                var ev=Emit(CombatEventKind.DefenseCapacityChanged,ship.Id,ship.Id,reason:DefenseCapacitySystem.Policy);
                Events[^1]=ev with{DefenseCapacity=defenseChange};
            }
        foreach(var ship in World.Ships)
        foreach(var change in RechargeTimingSystem.Reconcile(World,ship))
        {
            ReserveEvent();
            Events.Add(new CombatEvent(++World.EventSequence,World.TimeUs,CombatEventKind.RechargeTimingChanged.ToString(),ship.Id,ship.Id,change.Resource,change.Amount,ResourceSystem.RuleVersion){RechargeTiming=change});
        }
        foreach(var ship in World.Ships.Where(DroneSystem.InSpace))
        foreach(var ability in ship.Abilities.Where(a=>a.Active&&NativeEntropic.Manages(World,ship,a))){
            var target=World.Ships.FirstOrDefault(s=>s.Id==ability.TargetId);
            if(target is not null&&(target.Position-ship.Position).Length()>ship.Capabilities!.Abilities[ability.Id].Range){
                ability.Active=false;ability.Retry=null;ResetSpool(ship,ability,"OUT_OF_RANGE");Emit(CombatEventKind.EntropicStopped,ship.Id,target.Id,ability.Id,reason:"OUT_OF_RANGE");
            }
        }
        if(pendingRenewalEffects is not null)return;
        foreach (var ship in World.Ships)
        foreach (var (targetId, readyAt) in ship.Locks.ToArray())
        {
            var target = World.Ships.First(s => s.Id == targetId);
            var failure = !DroneSystem.InSpace(ship) ? "SOURCE_UNAVAILABLE" : EffectSystem.LockFailure(World, ship, target);
            if (failure is not null)
            {
                ReleaseLock(ship,targetId,failure);
            }
            else if (!ship.CompletedLocks.Contains(targetId))
            {
                if (ship.LockProgress.TryGetValue(targetId, out var progress))
                {
                    // Preserve work already done; changed resolution affects remaining work only.
                    if(ship.Targeting is not null){
                        var timing=TargetLocking.Refresh(ship,target,World.TimeUs);if(timing is not null)EmitLockTiming(ship,target,timing);
                        ship.Locks[targetId]=TargetLocking.Deadline(ship.LockTimings[targetId]);
                    }else{
                        var remaining = Math.Max(0, 1 - progress) * ship.Capabilities!.LockDurationSeconds!.Value * 1e6;
                        ship.Locks[targetId] = checked(World.TimeUs + (long)Math.Ceiling(remaining));
                        if (progress >= 1 - 1e-12) ship.Locks[targetId] = World.TimeUs;
                    }
                }
                if (ship.Locks[targetId] <= World.TimeUs)
                { ship.CompletedLocks.Add(targetId); ship.LockProgress[targetId] = 1;
                  var lifecycle=LockLifecycles.Complete(World,ship,targetId,World.EventSequence+1);
                  Emit(CombatEventKind.LockCompleted, ship.Id, targetId,cause:lifecycle.CommandId);Events[^1]=Events[^1] with{LockLifecycle=lifecycle}; }
            }
        }
    }

    private void ReleaseLock(ShipState ship,string targetId,string reason,string? cause=null,ScriptSubmission? trigger=null){
        if(!ship.Locks.Remove(targetId))return;
        ship.LockProgress.Remove(targetId);ship.LockTimings.Remove(targetId);ship.CompletedLocks.Remove(targetId);
        var lifecycle=LockLifecycles.End(World,ship,targetId,World.EventSequence+1,reason,cause,trigger);
        Emit(CombatEventKind.LockLost,ship.Id,targetId,reason:reason,cause:cause);
        Events[^1]=Events[^1] with{LockLifecycle=lifecycle};
        foreach(var ability in ship.Abilities.Where(a=>a.Spool.TargetId==targetId||a.MutadaptiveProgress?.TargetId==targetId)){if(NativeEntropic.Manages(World,ship,ability)||NativeMutadaptiveRepair.Is(ability)){ability.Active=false;ability.Retry=null;}ResetSpool(ship,ability,reason);}
    }
    private void ResetSpool(ShipState ship, AbilityState ability, string reason)
    {
        var multiplier = Spooling.Multiplier(ability); var target = ability.Spool.TargetId;
        var prior=ability.Spool.CompletedCycles;
        if (Spooling.Reset(ability)){Emit(CombatEventKind.SpoolReset, ship.Id, target, ability.Id, multiplier, reason);NativeEntropic.Record(World,ship,ability,"reset",target!,prior,reason);}
        if(NativeMutadaptiveRepair.Reset(ability) is {} repairPrior){
            Emit(CombatEventKind.SpoolReset,ship.Id,repairPrior.TargetId,ability.Id,NativeMutadaptiveRepair.Multiplier(ability.MutadaptiveRepair!,repairPrior.CompletedCycles),reason);
            NativeMutadaptiveRepair.RecordReset(World,ship,ability,repairPrior,reason);
        }
    }

    private void UpdateNavigation()
    {
        if(World.TimeUs%NavigationSystem.SampleIntervalUs!=0)return;
        var guided=World.Ships.Where(s=>DroneSystem.InSpace(s)&&s.Navigation?.Status=="active"&&s.Navigation.Sample?.TimeUs!=World.TimeUs).OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();
        if(guided.Length==0)return;
        var snapshot=World.Ships.ToDictionary(s=>s.Id,s=>(s.Position,s.Velocity));
        foreach(var ship in guided){
            var nav=ship.Navigation!;var target=snapshot[nav.Request.TargetId];
            var sample=NavigationSystem.Compute(nav.Request,World.TimeUs,snapshot[ship.Id].Position,target.Position,target.Velocity,
                ship.Capabilities!.MaxSpeed,ship.Capabilities.InertiaSeconds??0) with{EffectSequence=World.EventSequence};
            ship.Navigation=nav with{Sample=sample};ship.CommandedVelocity=sample.CommandedVelocity;
            Emit(CombatEventKind.NavigationSampled,ship.Id,nav.Request.TargetId,amount:sample.DistanceMeters,reason:nav.Request.Mode,navigation:ship.Navigation);
        }
    }
    private void ClearNavigation(ShipState ship,string reason)
    {
        if(ship.Navigation is {Status:"active"} nav)
            Emit(CombatEventKind.NavigationEnded,ship.Id,nav.Request.TargetId,reason:reason,navigation:nav with{Status="ended",EndReason=reason});
        ship.Navigation=null;ship.PointGuidance=null;
    }

    private string? StartReload(ShipState ship,AbilityState a,ScriptSubmission? submission=null)
    {
        if(NativeAncillaryRepair.Is(a)&&a.Active)return "ANCILLARY_RELOAD_REQUIRES_STOP";
        if(NativeCloaking.ActionFailure(ship,World.TimeUs,CloakedAction.Reload) is string failure)return failure;
        var key=a.ReloadSettings?.CargoKey;var before=key is null?0:ship.AmmoCargo[key];
        var error=ReloadSystem.Start(a,World.TimeUs,ship.AmmoCargo);
        if(error is null){a.Retry=null;ResetSpool(ship,a,"RELOAD_STARTED");Emit(CombatEventKind.ReloadStarted,ship.Id,entity:a.Id,amount:a.Reload.Reserved,reason:ReloadSystem.RuleVersion,
            ammoCargo:key is null?null:new(key,before,ship.AmmoCargo[key],a.Reload.Reserved,"reserve"));
            var life=ReloadLifecycles.Start(World,ship,a,World.EventSequence,submission);Events[^1]=Events[^1] with{ReloadLifecycle=life};}
        return error;
    }
    private void ResolveReloads()
    {
        ResolveCrystals();
        ResolveScripts();
        foreach(var change in World.ChargeChanges.Where(c=>c.Status=="pending").OrderBy(c=>c.ShipId,StringComparer.Ordinal).ThenBy(c=>c.AbilityId,StringComparer.Ordinal).ToArray()){
            var source=World.Ships.Single(s=>s.Id==change.ShipId);var cancelled=!DroneSystem.InSpace(source)||ModuleThermal.IsBurned(source,change.AbilityId);
            if(cancelled||change.DueAtUs<=World.TimeUs){
                ChargeSwitching.Finish(World,source,change,cancelled,World.EventSequence+1);
                EmitCharge(cancelled?CombatEventKind.ChargeChangeCancelled:CombatEventKind.ChargeChangeCompleted,change);
            }
        }
        foreach(var ship in World.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal))
        foreach(var a in ship.Abilities.Where(a=>a.Reload.DueAtUs is not null).OrderBy(a=>a.Id,StringComparer.Ordinal))
            if(!DroneSystem.InSpace(ship)||ModuleThermal.IsBurned(ship,a.Id)||a.Reload.DueAtUs<=World.TimeUs){
                var cancelled=!DroneSystem.InSpace(ship)||ModuleThermal.IsBurned(ship,a.Id);var key=a.ReloadSettings?.CargoKey;var before=key is null?0:ship.AmmoCargo[key];
                var count=ReloadSystem.Finish(a,cancelled,ship.AmmoCargo);
                Emit(cancelled?CombatEventKind.ReloadCancelled:CombatEventKind.ReloadCompleted,ship.Id,entity:a.Id,amount:count,
                    reason:ship.Destroyed?"SOURCE_DESTROYED":ModuleThermal.IsBurned(ship,a.Id)?"MODULE_BURNED_OUT":cancelled?"SOURCE_NOT_IN_SPACE":ReloadSystem.RuleVersion,
                    ammoCargo:key is null?null:new(key,before,ship.AmmoCargo[key],count,cancelled?"return":"load"));
                var life=ReloadLifecycles.End(World,ship,a,World.EventSequence,cancelled,Events[^1].Reason!);Events[^1]=Events[^1] with{ReloadLifecycle=life};
            }
        foreach(var ship in World.Ships.Where(DroneSystem.InSpace).OrderBy(s=>s.Id,StringComparer.Ordinal))
        foreach(var a in ship.Abilities.Where(a=>a.ReloadSettings?.Automatic==true&&a.Reload.DueAtUs is null&&a.Activations>0&&a.ReadyAtUs<=World.TimeUs&&!AmmunitionSystem.HasEnough(a)).OrderBy(a=>a.Id,StringComparer.Ordinal))
            if((NativeBomb.Source(World,ship,a) is not null||NativeDefender.Is(a)||NativeAncillaryRepair.StoppedReload(a))&&!ModuleThermal.IsBurned(ship,a.Id)&&AmmoCargoSystem.Available(a,ship.AmmoCargo)>0)StartReload(ship,a);
    }

    private void ApplyIntent(string team, Intent intent)
    {
        var submission=ScriptFeedback.Begin(World,team,intent);
        if (string.IsNullOrWhiteSpace(intent.CommandId) || intent.CommandId.Length > 128)
        { var rejected=Emit(CombatEventKind.CommandRejected, team, reason: "INVALID_COMMAND_ID");ScriptFeedback.Receipt(World,team,submission,rejected,ScriptFeedbackStatus.rejected);return; }
        var key = CommandIdentity.Key(team,intent.CommandId);
        var hash = Wire.Hash(intent);
        if (World.Commands.TryGetValue(key, out var previous))
        { var duplicate=previous==hash;var repeated=Emit(duplicate?CombatEventKind.CommandRepeated:CombatEventKind.CommandRejected,team,reason:duplicate?"DUPLICATE_COMMAND":"COMMAND_ID_REUSED",cause:intent.CommandId);
            ScriptFeedback.Receipt(World,team,submission,repeated,duplicate?ScriptFeedbackStatus.duplicate:ScriptFeedbackStatus.rejected);return; }
        World.Commands[key] = hash;
        var ship = World.Ships.FirstOrDefault(s => s.Id == intent.EntityId);
        var ability = ship?.Abilities.FirstOrDefault(a => a.Id == intent.AbilityId);
        var target = World.Ships.FirstOrDefault(s => s.Id == intent.TargetId && DroneSystem.InSpace(s) && SensorSystem.Visible(World,team,s));
        string? error = intent.ObservedRevision != World.Revision ? "STALE_OBSERVATION"
            : ship is null || ship.Team != team ? "NOT_OWNED" : ship.Destroyed ? "ENTITY_DESTROYED" : ship.SpatialPresence!="local"&&!NativeCloaking.TransitCommand(ship,intent)?"SOURCE_NOT_IN_SPACE":null;
        if(error is null)error=Doomsdays.CommandFailure(World,ship!,intent,ability);
        if(error is null)error=TransportDoomsdays.CommandFailure(World,ship!,ability,intent);
        if(error is null)error=BeamDoomsdays.CommandFailure(World,ship!,ability,intent);
        if(error is null&&ship!.Observatory is not null)error="OBSERVATORY_PASSIVE";
        if(error is null&&ship!.Drone is not null)error=DroneSystem.ControlFailure(World,ship);
        if(error is null&&ship!.Fighter is not null)error=FighterSystem.ControlFailure(World,ship);
        if(error is null&&intent.HackingUtilityId is not null&&intent.Kind!="UseHackingUtility")error="HACKING_UTILITY_COMMAND_REQUIRED";
        if(error is null&&intent.HackingNodeId is not null&&intent.Kind is not("HackNode" or "UseHackingUtility"))error="HACKING_NODE_COMMAND_REQUIRED";
        if(error is null&&intent.DirectionalScan is not null&&intent.Kind!="ScanDirectional")error="DIRECTIONAL_SCAN_COMMAND_REQUIRED";
        if(error is null)error=EntityCommandPolicy.Failure(ship!,intent);
        if(error is null)error=JumpCloakCommand(ship!,intent);
        if(error is null)error=NativeCloaking.CommandFailure(ship!,intent,ability,World.TimeUs);
        Action? acceptedCommit=null;
        if(error is null&&ability is not null&&ModuleThermal.IsBurned(ship!,ability.Id)&&intent.Kind is "ActivateAbility" or "SetWeaponOverload" or "SetModuleOverload" or "ReloadAbility" or "ChangeCharge" or "ChangeScript")error="MODULE_BURNED_OUT";
        if(error is null&&intent.Kind=="ActivateAbility"&&ability is not null)error=NativeEmergencyHull.ActivationFailure(World,ship!,ability);
        if(error is null&&intent.Kind=="ActivateAbility"&&ability is not null)error=NativeBreachControl.ActivationFailure(World,ship!,ability);
        if(error is null&&intent.Kind=="ActivateAbility"&&NaniteRepairSystem.Pending(World,ship!.Id,intent.AbilityId))error="NANITE_MODULE_REPAIRING";
        if (error is null)
        {
            switch (intent.Kind)
            {
                case "RepairModule":error=StartNanite(ship!,intent);break;
                case "StopModuleRepair":error=StopNanite(ship!,intent);break;
                case "EngageDrone":
                case "ReturnDrone": error=AssignDroneTask(ship!,intent,submission);break;
                case "LaunchStasisProbe":error=PrepareStasisProbeLaunch(ship!,intent,out acceptedCommit);break;
                case "LaunchWarpProbe":error=PrepareWarpProbeLaunch(ship!,intent,out acceptedCommit);break;
                case "LaunchProbes":case "RecallProbes":error=ProbeCommand(ship!,intent);break;
                case "StartHacking":case "HackNode":case "UseHackingUtility":case "CancelHacking":error=PrepareHacking(ship!,intent,out acceptedCommit);break;
                case "ScanDirectional":error=ScanDirectional(ship!,intent);break;
                case "ScanMining": error=StartMiningSurvey(ship!,intent);break;
                case "Collect": error=ship!.Drone is not null?AssignDroneTask(ship,intent,submission):SalvageModules.Contains(World,ship.Id,intent.AbilityId)?CollectSalvageModule(ship,intent):CollectMiningModule(ship,intent);break;
                case "MoveFighter": error=MoveFighter(ship!,intent);break;
                case "StopCollection": error=ship!.Drone is not null?StopDroneCollection(ship,intent):SalvageModules.Contains(World,ship.Id,intent.AbilityId)?StopSalvageModule(ship,intent):StopMiningModule(ship,intent);break;
                case "DeployObservatory":
                    error=DeployObservatory(ship!,intent);break;
                case "RequestWarp":
                    error=StartWarpRequest(ship!,intent);break;
                case "CancelWarp":
                    if(WarpEntry.Pending(World,ship!.Id) is not {} request)error="WARP_NOT_PREPARING";
                    else EndWarpRequest(request,"MANUAL_CANCEL",intent);break;
                case "ServiceFighter":
                    error=FighterServiceSystem.Command(World,ship!,intent.TargetId,out var serviceChange);
                    if(serviceChange is not null){
                        var changed=Emit(CombatEventKind.FighterStateChanged,ship!.Id,intent.TargetId,cause:intent.CommandId,reason:serviceChange.Reason,fighter:serviceChange);
                        World.FighterServices.Single(s=>s.SquadronId==intent.TargetId&&s.Status=="pending").Origin=FighterServiceOrigins.Capture(World,team,intent,submission,changed.Sequence);
                    }
                    break;
                case "LaunchFighter":
                case "RecallFighter":
                    error=FighterSystem.Command(World,ship!,intent.TargetId,intent.Kind=="RecallFighter",out var fighterChange);
                    if(fighterChange is not null){
                        var changed=Emit(CombatEventKind.FighterStateChanged,ship!.Id,intent.TargetId,cause:intent.CommandId,reason:fighterChange.Reason,fighter:fighterChange);
                        if(intent.Kind=="RecallFighter"){
                            var recalled=World.Ships.Single(s=>s.Id==intent.TargetId);
                            if(recalled.Fighter!.Settings.Service is not null)recalled.Fighter=recalled.Fighter with{ServiceRecallOrigin=FighterServiceOrigins.Capture(World,team,intent,submission,changed.Sequence)};
                        }
                        if(intent.Kind=="RecallFighter")foreach(var jump in World.FighterJumps.Where(j=>j.SquadronId==intent.TargetId&&j.Status=="preparing")){
                            jump.RecallIntent=Wire.Clone(intent);jump.RecallAtUs=World.TimeUs;jump.RecallSequence=changed.Sequence;
                        }
                    }
                    break;
                case "LaunchDrone":
                case "RecallDrone":
                    error=DroneSystem.Command(World,ship!,intent.TargetId,intent.Kind=="RecallDrone",out var droneChange);
                    if(droneChange is not null)Emit(CombatEventKind.DroneStateChanged,ship!.Id,intent.TargetId,cause:intent.CommandId,reason:droneChange.Reason,drone:droneChange);
                    break;
                case "LockTarget":
                    if (target is null || target.Id == ship!.Id) error = "TARGET_UNAVAILABLE";
                    else if (EffectSystem.LockFailure(World, ship!, target) is string failure) error = failure;
                    else if (!ship!.Locks.ContainsKey(target.Id))
                    {
                        if(TargetCounts.AdmissionFailure(ship,target.Id) is string limitFailure){error=limitFailure;break;}
                        if(ship.Targeting is not null){try{var timing=new TargetLockTiming(World.TimeUs,0,TargetLocking.Sample(ship,target));ship.LockTimings[target.Id]=timing;ship.Locks[target.Id]=TargetLocking.Deadline(timing);ship.LockProgress[target.Id]=0;EmitLockTiming(ship,target,timing);}catch(EngineException e){error=e.Code;}}
                        else{ship.Locks[target.Id] = checked(World.TimeUs + (long)Math.Ceiling(ship.Capabilities!.LockDurationSeconds!.Value * 1e6)); ship.LockProgress[target.Id] = 0;}
                        if(error is null){var lifecycle=LockLifecycles.Start(World,ship,target.Id,submission,World.EventSequence+1);
                            Emit(CombatEventKind.LockStarted,ship.Id,target.Id,entity:lifecycle.Id,cause:submission.CommandId);Events[^1]=Events[^1] with{LockLifecycle=lifecycle};}
                    }
                    break;
                case "UnlockTarget":
                    if(intent.TargetId is null||intent.TargetId==ship!.Id||!World.Ships.Any(s=>s.Id==intent.TargetId))error="TARGET_UNAVAILABLE";
                    else ReleaseLock(ship!,intent.TargetId,"MANUAL_UNLOCK",trigger:submission);
                    break;
                case "ChangeScript":
                    if(ability is null)error="UNKNOWN_ABILITY";
                    else{error=ScriptSwitching.Start(World,ship!,ability,intent.ScriptKey,out var change,submission,intent);if(change is not null)EmitScript(CombatEventKind.ScriptChangeStarted,change);}
                    break;
                case "SetModuleOverload":
                case "SetWeaponOverload":
                    error=WeaponOverload.Request(World,ship!,ability,intent.Overheated,out var overloadRequest);
                    if(overloadRequest is not null){var requestEvent=Emit(CombatEventKind.WeaponOverloadRequested,ship!.Id,entity:ability!.Id,cause:intent.CommandId);Events[^1]=requestEvent with{OverloadRequest=overloadRequest};}
                    break;
                case "ActivateAbility":
                    if(intent.AbilityId is string cloakId&&ship!.Cloaks.ContainsKey(cloakId)){error=ChangeCloak(ship,cloakId,true,intent);break;}
                    if (ability is null) error = "UNKNOWN_ABILITY";
                    else if(ability.Mechanism=="stasisProbeLauncher")error="STASIS_PROBE_TASK_COMMAND_REQUIRED";
                    else if(ability.Mechanism=="warpProbeLauncher")error="WARP_PROBE_TASK_COMMAND_REQUIRED";
                    else if(ability.Mechanism=="probeLauncher")error="PROBE_TASK_COMMAND_REQUIRED";
                    else if(CycleModeRuntime.IsMode(ability)&&CycleModeRuntime.All(World).Any(p=>p.SourceId==ship!.Id&&p.AbilityId==ability.Id&&p.Status=="active"))error=ability.Bastion is null?"MODE_CYCLE_ACTIVE":"BASTION_CYCLE_ACTIVE";
                    else if(CrystalSwitching.Failure(ship!,ability) is string crystalFailure)error=crystalFailure;
                    else if(NativeBomb.Failure(World,ship!,ability) is string bombFailure)error=bombFailure;
                    else if(NativeDefender.ActivationFailure(World,ship!,ability) is string defenderFailure)error=defenderFailure;
                    else if(FighterSystem.ActivationFailure(World,ship!,ability) is string fighterFailure)error=fighterFailure;
                    else if(ActionConstraintSystem.ActivationFailure(World,ship!,ability) is string inhibited)error=inhibited;
                    else if(ability.Mechanism=="burstProjector"){
                        error=NativeBurstProjector.CommandFailure(World,ship!,ability,intent);
                        if(error is null){ability.BeamAim=intent.AimPoint! with{};ability.Active=true;ability.Retry=null;ability.TargetId=ship!.Id;}
                    }
                    else if(NativeDefender.Is(ability)){
                        if(intent.TargetId is not null&&intent.TargetId!=ship!.Id)error="DEFENDER_SELF_TARGET_REQUIRED";
                        else if(ability.Reload.DueAtUs is not null||ability.ChargeChangeId is not null)error="RELOAD_IN_PROGRESS";
                        else if(!AmmunitionSystem.HasEnough(ability))error="NO_AMMO";
                        else{ability.Active=true;ability.Retry=null;ability.TargetId=null;}
                    }
                    else if(NativeAutoTargeting.Is(ability)){
                        if(intent.TargetId is not null)error="AUTO_TARGETING_TARGET_FORBIDDEN";
                        else if(ScriptSwitching.Pending(World,ship!.Id,ability.Id))error="SCRIPT_CHANGE_IN_PROGRESS";
                        else if(ability.Reload.DueAtUs is not null||ability.ChargeChangeId is not null)error="RELOAD_IN_PROGRESS";
                        else{ability.Active=true;ability.Retry=null;ability.TargetId=null;}
                    }
                    else if(ScriptSwitching.Pending(World,ship!.Id,ability.Id))error="SCRIPT_CHANGE_IN_PROGRESS";
                    else if(ability.Reload.DueAtUs is not null||ability.ChargeChangeId is not null)error="RELOAD_IN_PROGRESS";
                    else if(ability.Effects.Any(e=>e.Channel==EffectChannel.ScanResolution)&&target is not null&&target.Targeting is null)error="TARGET_SCAN_RESOLUTION_UNAVAILABLE";
                    else if(ability.Effects.Any(e=>e.SensorDampening)&&target is not null&&target.SensorDampeningReceiver is null)error="TARGET_SENSOR_DEFENSE_REQUIRED";
                    else if(target is not null&&ability.Effects.Select(e=>ModuleActivationBlocks.TargetFailure(World,target,e)??FighterJump.TargetFailure(target,e)??WarpDisruption.TargetFailure(World,target,e)).FirstOrDefault(f=>f is not null) is string warpFailure)error=warpFailure;
                    else if(target is not null&&ability.Effects.Select(e=>EcmSystem.Failure(ship!,target,e)).FirstOrDefault(f=>f is not null) is string ecmFailure)error=ecmFailure;
                    else if(target is not null&&ability.Effects.Select(e=>SensorStrength.Failure(target,e)??SensorBoosting.Failure(World,target,e,ship!.Id)??RemoteTrackingBoosting.TargetFailure(World,target,e)).FirstOrDefault(f=>f is not null) is string sensorSupportFailure)error=sensorSupportFailure;
                    else if(ability.FighterJump is not null&&!FighterJump.DirectionValid(intent.Direction))error="FIGHTER_JUMP_DIRECTION";
                    else if(ability.Mechanism is "beamDoomsday" or "transportDoomsday") {ability.BeamAim=intent.AimPoint;ability.BeamEndAim=intent.EndAimPoint;ability.Active=true;ability.Retry=null;ability.TargetId=ship!.Id;}
                    else if(Mechanisms.SelfTargeted(ability)) {
                        if(intent.TargetId is not null&&intent.TargetId!=ship!.Id)error="SELF_TARGET_REQUIRED";
                        else{if(ability.FighterJump is not null)ability.FighterJumpDirection=intent.Direction;ability.Active=true;ability.Retry=null;ability.TargetId=ship!.Id;}
                    }
                    else if (ability.Mechanism is not ("pulse" or "bomb") && target is null) error = "TARGET_UNAVAILABLE";
                    else if (ability.Mechanism is not ("pulse" or "bomb") && EffectSystem.LockFailure(World, ship!, target!) is string failure) error = failure;
                    else {
                        if (ability.TargetId != target?.Id) ResetSpool(ship!, ability, "TARGET_CHANGED");
                        ability.Active = true; ability.Retry=null; ability.TargetId = target?.Id;
                    }
                    break;
                case "SetBombDirection":
                    if(ability?.Bomb is null)error="BOMB_ABILITY_REQUIRED";
                    else if(NativeBomb.Source(World,ship!,ability) is not null)error="NATIVE_BOMB_FORWARD_DIRECTION";
                    else if(intent.Direction is null)error="BOMB_DIRECTION";
                    else{try{ability.BombDirection=BombSystem.Direction(intent.Direction);ability.BombAimPoint=null;}catch(EngineException e){error=e.Code;}}
                    break;
                case "SetBombTargetPoint":
                    if(ship!.Fighter is null||ability?.Bomb is null)error="FIGHTER_BOMB_ABILITY_REQUIRED";
                    else if(intent.AimPoint is null)error="BOMB_AIM_POINT_REQUIRED";
                    else {try{
                        WorldFactory.CheckVector(intent.AimPoint);
                        if(intent.AimPoint==ship.Position)error="BOMB_AIM_AT_SOURCE";
                        else {_=BombSystem.PointDirection(ship.Position,intent.AimPoint);ability.BombAimPoint=intent.AimPoint;}
                    }catch(EngineException e){error=e.Code;}}
                    break;
                case "DeactivateAbility":
                    if(intent.AbilityId is string decloakId&&ship!.Cloaks.ContainsKey(decloakId)){error=ChangeCloak(ship,decloakId,false,intent);break;}
                    if (ability is null) error = "UNKNOWN_ABILITY"; else { ability.Active = false; ability.Retry=null; ResetSpool(ship!, ability, "DEACTIVATED"); }
                    break;
                case "ReloadAbility":
                    error=ability is null?"UNKNOWN_ABILITY":StartReload(ship!,ability,submission);
                    break;
                case "ChangeCharge":
                    if(ability is null)error="UNKNOWN_ABILITY";
                    else {error=ChargeSwitching.Start(World,ship!,ability,intent.ChargeKey,out var change,submission,intent);if(change is not null){EmitCharge(CombatEventKind.ChargeChangeStarted,change);if(NativeEntropic.Manages(World,ship!,ability)){ability.Active=false;ResetSpool(ship!,ability,"CHARGE_CHANGE_STARTED");}}}
                    break;
                case "SwitchMode":
                    error = ModeSystem.Switch(World, ship!, intent.ModeId, out var transition);
                    if (transition is not null) Emit(CombatEventKind.ModeChanged, ship!.Id, entity: ship.Id, cause: intent.CommandId, mode: transition);
                    break;
                case "ChangeCrystal":
                    error=CrystalSwitching.Start(World,ship!,intent,submission);
                    if(error is null)EmitCrystal(CombatEventKind.CrystalChangeStarted,ship!);
                    break;
                case "CancelCrystalChange":
                    if(intent.CrystalExchangeId is not {} crystalId||ship!.CrystalLedger?.Schedule.Pending.ContainsKey(crystalId)!=true)error="CRYSTAL_EXCHANGE_MISSING";
                    else{CrystalSwitching.Finish(World,ship,crystalId,true,"MANUAL_CANCEL",submission,intent);EmitCrystal(CombatEventKind.CrystalChangeCancelled,ship);}
                    break;
                case "SetVelocity":
                    if (intent.Velocity is null) error = "INVALID_VECTOR";
                    else
                    {
                        try { WorldFactory.CheckVector(intent.Velocity); }
                        catch (EngineException) { error = "INVALID_VECTOR"; }
                        if (error is null && intent.Velocity.Length() > Math.Max(EffectSystem.Query(World, ship!.Id, false).MaxSpeed,ship!.Capabilities!.MaxSpeed)) error = "SPEED_LIMIT";
                        if (error is null) { CancelWarpForNavigation(ship!,intent);ClearNavigation(ship!,"MANUAL_VELOCITY");ship!.CommandedVelocity = intent.Velocity; if(ship.InertiaSeconds is null)ship.Velocity = intent.Velocity; }
                    }
                    break;
                case "Navigate":
                    if(intent.Navigation is null)error="NAVIGATION_REQUEST";
                    else{
                        try{NavigationSystem.ValidateRequest(intent.Navigation);}catch(EngineException e){error=e.Code;}
                        var navTarget=World.Ships.FirstOrDefault(s=>s.Id==intent.Navigation.TargetId&&DroneSystem.InSpace(s)&&SensorSystem.Visible(World,team,s));
                        if(error is null&&(navTarget is null||navTarget.Id==ship!.Id))error="TARGET_UNAVAILABLE";
                        if(error is null){CancelWarpForNavigation(ship!,intent);ClearNavigation(ship!,"REPLACED");ship!.Navigation=new(intent.Navigation,World.TimeUs);
                            Emit(CombatEventKind.NavigationStarted,ship.Id,navTarget!.Id,cause:intent.CommandId,navigation:ship.Navigation);}
                    }
                    break;
                case "StopNavigation":
                    CancelWarpForNavigation(ship!,intent);ClearNavigation(ship!,"STOP_NAVIGATION");ship!.CommandedVelocity=Vec3.Zero;
                    break;
                default: error = "INTENT_UNSUPPORTED"; break;
            }
        }
        var receipt=Emit(error is null ? CombatEventKind.CommandAccepted : CombatEventKind.CommandRejected, ship?.Id ?? team, intent.TargetId,
            intent.AbilityId, reason: error, cause: intent.CommandId);
        ScriptFeedback.Receipt(World,team,submission,receipt,error is null?ScriptFeedbackStatus.accepted:ScriptFeedbackStatus.rejected,true);
        if(error is null)acceptedCommit?.Invoke();
        if(error is null&&intent.Kind=="DeactivateAbility"){
            var bastionIndex=World.BastionCycles.FindIndex(p=>p.SourceId==intent.EntityId&&p.AbilityId==intent.AbilityId&&p.Status=="active");
            if(bastionIndex>=0)World.BastionCycles[bastionIndex]=BastionCycle.RequestStop(World.BastionCycles[bastionIndex],World.TimeUs,receipt.Sequence);
            var modeIndex=World.CycleModes.FindIndex(p=>p.SourceId==intent.EntityId&&p.AbilityId==intent.AbilityId&&p.Status=="active");
            if(modeIndex>=0)World.CycleModes[modeIndex]=ModeCycle.RequestStop(World.CycleModes[modeIndex],World.TimeUs,receipt.Sequence);
            var index=World.ShipJumps.FindIndex(j=>j.SourceId==intent.EntityId&&j.AbilityId==intent.AbilityId&&j.Status=="preparing");
            if(index>=0&&World.ShipJumps[index].StopIntent is null)World.ShipJumps[index]=World.ShipJumps[index] with{StopIntent=Wire.Clone(intent)};
        }
    }

    private void Advance(long nextUs)
    {
        if (nextUs <= World.TimeUs) throw new EngineException("CLOCK_STALLED", "Clock did not advance.");
        var dt = (nextUs - World.TimeUs) / 1e6;
        foreach(var bomb in World.Bombs.Where(b=>b.Status=="inFlight"))bomb.Position=BombSystem.PositionAt(bomb,nextUs,World.ShipJumps);
        foreach (var ship in World.Ships.Where(s => !s.Destroyed))
        {
            ResourceSystem.Materialize(ship,nextUs);
            if(!DroneSystem.InSpace(ship))continue;
            MotionSystem.Advance(ship,nextUs,dt);
            foreach (var id in ship.LockProgress.Keys.Where(id => !ship.CompletedLocks.Contains(id)).ToArray())
                ship.LockProgress[id] = ship.Targeting is null?Math.Min(1, ship.LockProgress[id] + dt / ship.Capabilities!.LockDurationSeconds!.Value):TargetLocking.Progress(ship.LockTimings[id],nextUs);
        }
        foreach (var missile in World.Missiles.Where(m => m.Status == "inFlight" && !m.ReadyToImpact))
        {
            Vec3 position;
            if(missile.TargetKind=="bomb"){
                var bomb=World.Bombs.Single(b=>b.Id==missile.TargetId);if(bomb.Status!="inFlight")continue;position=bomb.Position;
            }else{
                var target=World.Ships.First(s=>s.Id==missile.TargetId);if(!DroneSystem.InSpace(target))continue;position=target.Position;
            }
            var delta = position - missile.Position; var distance = delta.Length();
            if (distance <= missile.Speed * dt)
            { missile.Position = position; missile.ReadyToImpact = true; }
            else missile.Position += delta * (missile.Speed * dt / distance);
        }
        World.TimeUs = nextUs; World.Revision++;
    }
    private void EmitCharge(CombatEventKind kind,ChargeChange change)
    {
        var ev=Emit(kind,change.ShipId,entity:change.AbilityId,amount:change.Reserved,reason:ChargeSwitching.RuleVersion);
        Events[^1]=ev with{ChargeChange=Wire.Clone(change)};
    }
    private void FinishHeatCycle(WeaponHeatCycle c,bool cancelled){WeaponOverload.Finish(World,c,World.EventSequence+1,cancelled);var ev=Emit(cancelled?CombatEventKind.WeaponHeatCycleCancelled:CombatEventKind.WeaponHeatCycleCompleted,c.ShipId,entity:c.AbilityId,cause:c.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));Events[^1]=ev with{WeaponHeatCycle=Wire.Clone(c)};}
    private void ResolveThermalDamage(IReadOnlyList<WeaponHeatCycle> due){
        var rolls=ModuleThermal.Sample(World,due);if(World.ThermalDamageRolls.Count+rolls.Count>100000)throw new EngineException("THERMAL_DAMAGE_BUDGET","Thermal history limit reached.");
        foreach(var draft in rolls){var roll=draft with{Sequence=World.EventSequence+1};ModuleThermal.Apply(World,roll);var ev=Emit(CombatEventKind.ModuleThermalDamage,roll.ShipId,entity:roll.RecipientModuleId,amount:roll.AppliedDamage,cause:roll.CycleActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));Events[^1]=ev with{ThermalDamage=roll};}
        foreach(var (ship,module) in ModuleThermal.Burnouts(World))BurnModule(ship,module,ModuleThermal.RuleVersion);
    }
    private void BurnModule(ShipState ship,string module,string rule){
        var ability=ship.Abilities.SingleOrDefault(a=>a.Id==module);
        var burnout=new ModuleBurnout(ship.Id,module,World.TimeUs,World.EventSequence+1){RuleVersion=rule,ActivationCount=ability?.Activations,PaidReadyAtUs=ability?.ReadyAtUs};
        if(rule==NativeEmergencyHull.Policy)NativeEmergencyHull.ApplyBurnout(World,burnout);else if(rule==NativeBreachControl.Policy)NativeBreachControl.ApplyBurnout(World,burnout);else ModuleThermal.Burn(World,burnout);
        var ev=Emit(CombatEventKind.ModuleBurnedOut,ship.Id,entity:module,reason:rule);Events[^1]=ev with{ModuleBurnout=burnout};
        if(ability is not null){ability.Active=false;ability.Retry=null;ResetSpool(ship,ability,"MODULE_BURNED_OUT");}
    }
    private void EmitActivationFailure(ShipState ship,AbilityState a,long cycle,string reason){
        if(NativeReactiveArmor.Is(a)){a.Active=false;NativeReactiveArmor.Reset(a);}
        var retry=ActivationScheduling.Failed(a,World.TimeUs,cycle,reason);var ev=Emit(CombatEventKind.ActivationFailed,ship.Id,a.TargetId,a.Id,reason:reason);Events[^1]=ev with{ActivationFailure=retry};
    }
    private void EmitScript(CombatEventKind kind,ScriptChange change){var ev=Emit(kind,change.ShipId,entity:change.AbilityId,amount:change.ToKey=="none"?0:1,reason:ScriptSwitching.RuleVersion);Events[^1]=ev with{ScriptChange=Wire.Clone(change)};}
    private void ResolveScripts(){foreach(var c in World.ScriptChanges.Where(c=>c.Status=="pending").OrderBy(c=>c.ShipId,StringComparer.Ordinal).ThenBy(c=>c.AbilityId,StringComparer.Ordinal).ToArray()){
        var source=World.Ships.Single(s=>s.Id==c.ShipId);var cancelled=!DroneSystem.InSpace(source)||ModuleThermal.IsBurned(source,c.AbilityId);
        if(cancelled||c.DueAtUs<=World.TimeUs){ScriptSwitching.Finish(World,source,c,cancelled,World.EventSequence+1);EmitScript(cancelled?CombatEventKind.ScriptChangeCancelled:CombatEventKind.ScriptChangeCompleted,c);}
    }}
    private void EmitLockTiming(ShipState source,ShipState target,TargetLockTiming timing)
    {
        var ev=Emit(CombatEventKind.LockTimingChanged,source.Id,target.Id,amount:timing.Sample.DurationSeconds,reason:TargetLocking.TimingVersion);
        Events[^1]=ev with{Targeting=timing};
    }
    private CombatEvent Emit(CombatEventKind kind, string? source = null, string? target = null, string? entity = null,
        double? amount = null, string? reason = null, string? cause = null, EffectRoll? roll = null,
        WeaponSample? weapon = null, ModeTransition? mode = null, LayeredDamageResult? layered = null,RepairOutcome? repair=null,EnergyOutcome? energy=null,TurretShot? turret=null,MissileApplicationResult? missileApplication=null,BombDamageResult? bombDamage=null,VortonOutcome? vorton=null,MotionAnchor? motion=null,NavigationState? navigation=null,DroneTransition? drone=null,AmmunitionSpend? ammunition=null,FighterTransition? fighter=null,FighterActivation? fighterActivation=null,FighterDamage? fighterDamage=null,FighterShot? fighterShot=null,FighterAttackResult? fighterAttack=null,FighterServiceRecord? fighterService=null,AmmoCargoTransfer? ammoCargo=null)
    {
        ReserveEvent();
        var ev = new CombatEvent(++World.EventSequence, World.TimeUs, CombatEventCatalog.Name(kind), source, target, entity, amount, reason, cause, roll, weapon, mode,layered,repair,energy,turret,missileApplication,bombDamage,vorton,motion,navigation,drone,ammunition)
            {Fighter=fighter,FighterActivation=fighterActivation,FighterDamage=fighterDamage,FighterShot=fighterShot,FighterAttack=fighterAttack,FighterService=fighterService,AmmoCargo=ammoCargo};
        Events.Add(ev);InterdictionEmitters.Record(World,ev);ScriptFeedback.Activation(World,ev);ScriptExecutions.Activated(World,ev); return ev;
    }
    private void ReserveEvent(){
        if(EmittedEvents>=Budget.MaximumEvents)Exhaust("SIMULATION_EVENT_BUDGET");
        EmittedEvents++;
    }
    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    private void Exhaust(string code){BudgetExhausted=true;throw new EngineException(code,"Simulation work budget exhausted; no complete result or resumable checkpoint may be published.");}
}
