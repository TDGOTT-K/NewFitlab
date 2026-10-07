using System.Collections.Generic;

namespace NEngine.World;

/// <summary>
/// Shows mapped entities whose owner is friendly to the observing party.
/// Ownership determines faction visibility; a friendly controller alone does not grant it.
/// <see cref="Partition.Observe"/> also includes the observer's own and controlled entities,
/// removes unmapped identities and orders the result before the ruleset projects it.
/// </summary>
/// <remarks>
/// Stances are read from the partition's current affiliation on each observation, including
/// its default stance for unlisted pairs. The policy keeps no cached ownership or relations.
/// Select this policy through <see cref="World.Add"/>; the default remains <see cref="AllVisible"/>.
/// </remarks>
public sealed class FactionVisible : IVisibility
{
    public static readonly FactionVisible Instance = new();

    /// <summary>
    /// Enumerates friendly-owned identities from the partition's current mapping.
    /// The observer's controller-based visibility is supplied by <see cref="Partition.Observe"/>.
    /// </summary>
    public IEnumerable<GlobalId> Visible(IPartitionContext context, PartyId observer)
    {
        foreach (var id in ((Partition)context).Mapped)
        {
            var owner = context.ControlOf(id).Owner;
            if (context.Affiliation.Of(owner, observer) == Stance.Friendly)
                yield return id;
        }
    }
}
