using System.Globalization;
using NEngine.Check;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;
namespace NEngine.Engine.Tests;
public sealed class ExplainTraceTests
{
    private static CompiledFit Load(string id)
    {
        var root = Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
        var c = CaseFiles.ReadCase(Path.Combine(root, "cases/fits", id + ".json"));
        return FitCompiler.Compile(Shared.Data, CaseFiles.WithStates(
            Eft.Parse(Shared.Data, c.Eft, SkillProfile.AllFive).Fit!, c.States, c.DroneActive));
    }
    private static string Explain(CompiledFit fit, FitResult result, string target)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        ExplainTrace.Write(fit, result, target, writer);
        return writer.ToString();
    }
    [Theory]
    [InlineData("sensor-kestrel-stacking", 211, false)]
    [InlineData("armor-self-42526-42832-active", 267, false)]
    [InlineData("warp-stacking-implant", 600, false)]
    [InlineData("act-rifter-ab", 37, true)]
    public void PinnedSdeTracePreservesActualOrderOperandsAndFinalBits(string id, int attribute, bool formula)
    {
        var fit = Load(id); var result = fit.Evaluate();
        var text = Explain(fit, result, $"ship:{attribute}");
        var slot = fit.Slots[new(fit.Items.Single(i => i.Path == "ship").Index, attribute)];
        var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(fit.Program!);
        var events = replay.Events.Where(e => e.Slot == slot).ToArray();
        var lines = text.Split('\n').Where(l => l.StartsWith("  step ", StringComparison.Ordinal)).ToArray();
        Assert.Equal(events.Length, lines.Length);
        for (var i = 0; i < events.Length; i++)
        {
            var action = events[i]; var line = lines[i];
            Assert.StartsWith($"  step {i + 1} {action.Kind}", line);
            foreach (var (field, value) in new[] { ("input", action.Input), ("operand", action.Operand),
                ("factor", action.Factor), ("coefficient", action.Penalty), ("result", action.Result) })
            {
                var printed = line.Split(field + "=", StringSplitOptions.None)[1].Split(' ')[0].Trim();
                if (value is { } number)
                    Assert.Equal(BitConverter.DoubleToInt64Bits(number), BitConverter.DoubleToInt64Bits(
                        double.Parse(printed, CultureInfo.InvariantCulture)));
                else Assert.Equal("-", printed);
            }
            if (action.ModifierId is { } modifier)
            {
                var edge = fit.Edges.Single(e => fit.Slots[e.Target] == slot && e.Id == modifier);
                Assert.Contains($"effect={edge.EffectId} (", line);
                Assert.Contains($"operation={edge.Operation}", line);
            }
        }
        Assert.Equal(BitConverter.DoubleToInt64Bits(result.Attribute("ship", attribute)),
            BitConverter.DoubleToInt64Bits(replay.Slots[slot].Value!.Value));
        Assert.Contains("matches final bits=True", text);
        if (id.StartsWith("armor-self-", StringComparison.Ordinal)) Assert.Contains("effect=6732", text);
        if (formula)
        {
            Assert.Contains(events,
                e => e.Kind == AttributeReplayKind.Formula && e.FormulaOperation == FormulaOp.Divide);
            Assert.Contains("read=med:0:", text);
            Assert.Contains("formula=Multiply", text);
        }
        else
        {
            Assert.Contains(events, e => e.Kind == AttributeReplayKind.Penalty && e.Rank == 1 && e.Penalty < 1);
            Assert.Contains("sourceEligible=True configuredGroup=2", text);
            Assert.Contains("group=2 rank=1", text);
            if (id == "warp-stacking-implant") Assert.Contains("sourceEligible=False configuredGroup=2", text);
        }
    }
    [Theory]
    [InlineData(42694, "med:2:73")]
    [InlineData(42695, "ship:271")]
    [InlineData(42696, "ship:263")]
    public void ShieldReceiversExplainFinalSourceAndEffectWithoutRuntimeSupport(int charge, string target)
    {
        var fit = Load($"shield-self-43555-{charge}-active");
        var text = Explain(fit, fit.Evaluate(), target);
        Assert.Contains("effect=6733 (", text);
        Assert.Contains("from=high:0", text);
        Assert.Contains("high:0:2469", text);
        Assert.Contains("operation=PostPercent", text);
        Assert.Contains("matches final bits=True", text);
    }
    [Fact]
    public void UnmodifiedAndUnavailableTargetsKeepRequestedIdentityWithoutFabricatedZero()
    {
        var fit = Load("cargo-rig"); var result = fit.Evaluate();
        var text = Explain(fit, result, "ship:283");
        Assert.Contains("explain ship:283 item=", text);
        Assert.Contains("SlotStart", text); Assert.Contains("SlotEnd", text);
        Assert.Contains("unmodified target", text); Assert.Contains("matches final bits=True", text);
        Assert.Contains("final=-", Explain(fit, result, "ship:999999"));
        Assert.Contains("target has no compiled slot", Explain(fit, result, "ship:999999"));
        Assert.Contains("explain low:99:38: unavailable (item not admitted)", Explain(fit, result, "low:99:38"));
        var noProgram = new CompiledFit(fit.Data, fit.Items, fit.Edges, [], null, fit.Issues, fit.Layout);
        Assert.Contains("no compiled program", Explain(noProgram, noProgram.Evaluate(), "ship:38"));
        var builder = new AttributeProgramBuilder();
        for (var i = 0; i < fit.Program!.SlotCount; i++)
        {
            var definition = fit.Program.Slot(i);
            builder.AddSlot(definition.BaseValue, definition.HasBase, definition.Stackable);
        }
        var target = new ItemAttribute(fit.Items.Single(i => i.Path == "ship").Index, 38);
        var edge = new Edge(target, ModifierOperation.PostDivide, default, [new(FormulaOp.Constant, 0)], 0, 59, 0);
        builder.AddConstantModifier(fit.Slots[target], edge.Id, edge.Operation, false, 0, 0);
        var faulted = new CompiledFit(fit.Data, fit.Items, [edge], fit.Slots.ToDictionary(),
            builder.Build().Program, [], fit.Layout);
        text = Explain(faulted, faulted.Evaluate(), "ship:38");
        Assert.Contains("final=-", text); Assert.Contains("replay fault=DivideByZero", text);
        Assert.DoesNotContain("matches final bits=True", text); Assert.DoesNotContain(" Apply ", text);
    }
}
