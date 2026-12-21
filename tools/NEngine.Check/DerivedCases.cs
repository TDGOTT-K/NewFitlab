using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.Fitting;

namespace NEngine.Check;

/// <summary>Explicit fitted references only. Synthetic controls do not earn pass credit.</summary>
internal static partial class DerivedCases
{
    internal static readonly string[] Groups = ["capacitor-usage", "capacitor-average", "capacitor-discrete",
        "capacitor-curve", "turret-application", "missile-application", "fighter-application", "drone-control-range",
        "sentry-application", "mobile-drone-application"];

    internal static IEnumerable<DerivedVerdict> Run(string root, string? only, StaticData data)
    {
        var server = new FittingRpcServer(new FittingSession(data));
        foreach (var verdict in Usage(root, only, data, server).Concat(Capacitor(root, only, data, server))
            .Concat(Curve(root, only, data, server)).Concat(Turret(root, only, data, server))
            .Concat(Missile(root, only, data, server)).Concat(DroneControlRange(root, only, data, server))
            .Concat(Drone(root, only, data, server, "sentry-application", "fit.sentryApplication"))
            .Concat(Drone(root, only, data, server, "mobile-drone-application", "fit.mobileDroneApplication"))
            .Concat(FighterPrimaryLimit(root, only, data, server)))
            yield return verdict;
<<<<<<< HEAD
=======
        // No fitted fighter reference fixtures. Zero rows, zero pass credit.
>>>>>>> 20b152b3b83eb03424af356b99c9a8743a6fb52c
    }

    private static JsonNode Capture(string root, string relative, string generator, StaticData data)
    {
        var capture = JsonNode.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures", relative)))!;
        if ((string?)capture["revision"] != TurretApplication.ReferenceRevision
            || (string?)capture["generator"] != generator || (int?)capture["dataBuild"] != data.Build
            || (string?)capture["dataSourceSha256"] != data.SourceSha256)
            throw new InvalidDataException("Derived reference provenance mismatch: " + relative);
        return capture;
    }

    private static JsonNode Reply(FittingRpcServer server, string method, object request)
        => JsonNode.Parse(server.ProcessLine(JsonSerializer.Serialize(
            new { jsonrpc = "2.0", id = 1, method, @params = request }, FitEvalContract.Json))!)!;

