using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;

var testBin = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
if (File.Exists(output)) throw new InvalidOperationException("Refuse to overwrite a preflight receipt.");
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var path = Path.Combine(testBin, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};
var tests = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(testBin,
    "NEngine.Integration.Tests.dll"));
var casesType = tests.GetType("NEngine.Integration.Tests.NativeFitting.GroupReference.GroupCases", true)!;
var fixtureType = tests.GetType("NEngine.Integration.Tests.NativeFitting.Effects.Declarative.EffectFixture", true)!;
const BindingFlags internalStatic = BindingFlags.NonPublic | BindingFlags.Static;
const BindingFlags internalInstance = BindingFlags.NonPublic | BindingFlags.Instance;
var cases = (Array)casesType.GetField("All", internalStatic)!.GetValue(null)!;
var observations = new List<object>();
foreach (var c in cases)
{
    // Reflection is confined to existing test fixture access, never production objects or constructors.
    // The fixture itself executes the unmodified public data and instance admission APIs.
    var request = (JsonObject)casesType.GetMethod("Request", internalStatic)!.Invoke(null, [c])!;
    var files = casesType.GetMethod("Files", internalStatic)!.Invoke(null, [c, new JsonArray()])!;
    using var fixture = (IDisposable)fixtureType.GetConstructors(internalInstance).Single()
        .Invoke([files, request]);
    var instances = (EveFitInstancePlan)fixtureType.GetProperty("Plan", internalInstance)!.GetValue(fixture)!;
    var data = (AdmittedEveStaticData)fixtureType.GetProperty("Data", internalInstance)!.GetValue(fixture)!;
    var application = EveOrdinaryEffectApplication.CompileWithInstallation(instances, data);
    var planning = application.Succeeded ? EveOrdinaryQualificationPlanning.Create(application) : null;
    var id = (string)c!.GetType().GetProperty("Id")!.GetValue(c)!;
    var sourceHash = instances.SourceManifestSha256;
    observations.Add(new
    {
        Id = id, application.Succeeded, ApplicationError = application.Error,
        StateDiagnostics = application.StateDiagnostics.Select(d => d.Code).ToArray(),
        InstallationDiagnostics = application.InstallationValidation?.Diagnostics.Select(d => d.Code).ToArray(),
        PlanningSucceeded = planning?.Succeeded, PlanningError = planning?.Error,
        RootCount = planning?.Plan?.RootPlan.Roots.Count,
        Instances = instances.Instances.Count, instances.InputSha256, instances.SubsetSha256,
        SourceManifestSha256 = sourceHash,
        OriginalInstallationObject = planning?.Plan is null ? (bool?)null
            : ReferenceEquals(planning.Plan.InstallationValidation, application.InstallationValidation),
    });
}
var receipt = new
{
    Scope = "T139 fixture reachability through public application and T138 cold planning only",
    TestAssembly = tests.Location, TestAssemblySha256 = Hash(tests.Location),
    AdmissionAssemblySha256 = Hash(typeof(EveOrdinaryQualificationPlanning).Assembly.Location),
    Observations = observations,
};
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
File.WriteAllText(output, JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(output);
static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
