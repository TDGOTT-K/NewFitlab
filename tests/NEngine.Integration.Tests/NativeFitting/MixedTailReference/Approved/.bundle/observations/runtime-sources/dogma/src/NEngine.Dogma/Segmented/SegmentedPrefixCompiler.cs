using System.Collections.Generic;

namespace NEngine.Dogma;

public static partial class DogmaProgramCompiler
{
    /// <summary>Separate traversal caches, one validation and one final program with user-only roots.</summary>
    public static GraphSegmentedPrefixCompileResult CompileSegmentedPrefix(AttributeGraph graph,
        IReadOnlyList<AttributeKey> qualificationRoots, IReadOnlyList<AttributeKey> userRoots)
    {
        var validated = new GraphValidation();
        if (!validated.Validate(graph))
            return new(null, [], GraphRootSegment.None, -1, validated.Error!.Error, validated.Error.Location);
        var qualification = new RootClosure(validated);
        var user = new RootClosure(validated);
        var acceptedQualification = new List<AttributeKey>();
        var acceptedUser = new List<AttributeKey>();
        var segment = GraphRootSegment.Qualification;
        var error = Visit(qualificationRoots, qualification, acceptedQualification, out var stopped);
        if (error is null)
        {
            segment = GraphRootSegment.User;
            error = Visit(userRoots, user, acceptedUser, out stopped);
        }
        if (error?.Error == GraphError.RootReference)
            return new(null, [], segment, stopped, error.Error, error.Location);

        // Union only after both traversals stop; it must never prime either traversal's cache.
        var included = new HashSet<AttributeKey>(qualification.Keys);
        included.UnionWith(user.Keys);
        var compiled = Build(validated, included, acceptedUser).Value!;
        var slots = new int[acceptedQualification.Count];
        for (var i = 0; i < slots.Length; i++) compiled.TrySlot(acceptedQualification[i], out slots[i]);
        return new(compiled, slots, error is null ? GraphRootSegment.None : segment, stopped,
            error?.Error ?? GraphError.None, error?.Location ?? "");

        GraphCompileResult? Visit(IReadOnlyList<AttributeKey> roots, RootClosure closure,
            List<AttributeKey> accepted, out int index)
        {
            for (index = 0; index < roots.Count; index++)
            {
                var root = roots[index];
                if (!validated.Exists(root)) return new(null, GraphError.RootReference, root.ToString());
                if (!closure.TryRoot(root)) return closure.Error!;
                accepted.Add(root);
            }
            index = -1;
            return null;
        }
    }
}
