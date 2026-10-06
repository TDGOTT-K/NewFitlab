using System.Collections.Generic;

namespace NEngine.Dogma;

public static partial class DogmaProgramCompiler
{
    /// <summary>One physical DAG union; candidate existence never establishes query eligibility.</summary>
    public static GraphConditionalPrefixCompileResult CompileConditionalPrefix(AttributeGraph graph,
        IReadOnlyList<AttributeKey> qualificationCandidates, IReadOnlyList<AttributeKey> userCandidates)
    {
        var validated = new GraphValidation();
        if (!validated.Validate(graph))
            return new(null, GraphRootSegment.None, -1, validated.Error!.Error, validated.Error.Location);
        var qualification = Copy(qualificationCandidates);
        var user = Copy(userCandidates);
        var error = ValidateRoots(qualification, GraphRootSegment.Qualification)
            ?? ValidateRoots(user, GraphRootSegment.User);
        if (error is not null) return error;

        var table = new ConditionalDependencyTable(validated, qualification, user);
        var included = table.CollectPhysicalKeys();
        var compiled = Build(validated, included, []).Value!;
        return new(new ConditionalPrefixDescriptor(compiled, table, qualification, user),
            GraphRootSegment.None, -1, GraphError.None, "");

        GraphConditionalPrefixCompileResult? ValidateRoots(AttributeKey[] roots, GraphRootSegment segment)
        {
            for (var i = 0; i < roots.Length; i++)
                if (!validated.Exists(roots[i])) return new(null, segment, i, GraphError.RootReference,
                    roots[i].ToString());
            return null;
        }
    }

    private static AttributeKey[] Copy(IReadOnlyList<AttributeKey> source)
    {
        var result = new AttributeKey[source.Count];
        for (var i = 0; i < result.Length; i++) result[i] = source[i];
        return result;
    }
}
