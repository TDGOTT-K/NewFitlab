using System.Reflection;
using NEngine.Kernel.Runtime;
using Xunit;

namespace NEngine.Architecture.Tests;

public sealed class KernelApiTests
{
    [Fact]
    public void KernelApiMatchesReviewedSnapshot()
    {
        var text = Render(typeof(Simulation).Assembly);
        var path = Path.Combine(Repository.Root, "api/NEngine.Kernel.txt");
        if (Environment.GetEnvironmentVariable("NENGINE_UPDATE_API") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        Assert.True(File.Exists(path), "API baseline missing; architecture owner must generate it.");
        Assert.Equal(File.ReadAllText(path).Replace("\r\n", "\n"), text);
    }

    private static string Render(Assembly assembly)
    {
        var lines = new List<string>();
        foreach (var type in assembly.GetExportedTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            var names = type.GetInterfaces().Select(t => t.ToString()).Order(StringComparer.Ordinal);
            var interfaces = string.Join(",", names);
            lines.Add($"type {type} : {type.BaseType} [{interfaces}] {type.Attributes}");
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.DeclaredOnly;
            foreach (var member in type.GetMembers(flags).OrderBy(m => m.ToString(), StringComparer.Ordinal))
            {
                if (member is Type) continue;
                var extra = member switch
                {
                    FieldInfo field => $" {field.Attributes}" +
                        (field.IsLiteral ? $" = {field.GetRawConstantValue()}" : ""),
                    MethodBase method => $" {method.Attributes} " + string.Join(";", method.GetParameters()
                        .Select(p => $"{p.Name}:{p.Attributes}:{(p.HasDefaultValue ? p.DefaultValue : "required")}")),
                    _ => ""
                };
                lines.Add($"  {member.MemberType} {member}{extra}".TrimEnd());
            }
        }
        return string.Join("\n", lines) + "\n";
    }
}
