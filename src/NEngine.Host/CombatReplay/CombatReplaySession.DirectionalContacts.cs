using NEngine.Rules.Eve.Combat;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

public sealed partial class CombatReplaySession
{
    /// <summary>
    /// Filters positioned contacts from the owner's published observation at the specified current tick.
    /// Returns their existing IDs in observation order, excluding the observer itself.
    /// </summary>
    /// <param name="owner">The admitted observation owner.</param>
    /// <param name="tick">The tick of the currently published observation.</param>
    /// <param name="observerId">An owned ship in that observation.</param>
    /// <param name="direction">A finite nonzero direction in world coordinates. Magnitude is ignored.</param>
    /// <param name="rangeMetres">Finite nonnegative range in metres, inclusive.</param>
    /// <param name="coneDegrees">Full cone angle in degrees from 0 to 360, inclusive of its edge.</param>
    /// <exception cref="ScenarioFault">The observation is unavailable or the request is invalid.</exception>
    public IReadOnlyList<string> DirectionalContacts(string owner, int tick, string observerId,
        Vec3 direction, double rangeMetres, double coneDegrees)
    {
        lock (gate)
        {
            RequireOpen();
            if (!input.Teams.Any(team => team.Id == owner))
                throw new ScenarioFault("INVALID_INPUT", "owner");
            var observation = scripts.Observation(owner);
            if (tick != observation.Time)
                throw new ScenarioFault("INVALID_INPUT", "tick");
            var contacts = observation.Ships;
            if (!contacts.Any(contact => (string)contact["id"]! == observerId
                && (string)contact["owner"]! == owner && (string)contact["kind"]! == "ship"))
                throw new ScenarioFault("INVALID_INPUT", "observerId");

            if (!double.IsFinite(direction.X) || !double.IsFinite(direction.Y) || !double.IsFinite(direction.Z)
                || direction == Vec3.Zero)
                throw new ScenarioFault("INVALID_INPUT", "direction");
            if (!double.IsFinite(rangeMetres) || rangeMetres < 0)
                throw new ScenarioFault("INVALID_INPUT", "rangeMetres");
            if (!double.IsFinite(coneDegrees) || coneDegrees is < 0 or > 360)
                throw new ScenarioFault("INVALID_INPUT", "coneDegrees");
            var cone = new ContactCone(direction.X, direction.Y, direction.Z, rangeMetres, coneDegrees);
            // The frame and the owner observations are committed together under the publication lock.
            var entities = frames[^1].Entities.ToDictionary(entity => entity.Id, StringComparer.Ordinal);
            var origin = Position(entities[observerId]);
            var result = new List<string>();
            foreach (var contact in contacts)
            {
                var id = (string)contact["id"]!;
                if (id == observerId) continue;
                var offset = Position(entities[id]) - origin;
                if (cone.Contains(offset.X, offset.Y, offset.Z))
                    result.Add(id);
            }
            return result.AsReadOnly();
        }
    }

    private static Vec3 Position(ReplayEntity entity) => new(entity.Pos[0], entity.Pos[1], entity.Pos[2]);
}
