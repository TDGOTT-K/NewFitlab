namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

internal static class OutputSchema
{
    // Fixed contract, independent of the production projector. # specifies only allowed reference cuts.
    internal static string For(string type) => type switch
    {
        "EveFitInstancePlan" => "InputSha256 Binding SubsetSha256 SourceManifestSha256",
        "EveStaticDataBinding" => "Format SourceCommit BuildNumber OfficialArchiveSha256 ManifestSha256",
        "EveStaticRecord" => "Table Id Status Sources",
        "EveStaticRecordSource" => "File Line",
        "EveStaticFileIdentity" => "Path Bytes Sha256 GitBlob",
        "EveAttributeMetadata" => "Record Name UnitId DefaultValue Stackable MinAttributeId MaxAttributeId",
        "EveUnitMetadata" => "Record Name",
        "EveFitInstanceValue" => "Value Origin Source",
        "EveAttributeValue" => "Status Value UnitId Origin Source",
        "EveFitDeclaredState" => "InstanceId Active SlotIndex",
        "EveFitInstanceDiagnostic" => "Kind Path InstanceId SkillTypeId ActualLevel RequiredLevel",
        "EveTypeDogmaMetadata" => "Record Attributes Effects",
        "EveTypeAttribute" => "AttributeId Value",
        "EveTypeEffect" => "EffectId IsDefault",
        "EveEffectMetadata" => "Record Name CategoryId DischargeAttributeId DurationAttributeId RangeAttributeId "
            + "FalloffAttributeId TrackingSpeedAttributeId Modifiers Status",
        "EveModifierMetadata" => "Function Domain Operation ModifiedAttributeId ModifyingAttributeId "
            + "SkillTypeId GroupId EffectId",
        "EveOrdinaryChargeDetails" or "EveOrdinarySkillDetails" or "EveInstallationIssueDetails"
            or "EveOrdinaryHullDetails" or "EveOrdinaryQualificationDetails"
            => "FieldPath TypeId InstanceId ResourceId Used Limit SkillTypeId Dependencies",
        "EveOrdinaryChargeResult" => "Plan Scope Status CompletedPairs Attempts ValidatedInputs Failure",
        "EveOrdinaryChargePair" => "PairIndex ModuleIndex ModuleInstanceIndex ChargeInstanceIndex Module#id "
            + "Charge#id ModuleDogma ChargeDogma ModuleTypeSource ChargeTypeSource",
        "EveOrdinaryChargeCompletedPair" => "Pair Family",
        "EveOrdinaryChargeAttempt" => "Pair#pair Instance#id InstanceIndex AttributeId ExpectedUnit Raw Definition",
        "EveOrdinaryChargeFailure" => "Category Code Message Details Issues Pair#pair Attempt Barrier",
        "EveOrdinaryChargeIssue" => "Code Message",
        "EveOrdinaryEffectResult" => "Plan Error Succeeded Coverage SemanticBindings StateDiagnostics "
            + "InstallationValidation SkillDiagnostics HullValidation",
        "EveOrdinaryEffectPlan" => "InstancePlan InputSha256 Binding SubsetSha256 SourceManifestSha256 "
            + "Expansions Coverage SemanticBindings",
        "EveOrdinaryEffectError" => "Category Code Path CoverageIndex Declaration",
        "EveDeclarativeEffectError" => "Category Code Path ModifierIndex Detail Source",
        "EveDeclarativeSemanticBinding" => "SourceId EffectId ModifierIndex TargetAttribute BindingState "
            + "TargetIds ConsumerState ExecutionState RuleVersion",
        "EveDeclarativeEffectPlan" => "InputSha256 Binding SubsetSha256 SourceManifestSha256 SourceId EffectId "
            + "State EffectSource Edges",
        "EveDeclarativeEdge" => "Id SourceId SourceAttribute TargetId TargetAttribute Operation "
            + "PenaltyEligible EffectId PenaltyGroup Formula#json",
        "EveOrdinaryEffectCoverage" => "InstanceOrdinal EffectOrdinal SourceId TypeId GroupId CategoryId "
            + "EffectId Name EffectCategoryId IsDefault Online Overheated DeclaredState TypeDogmaSource "
            + "EffectSource State TargetCount Error",
        "EveOrdinaryStateDiagnostic" => "Kind Reason Code Message InstanceId Details Module#id DeclaredState "
            + "ModuleIndex InstanceIndex DogmaSource TypeSource",
        "EveOrdinarySkillDiagnostic" => "Diagnostic Code Message InstanceId Details Origin",
        "EveOrdinarySkillOrigin" => "Target#id Skill#id AttributeId LevelAttributeId RequiredSkill RequiredLevel "
            + "SkillDefinition LevelDefinition SkillLevel SkillLevelDefinition",
        "EveInstallationValidationResult" => "Instances Slots Diagnostics Succeeded",
        "EveInstallationModule" => "Module#id DeclaredState ModuleIndex InstanceIndex InstanceId "
            + "TypeDogma TypeSource DogmaSource",
        "EveInstallationSlotDescription" => "Origin Slot SlotIndex CapacityAttributeId MarkerReference MarkerSource",
        "EveInstallationDiagnostic" => "Kind Code Message InstanceId Details Origin",
        "EveOrdinaryHullResult" => "Plan Scope Status CheckedModules Diagnostics SourceFault",
        "EveOrdinaryHullModule" => "Module#id ModuleIndex InstanceIndex InstanceId TypeDogma Rules",
        "EveOrdinaryHullRule" => "AttributeId Kind Identifier Value Definition",
        "EveOrdinaryHullDiagnostic" => "Code Message InstanceId Details Origin",
        "EveOrdinaryHullSourceFault" => "Code Message Details Issues Module#id ModuleIndex InstanceIndex "
            + "InstanceId AttributeId Value Definition",
        "EveOrdinaryQualificationPlanningResult" => "Plan Error Succeeded",
        "EveOrdinaryQualificationPlanningError" => "Category Path RootError",
        "EveNativeQualificationRootError" => "Category Path",
        "EveOrdinaryQualificationPlan" => "Application#app InstancePlan InstallationValidation#installation "
            + "Slots RootPlan RigSize GroupPlan WeaponPlan FlightPlan TailPlan",
        "AdmittedEveNativeQualificationRootPlan" => "InstancePlan Roots ReloadSpans RootPlanSha256",
        "EveNativeQualificationRoot" => "ItemId AttributeId",
        "EveNativeReloadRootSpan" => "SelectorOrdinal ModuleId ChargeId",
        "EveOrdinaryGroupQualificationPlan" => "Hardpoints Groups",
        "EveOrdinaryHardpointPlan" => "Label AttributeId Members",
        "EveOrdinaryHardpointMember" => "Origin MarkerReference MarkerSource",
        "EveOrdinaryEquipmentGroupPlan" => "GroupId Ranges",
        "EveOrdinaryGroupRangePlan" => "AttributeId Code Members",
        "EveOrdinaryWeaponQualificationPlan" => "ChargeValidation#chargePlan Pairs",
        "EveOrdinaryWeaponPairPlan" => "CompletedPair Pair#pair Installation RootOffset RootCount Roots",
        "EveOrdinaryWeaponRoot" => "Root ExpectedUnit",
        "EveOrdinaryMissileFlightQualificationPlan" or "EveOrdinaryWeaponTailQualificationPlan" => "Pairs",
        "EveOrdinaryMissileFlightPairPlan" => "FinalPairPlan#pairPlan CompletedPair Pair#pair "
            + "Installation RootOffset RootCount Roots",
        "EveOrdinaryWeaponTailPairPlan" => "Precondition PairPlan#pairPlan FlightPlan#flightRef "
            + "RootOffset RootCount Roots",
        "EveOrdinaryWeaponReloadPrecondition" => "PairPlan#pairPlan Pair#pair CompletedPair Installation Kind Reason",
        "EveOrdinaryQualificationResult" => "Plan#qualificationPlan Scope IsComplete PermitsUserReads Failure "
            + "Diagnostics Warnings Resources Reads CompletedWeaponChecks CompletedMissileFlights "
            + "CompletedWeaponTails evaluationQualification=$history",
        "EveOrdinaryEmptyDroneBay" => "CapacityCubicMeters BandwidthMegabitsPerSecond MaximumActive "
            + "ControlRangeMeters CountRead RangeRead CapacityRead BandwidthRead Reads",
        "EveOrdinaryQualificationFailure" => "Kind Code Message ReadIndex Attempt Capability Details Issues "
            + "WeaponContext ReloadContext",
        "EveOrdinaryQualificationDiagnostic" => "Code Message InstanceId Details Origin Sources",
        "EveOrdinaryQualificationResource" => "Id Unit Used Capacity Sources Remaining WithinCapacity",
        "EveNativeQualificationRead" => "ReadIndex Key Slot Status Value Fault Location Source PlanOrdinal",
        "AttributeKey" => "itemId=Item attributeId=Attribute",
        "EveNativeQualificationSource" => "Item#id Definition Unit ExplicitValue Origin BaseSource Modifiers",
        "EveNativeEdgeSource" => "SelectionIndex Selection EffectSource Edge",
        "EveNativeEffectSelection" => "SourceId EffectId",
        "EveNativeQualificationCapability" => "ReadIndex Error Location PlanOrdinal",
        "EveNativeQualificationHistory" => "Status Reads Capability",
        "EveOrdinaryWeaponFailureContext" => "PairPlan#pairPlan Pair#pair Operation OperandReads "
            + "Operands AttemptedValue ArithmeticFault",
        "EveOrdinaryCompletedWeaponCheck" => "PairPlan#pairPlan CompletedPair Pair#pair Installation "
            + "Components CycleSeconds VolleyDamage Turret Missile Reads",
        "EveOrdinaryTurretParameters" => "OptimalRange Tracking SignatureResolution Falloff",
        "EveOrdinaryMissileParameters" => "ExplosionRadius ExplosionVelocity DamageReductionFactor",
        "EveOrdinaryCompletedMissileFlight" => "PairPlan#flightRef FinalWeapon#finalRef CompletedPair Pair#pair "
            + "Installation SpeedMetersPerSecond LifetimeSeconds HitPoints SignatureRadiusMeters Reads",
        "EveOrdinaryCompletedWeaponTail" => "TailPlan#tailRef PairPlan#pairPlan CompletedPair Pair#pair "
            + "Installation Final#finalRef Flight#flightRef Reload Reason NominalDps Reads",
        "EveOrdinaryWeaponReloadResult" => "Inputs Projection Failure PairPlan#pairPlan Pair#pair "
            + "Installation Reads Final#finalRef Succeeded",
        "EveOrdinaryWeaponReloadInputs" => "Final#finalRef PairPlan#pairPlan Pair#pair Installation "
            + "CapacityRead ChargeVolumeRead ReloadRead Reads",
        "EveOrdinaryWeaponReloadProjection" => "MagazineCubicMeters ChargeCubicMeters MagazineCharges "
            + "ReloadSeconds ColdSustainedDps AttributeKeys Scope RuleVersion",
        "EveOrdinaryWeaponReloadFailure" => "Kind Code Message AttemptedValue ArithmeticFault Details Issues",
        _ => throw new InvalidOperationException("No authorized output contract for " + type),
    };

    internal const string Pair = "PairIndex ModuleIndex ModuleInstanceIndex ChargeInstanceIndex Module#id Charge#id";
    internal const string Plan = "InputSha256 Binding SubsetSha256 SourceManifestSha256";
    internal static string Scope6Qualification => For("EveOrdinaryQualificationResult") + " DroneBay";
}
