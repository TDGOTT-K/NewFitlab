using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static;

public sealed class EveNativeStaticServiceTests(InstanceFixture fixture) : IClassFixture<InstanceFixture>
{
    [Theory]
    [InlineData("rifter-example-skills", 0)]
    [InlineData("rifter-example-skills", 1)]
    [InlineData("rifter-example-skills", 2)]
    [InlineData("caracal-heavy-example-skills", 0)]
    [InlineData("caracal-heavy-example-skills", 1)]
    [InlineData("caracal-heavy-example-skills", 2)]
    public void Real_bytes_empty_single_and_multiple_selections_match_both_chains(string name, int count)
    {
        var service = new EveNativeStaticService(fixture.Data);
        Assert.Same(fixture.Data, service.Data);
        var directory = DirectoryForStore();
        try
        {
            var store = fixture.Store(directory);
            var selections = Selections(name).Take(count).ToArray();
            var result = ServiceAssertions.Check(service, fixture.Request(name), selections, Roots(name), store);
            Assert.All(result.Evaluation!.Results, value => Assert.Equal(StaticQueryStatus.Success, value.Status));
            Assert.Equal(count, result.GraphAdmission!.Query!.Expansions.Count);
            if (name.StartsWith("caracal", StringComparison.Ordinal))
                Assert.Empty(result.GraphAdmission.SemanticBindings);
            var again = ServiceAssertions.Check(service, fixture.Request(name), selections, Roots(name), store);
            Assert.NotSame(result.InstanceAdmission.Plan, again.InstanceAdmission.Plan);
            Assert.NotSame(result.GraphAdmission.Query, again.GraphAdmission!.Query);
            Assert.NotSame(result.Evaluation, again.Evaluation);
            ServiceAssertions.Evaluation(result.Evaluation, again.Evaluation!);
        }
        finally { Directory.Delete(directory, true); }
    }

    [Theory]
    [InlineData("rifter-example-skills")]
    [InlineData("caracal-heavy-example-skills")]
    public void Legal_item_selection_and_root_reorders_preserve_the_actual_order(string name)
    {
        var service = new EveNativeStaticService(fixture.Data);
        var bytes = fixture.Request(name);
        var request = JsonNode.Parse(bytes)!.AsObject();
        var items = request["items"]!.AsArray();
        var reversed = new JsonArray(items.Reverse().Select(i => i!.DeepClone()).ToArray());
        request["items"] = reversed;
        var reordered = InstanceFixture.Bytes(request);
        var directory = DirectoryForStore();
        try
        {
            var store = fixture.Store(directory);
            var first = ServiceAssertions.Check(service, bytes, Selections(name), Roots(name), store);
            var second = ServiceAssertions.Check(service, reordered,
                Selections(name).Reverse().ToArray(), Roots(name).Reverse().ToArray(), store);
            Assert.NotEqual(first.InstanceAdmission.Plan!.InputSha256, second.InstanceAdmission.Plan!.InputSha256);
            Assert.NotEqual(first.GraphAdmission!.Query!.SelectionSha256,
                second.GraphAdmission!.Query!.SelectionSha256);
            var expectedIds = reversed.SelectMany(i => i!["chargeTypeId"] is null
                ? new[] { "module." + i["id"]!.GetValue<string>() }
                : new[] { "module." + i["id"]!.GetValue<string>(), "charge." + i["id"]!.GetValue<string>() });
            Assert.Equal(expectedIds, second.InstanceAdmission.Plan.Instances.Where(i => i.CategoryId is 7 or 8)
                .Select(i => i.Id));
            Assert.Equal(first.Evaluation!.Results.Select(v => (v.Query, v.ValueBits)).Reverse(),
                second.Evaluation!.Results.Select(v => (v.Query, v.ValueBits)));
        }
        finally { Directory.Delete(directory, true); }
    }

