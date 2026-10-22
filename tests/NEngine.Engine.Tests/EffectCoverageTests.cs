using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class EffectCoverageTests
{
    [Fact]
    public void AreaEcmSourceClassificationIncludesStandupWithoutCertifyingSiblingsOrRuntime()
    {
        var effect = Shared.Data.Effect(6513);
        Assert.Equal(("doomsdayAOEECM", EffectCategory.Active, true, 6, 2398, -1, -1, 2253),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId, effect.FalloffAttributeId,
                effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entries = EffectCoverage.Generate(Shared.Data);
        var entry = Assert.Single(entries, e => e.EffectId == 6513);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 27678, 47069 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6513)).ToArray();
        Assert.Equal(new[] { (27678, 7, 842, true), (41350, 7, 842, false), (47069, 66, 1331, true) },
            bearers.Select(t => (t.TypeId, t.CategoryId, t.GroupId, t.Published)));
        foreach (var type in bearers)
            Assert.Equal(new[] { (type.CategoryId == 7 ? 12 : 13, false), (16, false), (6513, true) },
                Shared.Data.TypeEffects(type).ToArray().Select(e => (e.EffectId, e.IsDefault)));
        foreach (var evidence in new[] { "2398 is the activation cycle", "medium confidence under12.1(3)",
                     "Standup47069 uses this applicable Pyfa implementation alone", "not captures" })
            Assert.Contains(evidence, entry.Reason);
        foreach (var id in new[] { 2982, 6616, 7030 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
        foreach (var id in new[] { 6476, 6477, 6478, 6479, 6481, 6482 })
            Assert.DoesNotContain("#667", Assert.Single(entries, e => e.EffectId == id).Reason);
    }

    [Theory]
    [InlineData(6478, 2400, 40698, 47072)]
    [InlineData(6479, 2397, 40699, 47074)]
    public void AreaPainterTrackingClassifiesBothSourceKindsAndPreservesIndependentModifiers(
        int id, int duration, int shipModule, int structureModule)
    {
        var effect = Shared.Data.Effect(id);
        Assert.Equal((EffectCategory.Active, true, 6, duration, -1, -1, -1),
            (effect.Category, effect.IsOffensive, effect.DischargeAttributeId, effect.DurationAttributeId,
                effect.RangeAttributeId, effect.FalloffAttributeId, effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entries = EffectCoverage.Generate(Shared.Data);
        var entry = Assert.Single(entries, e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { shipModule, structureModule }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == id)).ToArray();
        Assert.Equal(entry.TypeIds, bearers.Select(t => t.TypeId));
        Assert.All(bearers, t =>
        {
            Assert.Equal((true, t.TypeId == shipModule ? 7 : 66, t.TypeId == shipModule ? 842 : 1331),
                (t.Published, t.CategoryId, t.GroupId));
            Assert.True(Assert.Single(Shared.Data.TypeEffects(t).ToArray(), e => e.EffectId == id).IsDefault);
        });
        Assert.Contains("source-only no-static at medium confidence", entry.Reason);
        Assert.Contains("source inspection is not capture", entry.Reason);
        Assert.Contains("6224811570", entry.Reason);
        foreach (var independent in new[] { 2982, 6615, 6618, 7030 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(independent), out _));
        foreach (var sibling in new[] { 6476, 6477, 6481, 6482, 6513, 6714 })
            Assert.Equal(EffectCoverageStatus.NoStaticAttributeEffect,
                Assert.Single(entries, e => e.EffectId == sibling).Status);
        Assert.Equal(EffectCoverageStatus.Implemented,
            Assert.Single(entries, e => e.EffectId == 3380).Status);
    }

    [Theory]
    [InlineData(4491, 24554, "superWeaponGallente", "thermal118", "671/42126/45649/78576")]
    [InlineData(4492, 23674, "superWeaponMinmatar", "explosive116", "23773/42126/42241/78576")]
    public void SuperweaponResidualReasonsRetainTheirOwnSourcesAndMissingSelfProjection(
        int id, int typeId, string name, string damageInput, string allowedHulls)
    {
        var effect = Shared.Data.Effect(id);
        Assert.Equal((name, EffectCategory.Target, true, false, 6, 73, -1, -1, -1, -1),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.IsAssistance,
                effect.DischargeAttributeId, effect.DurationAttributeId, effect.RangeAttributeId,
                effect.FalloffAttributeId, effect.TrackingSpeedAttributeId, effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var bearer = Assert.Single(Shared.Data.Types.ToArray(), t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == id));
        Assert.Equal((typeId, true, 7, 588), (bearer.TypeId, bearer.Published, bearer.CategoryId, bearer.GroupId));
        Assert.Equal(new[] { (12, false), (16, false), (id, true) },
            Shared.Data.TypeEffects(bearer).ToArray().Select(e => (e.EffectId, e.IsDefault)));
        Assert.Equal(allowedHulls, string.Join('/', Shared.Data.TypeAttributes(bearer).ToArray()
            .Where(a => a.AttributeId is >= 1302 and <= 1305).Select(a => (int)a.Value)));
        var entries = EffectCoverage.Generate(Shared.Data);
        var entry = Assert.Single(entries, e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { typeId }, entry.TypeIds);
        foreach (var skill in new[] { 24563, 88377 })
            foreach (var effectId in new[] { 152, 2402 })
                Assert.Contains(new TypeEffect(effectId, false),
                    Shared.Data.TypeEffects(Shared.Data.Type(skill)).ToArray());
        foreach (var effectId in new[] { 163, 6642 })
            Assert.Contains(new TypeEffect(effectId, false),
                Shared.Data.TypeEffects(Shared.Data.Type(41537)).ToArray());
        Assert.False(SpecialEffects.Handlers.ContainsKey(id));
        foreach (var evidence in new[] { damageInput, allowedHulls, "IMPERATIVE_EFFECT_ADAPTER_MISSING",
                     "online inactive",
                     "not activation pairs", "source20 -> hull37", "source852 -> hull104", "owned",
                     "remain unimplemented in this engine", "ARCHITECTURE12.1(3)", "6225718020" })
            Assert.Contains(evidence, entry.Reason);
        foreach (var independent in new[] { 152, 163, 2402, 6642, 6649, 6650 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(independent), out _));
        foreach (var sibling in new[] { 4489, 4490 })
            Assert.DoesNotContain("669#issuecomment-",
                Assert.Single(entries, e => e.EffectId == sibling).Reason);
    }

    [Theory]
    [InlineData(6476, 40635, 47071, "Vendetta")]
    [InlineData(6477, 40636, 35944, "Aeon")]
    public void AreaWebAndNeutSeparateLocalSourcesFromUnimplementedRecipients(
        int id, int ordinary, int standup, string hull)
    {
        var effect = Shared.Data.Effect(id);
        Assert.Equal((EffectCategory.Active, true, 6, 73, -1, -1, -1),
            (effect.Category, effect.IsOffensive, effect.DischargeAttributeId, effect.DurationAttributeId,
                effect.RangeAttributeId, effect.FalloffAttributeId, effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == id)).ToArray();
        Assert.Equal(new[] { ordinary, standup }.Order(), bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal(type.TypeId == ordinary ? (true, 7, 842) : (true, 66, 1331),
                (type.Published, type.CategoryId, type.GroupId));
            Assert.True(Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.EffectId == id).IsDefault);
            Assert.True(Shared.Data.TryFindType(type.TypeId == ordinary ? hull : "Fortizar", out var hullId));
            var module = new FitModule(type.TypeId == ordinary ? Rack.High : Rack.Med, 0,
                type.TypeId, ModuleState.Online);
            var fit = new FitInput(hullId, [module], [], [], [], SkillProfile.AllFive);
            var online = FitCompiler.Compile(Shared.Data, fit).Evaluate();
            var active = FitCompiler.Compile(Shared.Data,
                fit with { Modules = [fit.Modules[0] with { State = ModuleState.Active }] });
            var result = active.Evaluate();
            Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Error);
            Assert.DoesNotContain(active.Edges, e => e.EffectId == id);
            Assert.Contains(active.Edges, e => e.EffectId ==
                (type.TypeId == ordinary ? id == 6476 ? 6713 : 2982 : 7030));
            foreach (var path in new[] { "ship", FitInput.Path(fit.Modules[0]) })
                Assert.Equal(online.Items[path], result.Items[path]); // Rule regression, not a captured oracle.
        }
        var entries = EffectCoverage.Generate(Shared.Data);
        var entry = Assert.Single(entries, e => e.EffectId == id);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(bearers.Select(t => t.TypeId), entry.TypeIds);
        Assert.Contains("source-only no-static at medium confidence", entry.Reason);
        Assert.Contains("unimplemented runtime behavior", entry.Reason);
        foreach (var sibling in new[] { 6478, 6479, 6481, 6482, 6513, 6714 })
            Assert.Equal(EffectCoverageStatus.NoStaticAttributeEffect,
                Assert.Single(entries, e => e.EffectId == sibling).Status);
        foreach (var independent in new[] { 2982, 6713, 7030 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(independent), out _));
    }

    [Fact]
    public void TrackingDisruptorRetainsPublishedAndUnpublishedBearersWithoutExpandingRuntime()
    {
        var effect = Shared.Data.Effect(6424);
        Assert.Equal((EffectCategory.Target, true, 6, 73, 54, 2044, 2113),
            (effect.Category, effect.IsOffensive, effect.DischargeAttributeId, effect.DurationAttributeId,
                effect.RangeAttributeId, effect.FalloffAttributeId, effect.ResistanceAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6424);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(new[] { 2108, 2109, 5319, 5320, 5322, 22933 }, entry.TypeIds);
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6424)).ToArray();
        Assert.Equal(new[] { 2108, 2109, 5319, 5320, 5322, 22933, 32416, 32417 }, bearers.Select(t => t.TypeId));
        foreach (var type in bearers)
        {
            Assert.Equal((7, 291, type.TypeId < 32416), (type.CategoryId, type.GroupId, type.Published));
            Assert.True(Assert.Single(Shared.Data.TypeEffects(type).ToArray(), e => e.EffectId == 6424).IsDefault);
        }
        Assert.Contains("source-only no-static at medium confidence", entry.Reason);
        Assert.Contains("combat-tracking-disruption", entry.Reason);
        Assert.Contains("outside that captured runtime boundary", entry.Reason);
        foreach (var id in new[] { 3599, 3600, 3686, 5754 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void SensorDampEntityRetainsAllBearersWithoutClaimingRecipientSupport()
    {
        var effect = Shared.Data.Effect(6693);
        Assert.Equal(("remoteSensorDampEntity", EffectCategory.Target, true, 6, 73, 54),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        int[] expected = [23506, 23713, 23715, 92464, 92465, 92466];
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6693)).ToArray();
        Assert.Equal(expected, bearers.Select(t => t.TypeId));
        Assert.All(bearers, t =>
        {
            Assert.Equal((true, 18, t.TypeId < 92464 ? 639 : 100), (t.Published, t.CategoryId, t.GroupId));
            Assert.Equal(t.GroupId == 639, Assert.Single(Shared.Data.TypeEffects(t).ToArray(),
                e => e.EffectId == 6693).IsDefault);
        });
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 6693);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(expected, entry.TypeIds);
        foreach (var evidence in new[] { "projected context", "outside_static_projection", "inactive_state",
                     "unimplemented runtime behavior", "544#issuecomment-6151404209" })
            Assert.Contains(evidence, entry.Reason);
    }

    [Fact]
    public void InformationBurstRetainsEverySourceAndExplicitReceiverResiduals()
    {
        var effect = Shared.Data.Effect(6735);
        Assert.Equal(("moduleBonusWarfareLinkInfo", EffectCategory.Active, false, 6, 73, 54),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        int[] expected = [42527, 43554, 89608, 89615, 89616, 92455];
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 6735)).ToArray();
        Assert.Equal(expected, bearers.Select(t => t.TypeId));
        Assert.All(bearers, t => Assert.Equal((true, 7, 1770), (t.Published, t.CategoryId, t.GroupId)));
        Assert.All(bearers, t => Assert.True(Assert.Single(Shared.Data.TypeEffects(t).ToArray(),
            e => e.EffectId == 6735).IsDefault));
        var entries = EffectCoverage.Generate(Shared.Data);
        var entry = Assert.Single(entries, e => e.EffectId == 6735);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.Unimplemented),
            (entry.Category, entry.Status));
        Assert.Equal(expected, entry.TypeIds);
        Assert.Contains("addCommandBonus", entry.Reason);
        Assert.Contains("one cold loaded active Information source", entry.Reason);
        Assert.Contains("unimplemented runtime behavior", entry.Reason);
        Assert.Contains("541#issuecomment-6150898286", entry.Reason);
        Assert.Contains("partial Expedition static self-reception", entry.Reason);
        Assert.Contains("not whole6735 or S2 completion", entry.Reason);
        foreach (var id in new[] { 6737, 6778, 5575, 208, 6775, 12530, 12531, 12838, 12839 })
            Assert.Equal(EffectCoverageCategory.Generic,
                EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void PassiveTargetingHasNoStaticWriteAcrossItsCompleteBearerInventory()
    {
        var effect = Shared.Data.Effect(54);
        Assert.Equal(("targetPassively", EffectCategory.Target, false, 6, 73, -1),
            (Shared.Data.Name(effect), effect.Category, effect.IsOffensive, effect.DischargeAttributeId,
                effect.DurationAttributeId, effect.RangeAttributeId));
        Assert.True(Shared.Data.Modifiers(effect).IsEmpty);
        int[] expected = [581, 2341, 5865, 5867, 5869, 5871];
        var bearers = Shared.Data.Types.ToArray().Where(t => Shared.Data.TypeEffects(t).ToArray()
            .Any(e => e.EffectId == 54)).ToArray();
        Assert.Equal(expected, bearers.Select(t => t.TypeId));
        Assert.All(bearers, t => Assert.Equal((true, 7, 82), (t.Published, t.CategoryId, t.GroupId)));
        Assert.All(bearers, t => Assert.True(Assert.Single(Shared.Data.TypeEffects(t).ToArray(),
            e => e.EffectId == 54).IsDefault));
        var entry = Assert.Single(EffectCoverage.Generate(Shared.Data), e => e.EffectId == 54);
        Assert.Equal((EffectCoverageCategory.Runtime, EffectCoverageStatus.NoStaticAttributeEffect),
            (entry.Category, entry.Status));
        Assert.Equal(expected, entry.TypeIds);
        Assert.Contains("BaseEffect.handler", entry.Reason);
        Assert.Contains("unimplemented runtime", entry.Reason);
        Assert.Contains("528#issuecomment-6147607627", entry.Reason);
    }

    [Fact]
    public void InventoryContainsEveryUsedEffectOnceWithExactlyItsPublishedFittingTypes()
    {
        int[] categories = [6, 7, 8, 18, 20, 23, 32, 65, 66];
        var expected = new SortedDictionary<int, SortedSet<int>>();
        foreach (var type in Shared.Data.Types)
        {
            if (!type.Published || !categories.Contains(type.CategoryId)) continue;
            foreach (var effect in Shared.Data.TypeEffects(type))
            {
                if (!expected.TryGetValue(effect.EffectId, out var types)) expected.Add(effect.EffectId, types = []);
                types.Add(type.TypeId);
            }
        }
        var entries = EffectCoverage.Generate(Shared.Data);
        Assert.Equal(2226, entries.Count); // Approved S1 scope, including Starbase and structure modules.
        Assert.Equal(expected.Keys, entries.Select(e => e.EffectId));
        foreach (var entry in entries)
        {
            Assert.Equal(expected[entry.EffectId], entry.TypeIds);
            Assert.Equal(Shared.Data.Name(Shared.Data.Effect(entry.EffectId)), entry.Name);
            Assert.False(string.IsNullOrWhiteSpace(entry.Reason));
        }
    }

    [Theory]
    [InlineData(21, EffectCoverageCategory.Generic)] // shieldCapacityBonusOnline
    [InlineData(16, EffectCoverageCategory.Handler)] // online is active, but already has a handler
    [InlineData(1730, EffectCoverageCategory.Handler)] // droneDmgBonus
    [InlineData(6731, EffectCoverageCategory.Handler)] // Afterburner
    [InlineData(6484, EffectCoverageCategory.Handler)] // emergencyHullEnergizer
    [InlineData(12916, EffectCoverageCategory.Handler)] // active breacher pod damage-received multiplier
    [InlineData(11, EffectCoverageCategory.Marker)] // low slot
    [InlineData(132, EffectCoverageCategory.Marker)] // skill profile replaces operation 9
    [InlineData(4, EffectCoverageCategory.Runtime)] // shield repair cycles
    [InlineData(6201, EffectCoverageCategory.Runtime)] // Reaper firing and timed self restrictions unimplemented
    [InlineData(6848, EffectCoverageCategory.Runtime)] // target modifiers and EffectStopper
    [InlineData(4928, EffectCoverageCategory.Handler)] // initial static armor only; no runtime adaptation
    [InlineData(6719, EffectCoverageCategory.Handler)] // Static own hull only; runtime remains unimplemented.
    [InlineData(6732, EffectCoverageCategory.Handler)] // bounded self reception; overall remains unimplemented
    [InlineData(6733, EffectCoverageCategory.Handler)] // bounded self reception; overall still unimplemented
    [InlineData(6734, EffectCoverageCategory.Handler)] // bounded own-fit subset; overall still unimplemented
    [InlineData(6735, EffectCoverageCategory.Runtime)] // information receivers; source modifiers are generic
    [InlineData(6736, EffectCoverageCategory.Handler)] // bounded self reception; overall still unimplemented
    [InlineData(6753, EffectCoverageCategory.Handler)] // local static subset only; overall still unimplemented
    public void RepresentativeEffectsExposeRealSupport(int id, EffectCoverageCategory expected)
    {
        Assert.Equal(expected, EffectCoverage.Classify(Shared.Data, Shared.Data.Effect(id), out _));
    }

    [Fact]
    public void UnsupportedModifiersAndUnknownEffectsAreNeverGenericOrMarkers()
    {
        var modifier = Shared.Data.Modifiers(Shared.Data.Effect(21))[0];
        Assert.Equal(EffectCoverageCategory.Gap,
            ModifierSupport.Classify(modifier with { Func = (ModifierFunc)255 }, out _));
        Assert.Equal(EffectCoverageCategory.Gap,
            ModifierSupport.Classify(modifier with { Operation = 9 }, out _));
        Assert.Equal(EffectCoverageCategory.Gap,
            ModifierSupport.Classify(modifier with { Domain = (ModifierDomain)255 }, out _));
        var unknown = Shared.Data.Effect(11) with { EffectId = -1 };
        Assert.Equal(EffectCoverageCategory.Gap, EffectCoverage.Classify(Shared.Data, unknown, out _));
        var unhandled = Shared.Data.Effect(132) with { EffectId = -1 };
        Assert.Equal(EffectCoverageCategory.Gap, EffectCoverage.Classify(Shared.Data, unhandled, out var reason));
        Assert.Contains("operation 9", reason);
    }

    [Fact]
    public void JsonExportIsByteReproducibleAndIdentifiesTheSource()
    {
        using var first = new MemoryStream();
        using var second = new MemoryStream();
        var entries = EffectCoverage.Generate(Shared.Data);
        var types = StaticEffectCoverage.Types(Shared.Data);
        EffectCoverageJson.Write(first, Shared.Data, entries, types, StaticEffectCoverage.Scope);
        EffectCoverageJson.Write(second, Shared.Data, entries.Reverse().ToArray(), types.Reverse().ToArray(),
            StaticEffectCoverage.Scope.Reverse().ToArray());
        Assert.Equal(first.ToArray(), second.ToArray());
        var text = System.Text.Encoding.UTF8.GetString(first.ToArray());
        Assert.DoesNotContain("\r", text); // Git LF checkout and Windows/Linux generation must agree.
        Assert.Contains(Shared.Data.SourceSha256, text);
        Assert.Contains("\"build\": 3503375", text);
    }
}
