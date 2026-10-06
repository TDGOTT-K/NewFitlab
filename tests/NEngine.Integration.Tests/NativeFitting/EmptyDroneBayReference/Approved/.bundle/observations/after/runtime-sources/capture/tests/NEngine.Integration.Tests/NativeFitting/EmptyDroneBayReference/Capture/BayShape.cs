using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal static class BayShape
{
    internal static void Verify(BayCase c, JsonObject result)
    {
        Assert.True(result["PublicAnalyzeExecuted"]!.GetValue<bool>());
        Assert.True(result["PublicCompileExecuted"]!.GetValue<bool>());
        Assert.False(result["AnalysisCacheEnabled"]!.GetValue<bool>());
        var overflow = c.Id == "count-intmax-plus-one";
        var rangeFailure = c.Id is "range-over" or "final-negative" or "count-over-final-negative";
        if (overflow || rangeFailure)
        {
            Assert.Null(result["Analysis"]); Assert.Null(result["Compile"]); Assert.Null(result["CompileAnalysis"]);
            foreach (var name in new[] { "AnalyzeFailure", "CompileFailure" })
            {
                var failure = result[name]!;
                Assert.Equal(overflow ? "System.OverflowException" : "NEngine.Core.EngineException",
                    failure["ThrowType"]!.GetValue<string>());
                var message = overflow ? "Arithmetic operation resulted in an overflow."
                    : "Finite bounded native drone control distance required.";
                Assert.Equal(message, failure["ThrowMessage"]!.GetValue<string>());
                Assert.Equal(message, failure["Message"]!.GetValue<string>());
                Assert.Null(failure["Details"]); Assert.Null(failure["Issues"]);
                if (overflow)
                { Assert.Null(failure["EngineFailure"]); Assert.Null(failure["Code"]); }
                else
                {
                    Assert.Equal("EVE_DRONE_CONTROL_RANGE", failure["Code"]!.GetValue<string>());
                    Assert.Equal(new[] { "Code", "Message", "Details", "Issues" },
                        failure["EngineFailure"]!.AsObject().Select(p => p.Key));
                    Assert.Equal("EVE_DRONE_CONTROL_RANGE",
                        failure["EngineFailure"]!["Code"]!.GetValue<string>());
                    Assert.Equal(message, failure["EngineFailure"]!["Message"]!.GetValue<string>());
                    Assert.Null(failure["EngineFailure"]!["Details"]);
                    Assert.Null(failure["EngineFailure"]!["Issues"]);
                }
            }
            return;
        }
        Assert.Null(result["AnalyzeFailure"]); Assert.Null(result["CompileFailure"]);
        Assert.Equal(new[] { "Source", "GraphHash", "FitHash", "Analysis", "ExportGraph", "EvaluateBase" },
            result["Compile"]!.AsObject().Select(p => p.Key));
        BayJson.Equal(result["Analysis"], result["Compile"]!["Analysis"], c.Id + "/dual-analysis");
        BayJson.Equal(result["Analysis"], result["CompileAnalysis"], c.Id + "/compile-analysis");
        var expectedBits = c.Id switch
        {
            "range-upper" => "41cdcd6500000000",
            "final-zero" => "0000000000000000",
            "final-minus-zero" => "8000000000000000",
            _ => "40d3880000000000",
        };
        foreach (var analysis in new[] { result["Analysis"]!, result["Compile"]!["Analysis"]! })
        {
            Assert.Equal(80, analysis.AsObject().Count);
            Assert.Empty(analysis["Errors"]!.AsArray()); Assert.Empty(analysis["Warnings"]!.AsArray());
            Assert.Equal(new[] { "z.gun.20", "a.missile.3" }, analysis["Weapons"]!.AsObject().Select(p => p.Key));
            var bay = analysis["DroneBay"]!;
            Assert.Equal(expectedBits, bay["ControlRangeMeters"]!.GetValue<string>());
            Assert.Equal(c.Id == "count-intmax" ? int.MaxValue : 0, bay["MaximumActive"]!.GetValue<int>());
            Assert.Equal(4, bay.AsObject().Count);
        }
        Assert.NotNull(result["Compile"]!["ExportGraph"]!["Graph"]);
        Assert.NotEmpty(result["Compile"]!["ExportGraph"]!["EvaluationKeys"]!.AsArray());
        Assert.NotEmpty(result["Compile"]!["EvaluateBase"]!.AsObject());
    }
}