    private static JsonNode Call(FittingRpcServer server, string method, object request)
    {
        var reply = Reply(server, method, request);
        return reply["result"] ?? throw new InvalidDataException(method + ": " + reply["error"]);
    }

<<<<<<< HEAD
    // Only the owner-bound fitted maximum is a native number here. Neither the rejected bay stack
    // nor the observed quantity supplies a damage, cycle or DPS reference.
    private static IEnumerable<DerivedVerdict> FighterPrimaryLimit(string root, string? only, StaticData data,
        FittingRpcServer server)
    {
        const string group = "fighter-application", method = "fit.fighterPrimary";
        const string id = "derived/fighter-application/kb-45649-primary-limit";
        if (only is not null && only != id) yield break;
        var path = Path.Combine(root, "cases/ref/pyfa/fighter-projection/kb-45649-pyfa.json");
        var capture = JsonNode.Parse(File.ReadAllText(path))!;
        var generator = capture["generator"]!;
        var sample = CaseFiles.ReadCase(Path.Combine(root, "cases/fits/kb-45649.json"));
        if ((string?)capture["case"] != sample.Id || (string?)generator["tool"] != "pyfa"
            || (string?)generator["data"] != data.Build.ToString(System.Globalization.CultureInfo.InvariantCulture)
            || (string?)capture["sdeSha256"] != data.SourceSha256 || (string?)capture["pyfaArchiveSha256"]
                != "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944")
            throw new InvalidDataException("Derived reference provenance mismatch: " + path);
        var parsed = Eft.Parse(data, sample.Eft, sample.Skills);
        if (parsed.Fit is null || parsed.Errors.Count != 0) throw new InvalidDataException(sample.Id);
        var fit = CaseFiles.WithStates(parsed.Fit, sample.States, sample.DroneActive);
        var native = capture["ownerBoundProjection"]!.AsArray().Single(f => (string?)f!["path"] == "drone:0")!;
        var selected = fit.Drones.Single(d => d.Index == 0);
        var observed = (int)native["quantity"]!;
        if ((bool?)native["ownerBound"] != true || (int?)native["typeId"] != selected.TypeId
            || (int?)native["recordedQuantity"] != selected.Count || observed >= selected.Count)
            throw new InvalidDataException("Fighter input mismatch: " + sample.Id);

        FighterPrimaryRequest Request(int count) => new(FighterPrimary.Version,
            new(FitEvalContract.Version, fit.HullTypeId,
                fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, m.State,
                    m.ChargeTypeId)).ToArray(),
                fit.Drones.Select(d => new FitDroneRequest(d.Index, d.TypeId,
                    d.Index == selected.Index ? count : d.Count, d.Active)).ToArray(),
                fit.Implants, fit.Boosters, fit.Skills,
                fit.Cargo.Select(c => new FitCargoRequest(c.TypeId, c.Quantity)).ToArray()), selected.Index);

        var comparison = new DerivedComparison();
        var recorded = Reply(server, method, Request(selected.Count));
        comparison.Require((int?)recorded["error"]?["code"] == -32602 && recorded["result"] is null,
            "The recorded fighter stack must be rejected, never clamped");
        var actual = Call(server, method, Request(observed));
        var source = actual["source"];
        comparison.Require((string?)actual["status"] == "available" && (string?)source?["path"] == "drone:0"
            && (int?)source?["typeId"] == selected.TypeId && (int?)source?["memberCount"] == observed,
            "Selected light fighter mismatch");
        comparison.Number("maximumMembers", (int)native["maxQuantity"]!, (double?)source?["maximumMembers"],
            exact: true);
        yield return comparison.Finish(id, group);
