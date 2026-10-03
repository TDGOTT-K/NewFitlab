using System.Globalization;
using System.Text;
using System.Text.Json;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Input;

namespace NEngine.Integration.Tests.NativeFitting.Reference;

public enum ReferenceVariant { Original, Offline, Active, Overheated, Reversed, AllActive, AllOverheated }

// The only expected-value path is the unmodified frozen public API and its independent SDE store.
public sealed class FrozenFitReference
{
    internal InstanceFixture Input { get; } = new();
    internal SdeStore Store { get; }
    private readonly EveFitting engine;
    internal IReadOnlyDictionary<int, DogmaAttribute> Definitions { get; }

    public FrozenFitReference()
    {
        var directory = Path.Combine(StaticDataFixture.Root, ".tools/T127-reference", Guid.NewGuid().ToString("N"));
        Store = Input.Store(directory);
        engine = new(Store, useAnalysisCache: false);
        Definitions = EveDogmaAttributes.Load(Store);
    }

    internal byte[] Request(string name, ReferenceVariant variant)
    {
        var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(Input.Request(name)));
        if (variant == ReferenceVariant.Reversed) request.Items.Reverse();
        else if (variant is ReferenceVariant.AllActive or ReferenceVariant.AllOverheated)
            for (var i = 0; i < request.Items.Count; i++)
                request.Items[i] = request.Items[i] with
                { Active = true, Overheated = variant == ReferenceVariant.AllOverheated };
        else if (variant != ReferenceVariant.Original)
            request.Items[0] = request.Items[0] with
            {
                Online = variant != ReferenceVariant.Offline,
                Active = variant is ReferenceVariant.Active or ReferenceVariant.Overheated,
                Overheated = variant == ReferenceVariant.Overheated,
            };
        return JsonSerializer.SerializeToUtf8Bytes(request, Wire.Json);
    }

    internal FrozenQualification Qualify(byte[] json)
    {
        var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(json));
        var analysis = engine.Analyze(request);
        try
        {
            var compiled = engine.Compile(request);
            return new(analysis, compiled.ExportGraph(), compiled.EvaluateBase(), null);
        }
        catch (EngineException e) when (e.Code == "EVE_COMPILE_COVERAGE")
        { return new(analysis, null, null, e.Code); }
    }

    internal static StaticAttributeQuery Root(string key)
    {
        var slash = key.LastIndexOf('/');
        return new(key[..slash], int.Parse(key[(slash + 1)..], CultureInfo.InvariantCulture), true);
    }
}

internal sealed record FrozenQualification(EveFitAnalysis Analysis, EveFittingGraphSnapshot? Snapshot,
    IReadOnlyDictionary<string, DogmaTrace>? BaseTraces, string? Rejection);
