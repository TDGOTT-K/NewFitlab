using System.Collections;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Core.Fitting;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.StateValidation;

internal static class StateAssertions
{
    internal static void Issues(IEnumerable<FitIssue> expected, IReadOnlyList<EveOrdinaryStateDiagnostic> actual)
    {
        var rows = expected.ToArray();
        Assert.Equal(rows.Length, actual.Count);
        for (var i = 0; i < rows.Length; i++)
        {
            Assert.Equal(rows[i].Code, actual[i].Code);
            Assert.Equal(rows[i].Message, actual[i].Message);
            Assert.Equal(rows[i].InstanceId, actual[i].InstanceId);
            Assert.Null(rows[i].Details); Assert.Null(actual[i].Details);
        }
    }

    internal static void Origins(EveFitInstancePlan plan, IReadOnlyList<EveOrdinaryStateDiagnostic> actual)
    {
        var modules = plan.Instances.Where(i => i.CategoryId == 7).ToArray();
        foreach (var diagnostic in actual)
        {
            Assert.Same(modules[diagnostic.ModuleIndex], diagnostic.Module);
            Assert.Same(plan.Instances[diagnostic.InstanceIndex], diagnostic.Module);
            Assert.Same(diagnostic.Module.TypeSource, diagnostic.TypeSource);
            Assert.Same(plan.DeclaredStates.Single(s => s.InstanceId == diagnostic.Module.Id),
                diagnostic.DeclaredState);
            Assert.Equal("module." + diagnostic.InstanceId, diagnostic.Module.Id);
            var dogma = plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == diagnostic.Module.TypeId);
            Assert.Same(dogma?.Record, diagnostic.DogmaSource);
        }
        Assert.True(Assert.IsAssignableFrom<IList>(actual).IsReadOnly);
        Assert.Throws<NotSupportedException>(() => ((IList)actual).Clear());
    }

    internal static void Discovery(EveModuleConfiguration expected, bool active, bool hot,
        IReadOnlyList<EveOrdinaryStateDiagnostic> actual)
    {
        var activeState = expected.States["active"];
        var activeIssue = actual.SingleOrDefault(d => d.Kind is EveOrdinaryStateDiagnosticKind.ActiveNotApplicable
            or EveOrdinaryStateDiagnosticKind.ActiveUnresolved);
        if (!active || activeState.State == "requires_fit_validation") Assert.Null(activeIssue);
        else
        {
            Assert.NotNull(activeIssue);
            Assert.Equal(activeState.State == "unknown" ? EveOrdinaryStateDiagnosticKind.ActiveUnresolved
                : EveOrdinaryStateDiagnosticKind.ActiveNotApplicable, activeIssue.Kind);
            var reasons = new Dictionary<string, EveOrdinaryStateReason>
            {
                ["AMBIGUOUS_DEFAULT_EFFECT"] = EveOrdinaryStateReason.AmbiguousDefaultEffect,
                ["ACTIVATION_EFFECT_WITHOUT_UNIQUE_DEFAULT"] =
                    EveOrdinaryStateReason.ActivationEffectWithoutUniqueDefault,
                ["UNINTERPRETED_EFFECT_CATEGORY"] = EveOrdinaryStateReason.UninterpretedEffectCategory,
                ["NO_DECLARED_ACTIVATION_EFFECT"] = EveOrdinaryStateReason.NoDeclaredActivationEffect,
            };
            Assert.Equal(reasons[activeState.Reason], activeIssue.Reason);
        }
        var overheat = actual.SingleOrDefault(d => d.Kind == EveOrdinaryStateDiagnosticKind.OverheatNotApplicable);
        Assert.Equal(hot && expected.States["overheated"].State == "not_applicable", overheat is not null);
        if (overheat is not null) Assert.Equal(EveOrdinaryStateReason.NoDeclaredOverloadEffect, overheat.Reason);
    }
}
