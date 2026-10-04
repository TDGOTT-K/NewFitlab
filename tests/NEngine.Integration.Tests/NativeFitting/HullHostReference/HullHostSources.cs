using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.SkillHostReference;
using NEngine.Integration.Tests.NativeFitting.SkillReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullHostReference;

internal static class HullHostSources
{
    internal static object Project(EffectFixture fixture)
    {
        var plan = fixture.Plan;
        var hull = plan.Instances.Single(i => i.Id == "module.gyro1");
        var ship = plan.Instances.Single(i => i.Id == "ship");
        // The original raw/instance/store checks still execute, but repeated raw rows stay in the capture.
        _ = HullSources.Read(fixture);
        Assert.Equal(BitConverter.DoubleToInt64Bits(hull.Attributes[1298].Value),
            BitConverter.DoubleToInt64Bits(fixture.Store.ExplicitAttributes(520)[1298]));
        return new
        {
            Ordinary = SkillHostSources.Project(plan),
            Hull = new
            {
                hull.Id, hull.TypeId, hull.GroupId, hull.CategoryId, hull.Online, hull.Overheated,
                TypeSource = SkillSources.Record(hull.TypeSource!),
                Attributes = hull.Attributes.Select(p => new { AttributeId = p.Key, p.Value.Value,
                    p.Value.Origin, Source = SkillSources.Record(p.Value.Source) }),
                Definition = plan.Definitions.Where(d => d.Record.Id == 1298).Select(d => new
                    { d.Name, d.UnitId, Record = SkillSources.Record(d.Record) }),
            },
            Ship = new { ship.Id, ship.TypeId, ship.GroupId, ship.CategoryId,
                TypeSource = SkillSources.Record(ship.TypeSource!),
                GroupSource = SkillSources.Record(plan.Data.Groups.Single(g => g.Record.Id == ship.GroupId).Record) },
        };
    }

    internal static void Verify(EveFitInstancePlan plan, StaticDataFixture files,
        System.Text.Json.Nodes.JsonObject request)
    {
        SkillHostSources.VerifyFiles(files);
        SkillSourceAssertions.Verify(plan, files, request);
        SkillHostSources.Verify(plan, files);
    }
}
