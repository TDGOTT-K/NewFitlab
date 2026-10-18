using System.Text.Json;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class StaticEffectCoverageTests
{
    [Fact]
    public void TractorBeamRetainsPinnedActivationInputsAndPublishedFittingBearers()
    {
        var effect = Shared.Data.Effect(2255);
        Assert.Equal((NEngine.Data.EffectCategory.Target, 6, 73, 54),
            (effect.Category, effect.DischargeAttributeId, effect.DurationAttributeId, effect.RangeAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 2255);
        Assert.Equal(EffectCoverageCategory.Runtime, entry.Category);
        Assert.Equal(new[] { 4250, 4252, 24348, 24644, 81948, 81949 }, entry.TypeIds);
    }

    [Theory]
    [InlineData(9, 184, -1)]
    [InlineData(263, 168, 328)]
    public void MissileAndBarrageCoverageRetainsPinnedActionMetadata(int id, int count, int falloff)
    {
        var effect = Shared.Data.Effect(id);
        Assert.Equal(NEngine.Data.EffectCategory.Target, effect.Category);
        Assert.True(effect.IsOffensive);
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        Assert.Equal(falloff, effect.FalloffAttributeId);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == id);
        Assert.Equal(count, entry.TypeIds.Count);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
    }

    [Fact]
    public void DebuffLanceHasOnlyActivationBindingsAndKeepsItsPublishedReferences()
    {
        var effect = Shared.Data.Effect(11691);
        Assert.Equal(("debuffLance", NEngine.Data.EffectCategory.Active, true, 6, 73),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive,
                effect.DischargeAttributeId, effect.DurationAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 11691);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Contains("no modifierInfo; discharge 6 and duration 73", entry.Reason);
        Assert.Equal(new[] { 77398, 77399, 77400, 77401 }, entry.TypeIds);
    }
    [Theory]
    [InlineData(21, EffectCoverageStatus.Implemented)]
    [InlineData(16, EffectCoverageStatus.Implemented)]
    [InlineData(132, EffectCoverageStatus.Implemented)] // Profile substitutes an actual attribute write.
    [InlineData(11, EffectCoverageStatus.NoStaticAttributeEffect)]
    [InlineData(4, EffectCoverageStatus.NoStaticAttributeEffect)]
    [InlineData(10, EffectCoverageStatus.NoStaticAttributeEffect)]
    [InlineData(34, EffectCoverageStatus.NoStaticAttributeEffect)]
    [InlineData(6201, EffectCoverageStatus.NoStaticAttributeEffect)] // Existing explicit static exclusion.
    [InlineData(6848, EffectCoverageStatus.NoStaticAttributeEffect)] // #662 source/recipient attribution only.
    [InlineData(6719, EffectCoverageStatus.Unimplemented)] // PANIC includes source/recipient bonuses.
    [InlineData(6732, EffectCoverageStatus.Unimplemented)]
    [InlineData(6753, EffectCoverageStatus.Unimplemented)]
    [InlineData(9, EffectCoverageStatus.NoStaticAttributeEffect)] // #151 pinned dispatch and paired captures.
    [InlineData(263, EffectCoverageStatus.NoStaticAttributeEffect)]
    [InlineData(1086, EffectCoverageStatus.NoStaticAttributeEffect)] // #165 POS whole-effect boundary.
    [InlineData(6188, EffectCoverageStatus.NoStaticAttributeEffect)] // #156 source-fit paired captures.
    [InlineData(6186, EffectCoverageStatus.NoStaticAttributeEffect)]
    [InlineData(39, EffectCoverageStatus.NoStaticAttributeEffect)] // #169 includes native Abyssal source captures.
    [InlineData(6428, EffectCoverageStatus.NoStaticAttributeEffect)] // #189 genuine whole-family source controls.
    [InlineData(6423, EffectCoverageStatus.NoStaticAttributeEffect)] // #192 complete genuine source controls.
    [InlineData(6422, EffectCoverageStatus.NoStaticAttributeEffect)] // #184 source/recipient decision.
    [InlineData(6425, EffectCoverageStatus.NoStaticAttributeEffect)] // #186 source/runtime precision decision.
    [InlineData(67, EffectCoverageStatus.NoStaticAttributeEffect)] // #166 evidenced reload/source boundary.
    [InlineData(6470, EffectCoverageStatus.NoStaticAttributeEffect)] // #155 ship controls; batteries uncapturable.
    [InlineData(5934, EffectCoverageStatus.NoStaticAttributeEffect)] // #170 native source evidence and decision.
    [InlineData(1022, EffectCoverageStatus.NoStaticAttributeEffect)] // #149/150: step-5 Starbase boundary.
    [InlineData(2255, EffectCoverageStatus.NoStaticAttributeEffect)] // #529: inherited no-op / validation only.
    public void StaticStatusUsesAttributeEvidence(int id, EffectCoverageStatus expected)
    {
        var effect = Shared.Data.Effect(id);
        var category = EffectCoverage.Classify(Shared.Data, effect, out var detail);
        Assert.Equal(expected, StaticEffectCoverage.Classify(Shared.Data, effect, category, detail, out var reason));
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public void SensorDampCoverageRetainsBatteriesAndActivationBindings()
    {
        var effect = Shared.Data.Effect(6422);
        Assert.Equal((NEngine.Data.EffectCategory.Target, 6, 73, 54, 2044),
            (effect.Category, effect.DischargeAttributeId, effect.DurationAttributeId,
                effect.RangeAttributeId, effect.FalloffAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6422);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 1968, 1969, 5299, 5301, 5302, 17180, 22945, 27778, 27779 }, entry.TypeIds);
        Assert.Contains("no fitted battery values are certified", entry.Reason);
        Assert.Contains("C7", entry.Reason);
    }

    [Fact]
    public void WarpDisruptKeepsItsRecipientWriteAndEveryPublishedBearer()
    {
        var effect = Shared.Data.Effect(39);
        var modifier = Assert.Single(Shared.Data.Modifiers(effect).ToArray());
        Assert.Equal((105, 104, NEngine.Data.ModifierDomain.Target),
            (modifier.ModifyingAttributeId, modifier.ModifiedAttributeId, modifier.Domain));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 39);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 29),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Contains(32459, entry.TypeIds);
        Assert.Contains(47736, entry.TypeIds);
        Assert.Contains(56304, entry.TypeIds);
    }

    [Fact]
    public void ScramblerRetainsCompleteRecipientRulesAndAllBearers()
    {
        var effect = Shared.Data.Effect(5934);
        var modifiers = Shared.Data.Modifiers(effect).ToArray();
        Assert.Equal(new[] { (105, 104, 2, -1), (1350, 1349, 2, 3454), (1470, 1470, 7, -1) },
            modifiers.Take(3).Select(m => (m.ModifyingAttributeId, m.ModifiedAttributeId, m.Operation, m.Filter)));
        Assert.All(modifiers, m => Assert.Equal(NEngine.Data.ModifierDomain.Target, m.Domain));
        Assert.All(modifiers.Skip(3), m => Assert.Equal(NEngine.Data.ModifierFunc.EffectStopper, m.Func));
        Assert.Equal(new[] { 6441, 6442 }, modifiers.Skip(3).Select(m => m.Filter));
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 5934)).ToArray();
        Assert.Equal(30, bearers.Length);
        Assert.All(bearers, t => Assert.Equal((7, 52), (t.CategoryId, t.GroupId)));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 5934);
        Assert.Equal(28, entry.TypeIds.Count);
        Assert.Equal(bearers.Where(t => t.Published).Select(t => t.TypeId), entry.TypeIds);
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("unimplemented C7", entry.Reason);
    }

    [Fact]
    public void MiningLaserBoundaryRetainsAllBearersAndDynamicCaptureLimitations()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 67);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 34),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Contains(48780, entry.TypeIds);
        Assert.Contains(90524, entry.TypeIds);
        Assert.Contains("no successful captures", entry.Reason);
        Assert.Contains("separate effect1212", entry.Reason);
    }

    [Fact]
    public void WebifierBoundaryRetainsAllBearersAndUnsupportedCaptureFamilies()
    {
        var effect = Shared.Data.Effect(6426);
        Assert.Equal(("remoteWebifierFalloff", NEngine.Data.EffectCategory.Target, true, 6, 73, 54, 2044),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6426);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6426)).ToArray();
        Assert.Equal(33, bearers.Length);
        Assert.Equal(new[] { (7, 65, 22), (7, 1672, 8), (23, 441, 3) }, bearers
            .GroupBy(t => (t.CategoryId, t.GroupId)).Select(g => (g.Key.CategoryId, g.Key.GroupId, g.Count()))
            .OrderBy(g => g.CategoryId).ThenBy(g => g.GroupId));
        Assert.All(bearers, t => Assert.True(Assert.Single(Shared.Data.TypeEffects(t).ToArray(),
            e => e.EffectId == 6426).IsDefault));
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 30),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Equal(bearers.Where(t => t.Published).Select(t => t.TypeId), entry.TypeIds);
        Assert.Contains("paired Starbase/civilian captures remain unsupported", entry.Reason);
        Assert.Contains("no Abyssal values are certified", entry.Reason);
        Assert.Contains("recipient movement", entry.Reason);
        foreach (var id in new[] { 1410, 1921, 4485, 3174 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void RemoteWebifierEntitySeparatesProjectedRecipientEffectFromOwnedDroneStaticCoverage()
    {
        var effect = Shared.Data.Effect(6690);
        Assert.Equal(("remoteWebifierEntity", NEngine.Data.EffectCategory.Target, true, 6, 73, 54),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        int[] expected = [23536, 23729, 23731, 92033, 92034, 92035, 93963];
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6690)).OrderBy(t => t.TypeId).ToArray();
        Assert.Equal(expected, bearers.Select(t => t.TypeId));
        Assert.All(bearers, t => Assert.Equal((18, t.TypeId is >= 92033 and <= 92035 ? 100 : 641),
            (t.CategoryId, t.GroupId)));
        Assert.All(bearers, t => Assert.Equal(t.GroupId == 641,
            Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == 6690).IsDefault));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6690);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 7),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Equal(expected, entry.TypeIds);
        foreach (var evidence in new[] { "projected context", "owned-drone dispatch selects passive effects",
                     "outside_static_projection", "inactive_state", "6072729682" })
            Assert.Contains(evidence, entry.Reason);
    }

    [Fact]
    public void StructureAttackBoundaryRetainsPublishedBearersAndCaptureLimitation()
    {
        var effect = Shared.Data.Effect(1199);
        Assert.Equal("targetAttackForStructures", Shared.Data.Name(effect));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 1199);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 1199)).ToArray();
        Assert.Equal(31, bearers.Length);
        Assert.All(bearers, t => Assert.Equal((23, 430), (t.CategoryId, t.GroupId)));
        Assert.Equal(bearers.Where(t => t.Published).Select(t => t.TypeId), entry.TypeIds);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 30),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Contains(16694, entry.TypeIds);
        Assert.Contains(27777, entry.TypeIds);
        Assert.Contains("paired captures remain unsupported", entry.Reason);
        Assert.Contains("crystal/ammunition effects", entry.Reason);
    }

    [Fact]
    public void ProjectileFiredForEntitiesRetainsAllPublishedStarbaseBearers()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 1086);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 36),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        int[] expected = [16631, 16688, 16689, 16690, 16691, 16692, 17402, 17403, 17404, 17770, 17771, 17772,
            27542, 27544, 27545, 27547, 27554, 27556, 27557, 27559, 27613, 27615, 27616, 27618, 27619, 27621,
            27622, 27624, 27644, 27646, 27647, 27649, 27650, 27652, 27653, 27655];
        Assert.Equal(expected, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 1086)).OrderBy(t => t.TypeId).ToArray();
        Assert.Equal(expected, bearers.Select(t => t.TypeId)); // No published/category filter.
        Assert.All(bearers, t => Assert.True(t.Published && t.CategoryId == 23 && t.GroupId is 426 or 449));
        Assert.All(bearers, t => Assert.True(Assert.Single(Shared.Data.TypeEffects(t).ToArray(),
            e => e.EffectId == 1086).IsDefault));
        var effect = Shared.Data.Effect(1086);
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        Assert.Equal((6, 51, 54, 158, 160), (effect.DischargeAttributeId, effect.DurationAttributeId,
            effect.RangeAttributeId, effect.FalloffAttributeId, effect.TrackingSpeedAttributeId));
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("unsupported POS capture boundary", entry.Reason);
        Assert.Contains("not evidence of base or final values", entry.Reason);
        foreach (var id in new[] { 1133, 1134, 1137, 1152, 596, 804 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void SnowBallLaunchingIsNoStaticAcrossItsCompleteBearerInventory()
    {
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 2413);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 42),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Contains(47300, entry.TypeIds);
        Assert.Contains(47301, entry.TypeIds);
        Assert.DoesNotContain(24608, entry.TypeIds);
        int[] ordinary = [32993, 32994, 32995, 33571, 33572, 33573, 44110, 44260, 44261, 44262,
            44263, 44264, 44265, 44266, 44267, 44268, 44269, 44270, 44271, 44272, 47264, 47302,
            49991, 49992, 50138, 52219, 53343, 53461, 54564, 56745, 56944, 57149, 57150, 60905,
            60939, 63165, 71755, 73408, 74386, 76963];
        Assert.Equal(ordinary.Concat([47300, 47301]).Order(), entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 2413)).ToArray();
        Assert.Equal(46, bearers.Length); // Scan without the inventory's published/category filters.
        Assert.Equal(new[] { 24608, 30221, 33569, 74385 },
            bearers.Where(t => !EffectCoverage.Includes(t)).Select(t => t.TypeId).Order());
        Assert.All(bearers, t =>
        {
            Assert.True(Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == 2413).IsDefault);
            Assert.Contains(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == 598 && !e.IsDefault);
            Assert.True(Shared.Data.TryGetTypeAttribute(t, 204, out var speed) && speed == 1);
            Assert.True(t.GroupId switch
            {
                500 => t.CategoryId == 8,
                1976 => t.CategoryId == 8 && t.Published && t.TypeId is 47300 or 47301,
                976 => t.CategoryId == 63 && t.Published,
                _ => false,
            });
        });
        Assert.Contains("42 published", entry.Reason);
        Assert.Contains("unsupported Starbase/Upwell admission", entry.Reason);
        Assert.Contains("effect 598 ammoSpeedMultiplier independently", entry.Reason);
        Assert.Contains("medium confidence", entry.Reason);
        Assert.Contains("legacy controls fail SDE_ATTRIBUTE_MISSING", entry.Reason);
        var effect = Shared.Data.Effect(2413);
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        Assert.Equal((-1, -1, -1, -1, -1), (effect.DischargeAttributeId, effect.DurationAttributeId,
            effect.RangeAttributeId, effect.FalloffAttributeId, effect.TrackingSpeedAttributeId));
        Assert.Equal(EffectCoverageCategory.Generic,
            EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(598), out _));
        var ammoSpeed = Assert.Single(Shared.Data.Modifiers(Shared.Data.Effect(598)).ToArray());
        Assert.Equal((204, 51, NEngine.Data.ModifierDomain.Other, 4),
            (ammoSpeed.ModifyingAttributeId, ammoSpeed.ModifiedAttributeId, ammoSpeed.Domain, ammoSpeed.Operation));
    }

    [Fact]
    public void StructureOnlineRetainsAllBearersAndSeparateRuntimeConsequences()
    {
        var effect = Shared.Data.Effect(901);
        Assert.Equal(("onlineForStructures", NEngine.Data.EffectCategory.Active),
            (Shared.Data.Name(effect), effect.Category));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        Assert.Equal((-1, -1, -1, -1, -1), (effect.DischargeAttributeId, effect.DurationAttributeId,
            effect.RangeAttributeId, effect.FalloffAttributeId, effect.TrackingSpeedAttributeId));
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 901)).ToArray();
        Assert.Equal(192, bearers.Length);
        Assert.All(bearers, t => Assert.Equal(23, t.CategoryId));
        Assert.All(bearers, t => Assert.False(Assert.Single(Shared.Data.TypeEffects(t).ToArray(),
            e => e.EffectId == 901).IsDefault));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 901);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect, 178),
            (entry.Category, entry.Status, entry.TypeIds.Count));
        Assert.Equal(bearers.Where(t => t.Published).Select(t => t.TypeId), entry.TypeIds);
        Assert.Contains("paired captures remain unsupported", entry.Reason);
        Assert.Contains("CPU/PG load, fuel, reinforcement and online-state", entry.Reason);
        Assert.Contains("medium confidence", entry.Reason);
    }

    [Fact]
    public void EntityMissileBoundaryRetainsAllBearerFamiliesAndIndependentTowerBonuses()
    {
        var effect = Shared.Data.Effect(569);
        Assert.Equal(("missileLaunchingForEntity", NEngine.Data.EffectCategory.Target, 506),
            (Shared.Data.Name(effect), effect.Category, effect.DurationAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 569)).ToArray();
        Assert.Equal(1907, bearers.Length);
        Assert.Equal(14, bearers.Count(t => t.Published));
        Assert.Equal(179, bearers.Select(t => t.GroupId).Distinct().Count());
        Assert.Equal(new[] { (2, 1), (11, 1894), (18, 1), (23, 11) }, bearers
            .GroupBy(t => t.CategoryId).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 569);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 16696, 16697, 17773, 27560, 27562, 27638, 27640, 27641, 27643 }, entry.TypeIds);
        Assert.Contains("6072289604", entry.Reason);
        Assert.Contains("genuine paired captures remain unsupported", entry.Reason);
        foreach (var id in new[] { 1203, 1210 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void ScopeIncludesAllPublishedTypesEvenWhenTheyHaveNoEffects()
    {
        int[] categories = [6, 7, 8, 18, 20, 23, 32, 65, 66];
        var expected = Shared.Data.Types.ToArray().Where(t => t.Published && categories.Contains(t.CategoryId));
        var types = StaticEffectCoverage.Types(Shared.Data);
        Assert.Equal(7475, types.Count);
        Assert.Equal(expected.Select(t => new EffectCoverageType(t.TypeId, t.CategoryId)), types);
        Assert.Contains(expected, t => t.EffectCount == 0);
        foreach (var type in Shared.Data.Types)
            Assert.Equal(type.Published && categories.Contains(type.CategoryId), EffectCoverage.Includes(type));
        Assert.Contains(types, t => t.TypeId == 12235); // Starbase control tower.
        Assert.Contains(types, t => t.TypeId == 15457); // Booster shares Implant category 20.
    }

    [Fact]
    public void OrderingUsesDescendingReferenceCountAndEffectIdTies()
    {
        EffectCoverageEntry[] entries =
        [
            new(30, "three", EffectCoverageCategory.Gap, "unknown", [3, 1, 2]),
            new(20, "two", EffectCoverageCategory.Gap, "unknown", [2, 1]),
            new(10, "one", EffectCoverageCategory.Gap, "unknown", [4, 3]),
        ];
        using var stream = new MemoryStream();
        EffectCoverageJson.Write(stream, Shared.Data, entries, [], []);
        using var json = JsonDocument.Parse(stream.ToArray());
        var effects = json.RootElement.GetProperty("effects").EnumerateArray().ToArray();
        Assert.Equal(new[] { 30, 10, 20 }, effects.Select(e => e.GetProperty("effectId").GetInt32()));
        Assert.Equal(new[] { 1, 2, 3 }, effects[0].GetProperty("typeIds").EnumerateArray().Select(e => e.GetInt32()));
    }

    [Fact]
    public void CommittedInventoryIsFreshAndChangedOrTruncatedInventoriesFail()
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var path = Path.Combine(root, "data/effects-coverage.json");
        var entries = EffectCoverage.Generate(Shared.Data);
        var types = StaticEffectCoverage.Types(Shared.Data);
        var scope = StaticEffectCoverage.Scope;
        using var inventory = File.OpenRead(path);
        Assert.True(EffectCoverageJson.IsFresh(inventory, Shared.Data, entries, types, scope));
        inventory.Position = 0;
        Assert.False(EffectCoverageJson.IsFresh(inventory, Shared.Data,
            entries.Select(e => e with { Reason = "stale reason" }).ToArray(), types, scope));
        using var empty = new MemoryStream();
        Assert.False(EffectCoverageJson.IsFresh(empty, Shared.Data, entries, types, scope));
        using var trailing = new MemoryStream([.. File.ReadAllBytes(path), 32]);
        Assert.False(EffectCoverageJson.IsFresh(trailing, Shared.Data, entries, types, scope));
    }
}