=======
    private static IEnumerable<DerivedVerdict> Missile(string root, string? only, StaticData data,
        FittingRpcServer server)
    {
        const string group = "missile-application";
        foreach (var version in new[] { MissileApplication.RocketVersion, MissileApplication.HeavyVersion })
        {
            var path = Path.Combine(root, "tests/fixtures", version, "pyfa.json");
            var capture = JsonNode.Parse(File.ReadAllText(path))!;
            var generator = capture["generator"]!;
            if ((string?)generator["tool"] != "pyfa"
                || (string?)generator["revision"] != TurretApplication.ReferenceRevision
                || (string?)generator["sourceArchiveSha256"]
                    != "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
                || (int?)generator["dataBuild"] != data.Build
                || (string?)generator["dataSourceSha256"] != data.SourceSha256)
                throw new InvalidDataException("Derived reference provenance mismatch: " + path);
            foreach (var sample in capture["samples"]!.AsArray())
            {
                var id = $"derived/{group}/{sample!["id"]!.GetValue<string>()}";
                if (only is not null && only != id) continue;
                var fit = sample["fit"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
                var module = sample["source"]!["modulePath"]!.GetValue<string>();
                var charge = sample["finalCharge"]!;
                var comparison = new DerivedComparison();
                foreach (var expected in sample["targets"]!.AsArray())
                {
                    var target = expected!["target"]!
                        .Deserialize<MissileApplicationTargetRequest>(FitEvalContract.Json)!;
                    var actual = Call(server, "fit.missileApplication",
                        new MissileApplicationRequest(version, fit, module, target));
                    var prefix = $"{target.SignatureRadiusMeters}m/{target.SpeedMetersPerSecond}mps/";
                    comparison.Require((string?)actual["status"] == "available", prefix + "expected available");
                    comparison.Require(JsonNode.DeepEquals(actual["source"], sample["source"]),
                        prefix + "selected source mismatch");
                    comparison.Require(JsonNode.DeepEquals(actual["target"], expected["target"]),
                        prefix + "target mismatch");
                    foreach (var key in new[] { "scope", "assumption", "cyclePolicy" })
                        comparison.Require(JsonNode.DeepEquals(actual[key], capture[key]), prefix + key + " mismatch");
                    var values = actual["values"];
                    foreach (var (attr, key) in new[] { ("654", "explosionRadiusMeters"),
                        ("653", "explosionVelocityMetersPerSecond"), ("1353", "damageReductionFactor") })
                        comparison.Numbers(charge[attr]!, values?[key], prefix + key);
                    foreach (var key in new[] { "cycleSeconds", "baseVolley" })
                        comparison.Numbers(sample[key]!, values?[key], prefix + key);
                    foreach (var key in new[] { "applicationFactor", "appliedVolley", "appliedDamagePerSecond" })
                        comparison.Numbers(expected[key]!, values?[key], prefix + key);
                }
                // Each native sample has one fitted source and several target conditions, not several fits.
                yield return comparison.Finish(id, group);
            }
        }
>>>>>>> 20b152b3b83eb03424af356b99c9a8743a6fb52c
    }

    private static IEnumerable<DerivedVerdict> DroneControlRange(string root, string? only, StaticData data,
        FittingRpcServer server)
    {
        const string group = "drone-control-range", key = "drone.control_range_m";
        var path = Path.Combine(root, "tests/fixtures", group, "pyfa.json");
        var capture = JsonNode.Parse(File.ReadAllText(path))!;
        var source = capture["generator"]!;
        if ((string?)source["tool"] != "pyfa" || (string?)source["revision"] != TurretApplication.ReferenceRevision
            || (int?)source["dataBuild"] != data.Build || (string?)source["dataSourceSha256"] != data.SourceSha256
            || (string?)capture["nativeExtraAttribute"] != "droneControlRange" || (int?)capture["unitId"] != 1)
            throw new InvalidDataException("Derived reference provenance mismatch: " + path);
        foreach (var sample in capture["samples"]!.AsArray())
        {
            var id = $"derived/{group}/{sample!["id"]!.GetValue<string>()}";
            if (only is not null && only != id) continue;
            var actual = Call(server, "fit.evaluate", sample["fit"]!);
            var comparison = new DerivedComparison();
            comparison.Number(key, (double)sample["stats"]![key]!, (double?)actual["stats"]?[key], exact: true);
            yield return comparison.Finish(id, group);
        }
    }

    private static IEnumerable<DerivedVerdict> Drone(string root, string? only, StaticData data,
        FittingRpcServer server, string group, string method)
    {
        var capture = Capture(root, $"{group}-v1/pyfa.json", $"unchanged-pyfa-native-{group}", data);
        foreach (var sample in capture["samples"]!.AsArray())
        {
            var id = $"derived/{group}/{sample!["id"]!.GetValue<string>()}";
            if (only is not null && only != id) continue;
            var actual = Call(server, method, sample["request"]!);
            var comparison = CompareDrone(sample, actual);
            if (method == "fit.mobileDroneApplication")
            {
                comparison.Require((string?)actual["branch"] == (string)sample["branch"]!, "Graph branch mismatch");
                comparison.Require((string?)actual["graphMode"] == (string)sample["request"]!["graphMode"]!,
                    "Graph mode mismatch");
            }
            yield return comparison.Finish(id, group);
        }
    }

    private static DerivedComparison CompareDrone(JsonNode sample, JsonNode actual)
    {
        var comparison = new DerivedComparison();
        var request = sample["request"]!;
        var drone = request["fit"]!["drones"]!.AsArray().Single()!;
        var source = actual["source"];
        comparison.Require((string?)actual["status"] == "available", "Expected an available drone stack");
        comparison.Require((string?)actual["dronePath"] == (string?)request["dronePath"]
            && (int?)source?["droneTypeId"] == (int)drone["typeId"]!, "Selected drone mismatch");
        comparison.Require((int?)source?["count"] == (int)drone["count"]!
            && (int?)source?["requestedActiveCount"] == (int)drone["active"]!
            && (double?)source?["effectiveActiveCount"] == (int)drone["active"]!, "Drone allocation mismatch");
        foreach (var key in new[] { "attributes", "geometry", "rangeFactor", "trackingFactor",
            "hitProbability", "meanDamageMultiplier", "perUnit", "selectedStack" })
        {
            if (sample[key] is { } expected) comparison.Numbers(expected, actual[key], key);
            else comparison.Require((string?)sample["branch"] == "catchUpAssumption"
                && key is ("geometry" or "rangeFactor" or "trackingFactor")
                && sample.AsObject().ContainsKey(key) && actual.AsObject().ContainsKey(key) && actual[key] is null,
                $"Missing reference or unexpected catch-up value: {key}");
        }
        return comparison;
    }

    private static IEnumerable<DerivedVerdict> Turret(string root, string? only, StaticData data,
        FittingRpcServer server)
    {
        foreach (var (file, generator) in new[] {
            ("pyfa.json", "unchanged-pyfa-native-turret-application"),
            ("artillery-pyfa.json", "unchanged-pyfa-native-artillery-turret-application") })
        {
            var capture = Capture(root, "turret-application-v1/" + file, generator, data);
            foreach (var sample in capture["samples"]!.AsArray())
            {
                var id = "derived/turret-application/" + sample!["id"]!.GetValue<string>();
                if (only is not null && only != id) continue;
                var request = sample["request"]!.Deserialize<TurretApplicationRequest>(FitEvalContract.Json)!;
                var actual = Call(server, "fit.turretApplication", request);
                var comparison = new DerivedComparison();
                comparison.Require((string?)actual["status"] == "available", "Expected an available source");
                foreach (var key in new[] { "attributes", "hitProbability", "meanDamageMultiplier", "expectedShot",
                    "expectedHpPerSecond" }) comparison.Numbers(sample[key]!, actual[key], key);
                if (request.Target.AngularSpeedRadPerSecond == 0)
                    comparison.Numbers(sample["rangeOnlyAppliedVolley"]!, actual["expectedShot"], "rangeOnlyVolley");
                yield return comparison.Finish(id, "turret-application");
            }
        }
    }

    private static IEnumerable<DerivedVerdict> Usage(string root, string? only, StaticData data,
        FittingRpcServer server)
    {
        var capture = Capture(root, "capacitor-usage-v1/pyfa.json", "unchanged-pyfa-native-capUse", data);
        foreach (var sample in capture["samples"]!.AsArray())
        {
            var id = "derived/capacitor-usage/" + sample!["id"]!.GetValue<string>();
            if (only is not null && only != id) continue;
            var fit = sample["request"]!.Deserialize<FitEvalRequest>(FitEvalContract.Json)!;
            var actual = Call(server, "fit.capacitorUsage", new CapacitorUsageRequest(CapacitorUsage.Version, fit))
                .Deserialize<CapacitorUsageResponse>(FitEvalContract.Json)!;
            var comparison = new DerivedComparison();
            comparison.Require(actual.Complete, "Expected complete own usage");
            foreach (var expected in sample["modules"]!.AsArray())
            {
                var row = actual.Modules.Single(m => m.Path == (string?)expected!["path"]);
                if ((int?)expected!["effectId"] is 48 or 6197)
                {
                    // Negative native receipt is not an own-load reference. Keep its explicit exclusion.
                    comparison.Require(row.OwnUsageGjPerSecond == 0, "Receipt must not become own load");
                    comparison.ReferenceGaps++;
                    continue;
                }
                comparison.Number(row.Path + "/rate", (double)expected["nativeCapUse"]!, row.OwnUsageGjPerSecond);
                if (row.Status != "available") continue;
                comparison.Require(row.Source?.EffectId == (int?)expected["effectId"], "Default effect mismatch");
                comparison.Number(row.Path + "/cost", (double)expected["finalCapacitorNeed"]!,
                    row.CostGjPerActivation);
                comparison.Number(row.Path + "/cycle", (double)expected["nativeRawCycleMilliseconds"]! / 1000,
                    row.CycleSeconds);
            }
            yield return comparison.Finish(id, "capacitor-usage");
        }
    }
}