    [Fact]
    public async Task Interleaved_and_eight_concurrent_requests_have_independent_state()
    {
        var service = new EveNativeStaticService(fixture.Data);
        var names = new[] { "rifter-example-skills", "caracal-heavy-example-skills" };
        var bytes = names.Select(fixture.Request).ToArray();
        var selections = names.Select(Selections).ToArray(); var roots = names.Select(Roots).ToArray();
        var baseline = Enumerable.Range(0, 2).Select(i =>
            ServiceAssertions.Check(service, bytes[i], selections[i], roots[i])).ToArray();
        for (var n = 0; n < 4; n++)
        {
            var i = n % 2; var result = service.Evaluate(bytes[i], selections[i], roots[i]);
            ServiceAssertions.Evaluation(baseline[i].Evaluation!, result.Evaluation!);
            Assert.NotSame(baseline[i].InstanceAdmission.Plan, result.InstanceAdmission.Plan);
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(n => Task.Run(() =>
            service.Evaluate(bytes[n % 2], selections[n % 2], roots[n % 2]))));
        for (var n = 0; n < results.Length; n++)
        {
            var i = n % 2;
            ServiceAssertions.Plan(baseline[i].InstanceAdmission.Plan!, results[n].InstanceAdmission.Plan!);
            ServiceAssertions.Evaluation(baseline[i].Evaluation!, results[n].Evaluation!);
            Assert.Equal(baseline[i].GraphAdmission!.Query!.GraphSha256,
                results[n].GraphAdmission!.Query!.GraphSha256);
            Assert.Same(fixture.Data, results[n].InstanceAdmission.Plan!.Data);
            for (var m = 0; m < n; m++)
            {
                Assert.NotSame(results[m].InstanceAdmission.Plan, results[n].InstanceAdmission.Plan);
                Assert.NotSame(results[m].GraphAdmission!.Query, results[n].GraphAdmission!.Query);
                Assert.NotSame(results[m].Evaluation, results[n].Evaluation);
                Assert.NotSame(results[m].Evaluation!.Results, results[n].Evaluation!.Results);
            }
        }
        ServiceAssertions.Evaluation(baseline[0].Evaluation!, baseline[0].GraphAdmission!.Query!.Evaluate());
    }

    [Fact]
    public void Boundary_containers_are_owned_and_returned_objects_are_read_only()
    {
        var service = new EveNativeStaticService(fixture.Data);
        var bytes = fixture.Request("rifter-example-skills");
        var selections = Selections("rifter-example-skills").ToList();
        var roots = Roots("rifter-example-skills").ToList();
        var result = ServiceAssertions.Check(service, bytes, selections, roots);
        var plan = result.InstanceAdmission.Plan!; var query = result.GraphAdmission!.Query!;
        var evaluation = result.Evaluation!;
        var digest = query.GraphSha256;
        Array.Fill(bytes, (byte)0); selections.Clear(); roots.Clear();
        Assert.Equal(2, query.Selections.Count); Assert.Equal(4, query.Queries.Count);
        Assert.Equal(digest, query.GraphSha256);
        Assert.Throws<NotSupportedException>(() => ((IList<EveFitInstance>)plan.Instances).Clear());
        Assert.Throws<NotSupportedException>(() => ((IDictionary<int, EveFitInstanceValue>)
            plan.Instances[0].Attributes).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveNativeEffectSelection>)query.Selections).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<StaticAttributeQuery>)query.Queries).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveDeclarativeEffectPlan>)query.Expansions).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveDeclarativeEdge>)query.Expansions[0].Edges).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveNativeQueryValue>)evaluation.Results).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<int>)evaluation.CompletedRootIndices).Clear());
        Assert.Empty(typeof(EveNativeStaticResult).GetConstructors());
        Assert.All(typeof(EveNativeStaticResult).GetProperties(), p => Assert.False(p.CanWrite));
        Assert.All(typeof(EveNativeStaticService).GetProperties(), p => Assert.False(p.CanWrite));
        ServiceAssertions.Check(service, fixture.Request("caracal-heavy-example-skills"),
            Selections("caracal-heavy-example-skills"), Roots("caracal-heavy-example-skills"));
        Assert.Same(plan, result.InstanceAdmission.Plan); Assert.Same(query, result.GraphAdmission.Query);
        Assert.Same(evaluation, result.Evaluation);
        ServiceAssertions.Evaluation(evaluation, query.Evaluate());
        Assert.Equal(digest, query.GraphSha256);
    }

    private static string DirectoryForStore() => Path.Combine(StaticDataFixture.Root,
        "artifacts", "T117", Guid.NewGuid().ToString("N"));
    private static EveNativeEffectSelection[] Selections(string name)
        => name.StartsWith("rifter", StringComparison.Ordinal)
            ? [new("module.gyro1", 89), new("module.gyro1", 92)]
            : [new("ship", 1024), new("ship", 5131)];
    private static StaticAttributeQuery[] Roots(string name)
        => name.StartsWith("rifter", StringComparison.Ordinal)
            ? [new("ship", 37), new("module.gun1", 64), new("module.gun2", 51), new("charge.gun1", 114)]
            : [new("ship", 37), new("module.launcher1", 51), new("charge.launcher1", 37),
                new("charge.launcher2", 114)];
}
