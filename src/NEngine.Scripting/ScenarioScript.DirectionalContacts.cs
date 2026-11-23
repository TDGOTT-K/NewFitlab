namespace NEngine.Scripting;

internal sealed partial class ScenarioScript
{
    private const string DirectionalContacts = """
          const inContactCone = __contactCone, finite = Number.isFinite;
          const findContact = Function.call.bind(Array.prototype.find);
          const appendContact = Function.call.bind(Array.prototype.push);
          const invalidContactArgs = ERR_INVALID_ARGS, invalidObserver = ERR_INVALID_TARGET;
          delete globalThis.__contactCone;
          const directionalContacts = (observerId, direction, rangeMetres, coneDegrees) => {
            if (typeof observerId !== 'string' || observerId.length === 0
              || direction === null || typeof direction !== 'object'
              || !finite(rangeMetres) || rangeMetres < 0
              || !finite(coneDegrees) || coneDegrees < 0 || coneDegrees > 360)
              return invalidContactArgs;
            const {x, y, z} = direction;
            if (!finite(x) || !finite(y) || !finite(z) || (x === 0 && y === 0 && z === 0))
              return invalidContactArgs;

            const contacts = observation.ships;
            const observer = findContact(contacts, contact => contact.id === observerId);
            if (!observer?.pos || observer.kind !== 'ship' || observer.owner !== observation.owner)
              return invalidObserver;

            const origin = observer.pos;
            const result = [];
            for (let i = 0; i < contacts.length; i++) {
              const {id, pos} = contacts[i];
              if (id === observerId || !pos) continue;
              if (inContactCone(x, y, z, rangeMetres, coneDegrees, pos.x-origin.x, pos.y-origin.y, pos.z-origin.z))
                appendContact(result, id);
            }
            return result;
          };
        """;
}
