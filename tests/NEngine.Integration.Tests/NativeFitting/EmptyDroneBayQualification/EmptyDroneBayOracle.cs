using System.Text;
using System.Text.Json;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;

internal sealed record EmptyDroneBayObserved(EveFitAnalysis? Analysis, Exception? Error);
internal sealed record EmptyDroneBayDual(EmptyDroneBayObserved Analyze, EmptyDroneBayObserved Compile);

internal static class EmptyDroneBayOracle
{
    internal static EmptyDroneBayDual Observe(WeaponFixture fixture, StaticDataFixture files, byte[] input, string name)
    {
        var directory = Path.Combine(StaticDataFixture.Root, "docs/requests/T175/runtime", name,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var before = Identity();
        var analyze = Run(false); var compile = Run(true);
        var after = Identity(); Assert.Equal(before, after);
        File.WriteAllBytes(Path.Combine(directory, "input.json"), input);
        File.WriteAllBytes(Path.Combine(directory, "manifest.json"), files.ManifestBytes);
        foreach (var (path, bytes) in files.Content)
        {
            var target = Path.Combine(directory, "files", path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.WriteAllBytes(target, bytes);
        }
        File.WriteAllText(Path.Combine(directory, "observed.json"), JsonSerializer.Serialize(new
        {
            AcceptanceEvidence = false, Purpose = "Independent development differential, not a reference bundle.",
            IdentityBefore = before, IdentityAfter = after,
            Analyze = View(analyze), Compile = View(compile),
        }));
        return new(analyze, compile);

        EmptyDroneBayObserved Run(bool compiling)
        {
            var fitting = new EveFitting(fixture.Store, useAnalysisCache: false);
            var request = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(input));
            try { return new(compiling ? fitting.Compile(request).Analysis : fitting.Analyze(request), null); }
            catch (EngineException e) { return new(null, e); }
            catch (OverflowException e) { return new(null, e); }
        }
        object View(EmptyDroneBayObserved result) => new
        {
            result.Analysis, Type = result.Error?.GetType().FullName, result.Error?.Message,
            Code = (result.Error as EngineException)?.Code, Details = (result.Error as EngineException)?.Details,
            Issues = (result.Error as EngineException)?.Issues,
            BayBits = result.Analysis?.DroneBay is { } bay ? new[] { bay.CapacityCubicMeters,
                bay.BandwidthMegabitsPerSecond, bay.ControlRangeMeters }
                .Select(v => BitConverter.DoubleToInt64Bits(v).ToString("x16")).ToArray() : null,
        };
        string Identity()
        {
            var core = typeof(EveFitting).Assembly.Location;
            var hash = StaticDataFixture.Hash(File.ReadAllBytes(core));
            var pdb = StaticDataFixture.Hash(File.ReadAllBytes(Path.ChangeExtension(core, ".pdb")));
            Assert.Equal("6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f", hash);
            Assert.Equal("e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852", pdb);
            return JsonSerializer.Serialize(new { Core = core, CoreSha256 = hash, CorePdbSha256 = pdb,
                InputSha256 = StaticDataFixture.Hash(input), fixture.Plan.Binding,
                fixture.Plan.SubsetSha256, fixture.Plan.SourceManifestSha256,
                Files = files.Content.OrderBy(p => p.Key, StringComparer.Ordinal)
                    .Select(p => new { p.Key, Sha256 = StaticDataFixture.Hash(p.Value) }),
                Store = Directory.GetFiles(fixture.DirectoryPath, "*", SearchOption.AllDirectories)
                    .Order(StringComparer.Ordinal).Select(p => new { Path = p,
                        Sha256 = StaticDataFixture.Hash(File.ReadAllBytes(p)) }) });
        }
    }
}
