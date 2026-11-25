using System.Text.Json.Nodes;
using NEngine.Host.Fitting;

namespace NEngine.Mcp;

internal static partial class McpToolCatalog
{
    private static readonly JsonObject[] tools =
    [
        Tool("fit.evaluate", "Evaluate a fit with fit-eval-v1.", FitSchema()),
        Tool("fit.explainAttribute", "Canonical initial replay for one fitted attribute; NOT runtime history.",
            AttributeExplanationSchema()),
        Tool("fit.turretApplication", "Selected projectile initial-cycle mean before resistances; not runtime DPS.",
            TurretApplicationSchema()),
        Tool("fit.capacitorUsage", "Initial-cycle own activation consumption; NOT net balance or stability.",
            Required(["schemaVersion", "fit"],
                ("schemaVersion", new JsonObject { ["const"] = "capacitor-usage-v1" }), ("fit", FitSchema()))),
        Tool("fit.capacitorAverage", "Constant own-load equilibrium; NOT discrete stability or depletion time.",
            Required(["schemaVersion", "fit"],
                ("schemaVersion", new JsonObject { ["const"] = "capacitor-average-v1" }), ("fit", FitSchema()))),
        Tool("fit.capacitorDiscrete", "Own-load six-hour v1/v2; v2 samples. NOT perpetual or combat stability.",
            Required(["schemaVersion", "fit"],
                ("schemaVersion", Enum("capacitor-discrete-v1", "capacitor-discrete-v2")), ("fit", FitSchema()))),
        Tool("fit.missileApplication", "V1 light missiles; opt-in V2 adds rockets. Assumed impact, NOT whole-fit DPS.",
            Required(["schemaVersion", "fit", "modulePath", "target"],
                ("schemaVersion", Enum("missile-application-v1", "missile-application-v2")), ("fit", FitSchema()),
                ("modulePath", new JsonObject { ["type"] = "string", ["pattern"] = "^(high|med|low|rig|sub):[0-9]+$" }),
                ("target", Required(["signatureRadiusMeters", "speedMetersPerSecond"],
                    ("signatureRadiusMeters", new JsonObject { ["type"] = "number", ["exclusiveMinimum"] = 0 }),
                    ("speedMetersPerSecond", new JsonObject { ["type"] = "number", ["minimum"] = 0 }))))),
        Tool("catalog.search", "Search published types by name, group, or category.", Shape(
            ("query", String()), ("prefix", Boolean()), ("groupId", CatalogFilterId()),
            ("categoryId", CatalogFilterId()), ("publishedOnly", Boolean()), ("offset", Integer()),
            ("limit", Integer(1, 500)))),
        Tool("catalog.type", "Read static type details by type ID.",
            Required(["typeId"], ("typeId", Integer()))),
        Tool("catalog.attribute", "Read raw official attribute metadata; not fitted values or mutation preferences.",
            Required(["schemaVersion", "attributeId"],
                ("schemaVersion", new JsonObject { ["const"] = "attribute-info-v1" }),
                ("attributeId", Integer(0, int.MaxValue)))),
        Tool("catalog.variations", "Read official direct parent/children and meta groups, not fitting compatibility. "
            + "publishedOnly defaults true and filters children only.",
            Required(["schemaVersion", "typeId"],
                ("schemaVersion", new JsonObject { ["const"] = "type-variations-v1" }),
                ("typeId", Integer(0, int.MaxValue)),
                ("publishedOnly", new JsonObject { ["type"] = "boolean", ["default"] = true }))),
        Tool("catalog.effects", "Read imported static Dogma declarations; not executed effects or game support.",
            Required(["schemaVersion", "typeId"],
                ("schemaVersion", new JsonObject { ["const"] = "type-effects-v1" }),
                ("typeId", Integer(0, int.MaxValue)))),
        Tool("catalog.description", "Read verbatim official localized EVE markup; not trusted HTML or fitting rules.",
            Required(["schemaVersion", "typeId"],
                ("schemaVersion", new JsonObject { ["const"] = "type-description-v1" }),
                ("typeId", Integer(0, int.MaxValue)))),
        Tool("catalog.traits", "Read official bonus display declarations; not trusted HTML or executed game bonuses.",
            Required(["schemaVersion", "typeId"],
                ("schemaVersion", new JsonObject { ["const"] = "type-traits-v1" }),
                ("typeId", Integer(0, int.MaxValue)))),
        Tool("catalog.charges", "List compatible charges by module type.",
            Required(["moduleTypeId"], ("moduleTypeId", Integer()), ("publishedOnly", Boolean()),
                ("offset", Integer()), ("limit", Integer(1, 500)))),
        Tool("catalog.mutations", "Read explicit official mutation pairs and complete native raw-roll metadata.",
            Required(["schemaVersion", "baseTypeId"],
                ("schemaVersion", Enum("mutation-catalog-v1", "mutation-catalog-v2")),
                ("baseTypeId", Integer(0, int.MaxValue)))),
        Tool("engine.info", "Read engine and static-data identity.", Shape()),
        Tool("catalog.marketGroups", "Read the complete official market graph, not GUI canonical paths.",
            Required(["schemaVersion"], ("schemaVersion", MarketVersion()))),
        Tool("catalog.marketMembership", "Read explicit SDE membership, no-market and unknown-type status.",
            MarketMembershipSchema()),
        Tool("skills.describe", "Inspect effective levels and direct SDE prerequisites; SP is not derived.",
            CharacterDescribeSchema()),
        Tool("skills.admitSnapshot", "Admit a caller-reported complete snapshot into a default-zero SkillProfile.",
            CharacterSnapshotSchema()),
        Tool("skills.projectPoints", "Project sourced minimum SP for explicit local levels; not account progress.",
            SkillPointsSchema()),
        Tool("skills.adjustPrerequisites", "Explicit raise-only adjustment of selected roots; never saves a profile.",
            SkillAdjustmentSchema()),
        Tool("scenario.open", "Admit and open a combat scenario.", ScenarioOpenSchema()),
        Tool("scenario.step", "Advance a scenario by up to the requested ticks.", Required(
            ["sessionId", "opId", "expectedRevision"], ("sessionId", String()), ("opId", Uuid()),
            ("expectedRevision", Integer(0, long.MaxValue)), ("ticks", Integer(1, 3600)),
            ("budgetMs", Integer(1, int.MaxValue)))),
        Tool("scenario.apply", "Queue a manual command or submit a script bundle.", ScenarioApplySchema()),
        Tool("scenario.observe", "Read an owner observation and committed Memory.", Required(
            ["sessionId", "owner"], ("sessionId", String()), ("owner", String()))),
        Tool("scenario.directionalContacts", "Read matching contact IDs in current owner observation order.",
            DirectionalContactsSchema(), readOnly: true),
        Tool("scenario.frames", "Read completed frames and records for a tick range.", Required(
            ["sessionId", "fromTick", "toTick"], ("sessionId", String()),
            ("fromTick", Integer(0, int.MaxValue)), ("toTick", Integer(0, int.MaxValue)))),
        Tool("scenario.cancel", "Request an active step to stop at a tick boundary.", SessionSchema()),
        Tool("scenario.export", "Export a combat replay to a path.", Required(
            ["sessionId", "path"], ("sessionId", String()), ("path", new JsonObject
            {
                ["type"] = "string",
                // Use the Host's .NET whitespace set so validators agree across regex dialects.
                ["pattern"] = @"[^\u0009-\u000D\u0020\u0085\u00A0\u1680\u2000-\u200A\u2028\u2029\u202F\u205F\u3000]",
            }))),
        Tool("scenario.close", "Close a scenario and release its resources.", SessionSchema()),
    ];

    internal static JsonArray List()
    {
        var result = new JsonArray();
        foreach (var tool in tools) result.Add(tool.DeepClone());
        return result;
    }

    private static JsonObject TurretApplicationSchema()
    {
        var signature = Number(); signature["exclusiveMinimum"] = 0;
        var range = Number(); range["minimum"] = 0;
        var angular = Number(); angular["minimum"] = 0;
        var target = Required(["signatureRadiusMeters", "rangeMeters", "angularSpeedRadPerSecond"],
            ("signatureRadiusMeters", signature), ("rangeMeters", range), ("angularSpeedRadPerSecond", angular));
        target["description"] = "Target measurements must be finite double-precision numbers.";
        var path = String(); path["pattern"] = "^(high|med|low|rig|sub):(0|[1-9][0-9]*)$";
        return Required(["schemaVersion", "fit", "modulePath", "target"],
            ("schemaVersion", new JsonObject { ["const"] = "turret-application-v1" }),
            ("fit", FitSchema()), ("modulePath", path), ("target", target));
    }

    internal static bool Contains(string name)
        => tools.Any(tool => tool["name"]!.GetValue<string>() == name);

    private static JsonObject AttributeExplanationSchema()
    {
        var target = String();
        target["pattern"] = AttributeExplanation.TargetPattern;
        target["description"] = "Canonical nonnegative Int32 index/attribute IDs; unavailable is not numeric zero.";
        return Required(["schemaVersion", "fit", "target"],
            ("schemaVersion", new JsonObject { ["const"] = "fit-explain-v1" }),
            ("fit", FitSchema()), ("target", target));
    }

    private static JsonObject CharacterDescribeSchema()
    {
        var profile = ProfileSchema();
        profile["properties"]!["levels"]!["propertyNames"] = new JsonObject { ["pattern"] = "^(0|[1-9][0-9]*)$" };
        var ids = Array(Integer(1, int.MaxValue)); ids["uniqueItems"] = true;
        return Required(["schemaVersion", "typeIds", "profile"],
            ("schemaVersion", CharacterVersion()), ("typeIds", ids), ("profile", profile));
    }

    private static JsonObject CharacterSnapshotSchema()
    {
        const long safe = 9_007_199_254_740_991;
        var character = Required(["characterId"], ("characterId", Integer(1, safe)),
            ("name", Nullable(new JsonObject { ["type"] = "string", ["pattern"] = @"\S" })));
        var provenance = Required(["source", "observedAt"], ("source", Enum("esi", "file", "external")),
            ("observedAt", new JsonObject { ["type"] = "string", ["format"] = "date-time",
                ["pattern"] = @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})$" }));
        var skill = Required(["typeId", "trainedLevel", "effectiveLevel"], ("typeId", Integer(1, int.MaxValue)),
            ("trainedLevel", Integer(0, 5)), ("effectiveLevel", Integer(0, 5)),
            ("skillPoints", Nullable(Integer(0, safe))));
        return Required(["schemaVersion", "character", "provenance", "complete", "skills"],
            ("schemaVersion", CharacterVersion()), ("character", character), ("provenance", provenance),
            ("complete", new JsonObject { ["const"] = true }), ("skills", Array(skill)));
    }

    private static JsonObject CharacterVersion() => new() { ["const"] = "character-skills-v1" };

    private static JsonObject MarketVersion() => new() { ["const"] = "market-taxonomy-v1" };

    private static JsonObject MarketMembershipSchema()
    {
        var ids = Array(Integer(0, int.MaxValue));
        ids["maxItems"] = 500; ids["uniqueItems"] = true;
        return Required(["schemaVersion", "typeIds"], ("schemaVersion", MarketVersion()), ("typeIds", ids));
    }

    private static JsonObject SkillPointsSchema()
    {
        var row = Required(["typeId", "level"], ("typeId", Integer(1, int.MaxValue)), ("level", Integer(0, 5)),
            ("reportedSkillPoints", Nullable(Integer(0, 9_007_199_254_740_991))));
        var skills = Array(row); skills["maxItems"] = 2000;
        var version = new JsonObject { ["const"] = "skill-points-v1" };
        return Required(["schemaVersion", "skills"], ("schemaVersion", version),
            ("skills", skills));
    }

    private static JsonObject ProfileSchema() => Required(["defaultLevel", "levels"],
        ("defaultLevel", Integer(0, 5)),
        ("levels", new JsonObject { ["type"] = "object", ["additionalProperties"] = Integer(0, 5) }));

    private static JsonObject SkillAdjustmentSchema()
    {
        var profile = ProfileSchema();
        profile["properties"]!["levels"]!["propertyNames"] = new JsonObject { ["pattern"] = "^[1-9][0-9]*$" };
        var ids = Array(Integer(1, int.MaxValue)); ids["uniqueItems"] = true; ids["maxItems"] = 2000;
        return Required(["schemaVersion", "dataBuild", "dataSourceSha256", "typeIds", "profile"],
            ("schemaVersion", new JsonObject { ["const"] = "skill-prerequisites-v1" }),
            ("dataBuild", Integer(0, int.MaxValue)),
            ("dataSourceSha256", new JsonObject { ["type"] = "string", ["pattern"] = "^[0-9a-f]{64}$" }),
            ("typeIds", ids), ("profile", profile));
    }

    private static JsonObject ScenarioOpenSchema()
    {
        var team = Required(["id", "name", "color"], ("id", String()), ("name", String()),
            ("color", String()));
        var ship = Required(["id", "team", "name", "fit"], ("id", String()), ("team", String()),
            ("name", String()), ("fit", FitSchema()));
        var command = Required(["tick", "owner", "command"], ("tick", Integer()),
            ("owner", String()), ("command", AuthoredCommandSchema()));
        var scripts = new JsonObject
        {
            ["type"] = "object",
            ["maxProperties"] = 10,
            ["description"] = "Each script owner key must match a team ID in teams.",
            ["additionalProperties"] = BundleSchema(),
        };
        var initialQuantity = Integer(0, 100_000_000);
        initialQuantity["description"] = "Starting ammunition is limited by fitted cargo capacity for the charge type.";
        var stations = Array(Required(["id", "serviceDurationUs"], ("id", String()),
            ("serviceDurationUs", Integer(1, 3_600_000_000)), ("chargeTypeId", Integer(0, int.MaxValue)),
            ("initialQuantity", initialQuantity)));
        stations["maxItems"] = 1;
        var seed = Integer(0);
        seed["maximum"] = (decimal)ulong.MaxValue;
        return Required(["seed", "durationSeconds", "teams", "ships"],
            ("seed", seed), ("durationSeconds", Integer(1, 3600)),
            ("ruleSetId", Nullable(String())), ("allowOfflineUnsupported", Boolean()),
            ("teams", Array(team)), ("ships", Array(ship)), ("commands", Nullable(Array(command))),
            ("scripts", Nullable(scripts)), ("setup", Nullable(String())), ("stations", Nullable(stations)),
            ("grids", ScenarioGridsSchema()));
    }

    private static JsonObject WorldPointSchema()
        => Required(["x", "y", "z"], ("x", Number()), ("y", Number()), ("z", Number()));

    private static JsonObject ScenarioGridsSchema()
    {
        var id = String();
        id["minLength"] = 1;
        var grid = Required(["id", "min", "max"], ("id", id), ("min", WorldPointSchema()), ("max", WorldPointSchema()));
        var grids = Nullable(Array(grid));
        grids["description"] = "Non-overlapping grids with unique IDs and half-open bounds in metres. "
            + "On each axis, coordinates are finite and min is inclusive and less than the exclusive max. "
            + "Omit or use null for one shared grid. An empty array defines no grids.";
        return grids;
    }

    private static JsonObject ScenarioApplySchema()
    {
        var command = ReplayCommandSchema();
        command["properties"]!["ship"]!["minLength"] = 1;
        command["properties"]!["action"]!["minLength"] = 1;
        var result = Required(["sessionId", "opId", "expectedRevision", "owner"],
            ("sessionId", String()), ("opId", Uuid()), ("expectedRevision", Integer(0, long.MaxValue)),
            ("owner", String()), ("commands", Nullable(Array(command))),
            ("source", Nullable(BundleSchema())));
        result["properties"]!["owner"]!["minLength"] = 1;
        result["description"] = "Supply exactly one non-null payload. Omit the other payload or set it to null.";
        result["oneOf"] = new JsonArray(
            new JsonObject
            {
                ["required"] = Strings("commands"),
                ["properties"] = new JsonObject { ["commands"] = new JsonObject { ["type"] = "array" } },
            },
            new JsonObject
            {
                ["required"] = Strings("source"),
                ["properties"] = new JsonObject { ["source"] = new JsonObject { ["type"] = "object" } },
            });
        return result;
    }

    private static JsonObject DirectionalContactsSchema()
    {
        var tick = Integer(0, int.MaxValue);
        tick["description"] = "Current published observation tick.";
        var observer = String();
        observer["description"] = "Owned ship ID in the observation.";
        var direction = Required(["x", "y", "z"],
            ("x", Number()), ("y", Number()), ("z", Number()));
        direction["description"] = "Finite nonzero world-coordinate vector. Magnitude is ignored.";
        var range = Number();
        range["minimum"] = 0;
        range["description"] = "Finite maximum range in metres, inclusive.";
        var cone = Number();
        cone["minimum"] = 0;
        cone["maximum"] = 360;
        cone["description"] = "Full cone angle in degrees. The cone edge is included.";
        return Required(["sessionId", "owner", "tick", "observerId", "direction", "rangeMetres", "coneDegrees"],
            ("sessionId", String()), ("owner", String()), ("tick", tick), ("observerId", observer),
            ("direction", direction), ("rangeMetres", range), ("coneDegrees", cone));
    }

    private static JsonObject FitSchema()
    {
        var module = Required(["rack", "index", "typeId", "state"],
            ("rack", Enum("low", "med", "high", "rig", "sub")), ("index", Integer()),
            ("typeId", Integer(1)), ("state", Enum("offline", "online", "active", "overload")),
            ("chargeTypeId", IntegerOrNull()), ("mutation", Nullable(MutationSchema())));
        var drone = Required(["index", "typeId", "count"], ("index", Integer()),
            ("typeId", Integer(1)), ("count", Integer()), ("active", Integer()),
            ("mutation", Nullable(MutationSchema())));
        var cargoItem = Required(["typeId", "quantity"], ("typeId", Integer(1)), ("quantity", Integer(1)));
        return Required(["schemaVersion", "hullTypeId", "modules", "drones", "implants", "boosters", "skills"],
            ("schemaVersion", new JsonObject { ["const"] = "fit-eval-v1" }), ("hullTypeId", Integer(1)),
            ("modules", Array(module)), ("drones", Array(drone)), ("implants", Array(Integer(1))),
            ("boosters", Array(Integer(1))), ("skills", ProfileSchema()), ("cargo", Nullable(Array(cargoItem))),
            ("includeStatInfo", Boolean()));
    }

    private static JsonObject MutationSchema()
    {
        var roll = Required(["attributeId", "value"], ("attributeId", Integer(0, int.MaxValue)),
            ("value", Number()));
        var result = Required(["baseTypeId", "mutaplasmidTypeId", "rolls"],
            ("baseTypeId", Integer(1, int.MaxValue)), ("mutaplasmidTypeId", Integer(1, int.MaxValue)),
            ("rolls", Array(roll)));
        result["description"] = "Complete native absolute rolls; item typeId must equal the SDE result type. "
            + "Duplicate attributes, missing/extra, non-finite/out-of-range rolls rejected; no defaults/clamping. "
            + "Requires upgraded Host/schema/DTO; mapped result types require this object, even offline/in bay. "
            + "Null or omitted is accepted only for types outside SDE mutation result mappings (MUTATION_REQUIRED).";
        return result;
    }

    private static JsonObject ReplayCommandSchema()
    {
        var charge = Nullable(Integer(1, int.MaxValue));
        charge["description"] = "Required for action=reload: CURRENT admitted charge type only. "
            + "No charge switching, injector/drone/group reload or new family admission. "
            + "Rules retains cycle/reload/full-magazine/reserve eligibility and inventory ownership.";
        return Required(["ship", "action"],
            ("ship", String()), ("action", String()), ("module", Nullable(String())),
            ("target", Nullable(String())), ("timeUs", Nullable(Integer())),
            ("range", Nullable(Number())), ("quantity", Nullable(Integer(1, 100_000_000))),
            ("enabled", Nullable(Boolean())), ("chargeTypeId", charge));
    }

    private static JsonObject BundleSchema()
        => new()
        {
            ["type"] = "object", ["required"] = Strings("main.js"), ["additionalProperties"] = String(),
            ["propertyNames"] = new JsonObject
            {
                ["description"] = "Use slash-separated paths with no backslashes or empty, '.' or '..' segments.",
                // Match the actual end so a final newline stays part of its segment.
                ["not"] = new JsonObject { ["pattern"] = """\\|(?:^|/)\.{0,2}(?:/|(?![\s\S]))""" },
            },
        };

    private static JsonObject SessionSchema() => Required(["sessionId"], ("sessionId", String()));

    private static JsonObject Shape(params (string Name, JsonNode Value)[] fields)
        => CreateShape([], fields);

    private static JsonObject Required(string[] required, params (string Name, JsonNode Value)[] fields)
        => CreateShape(required, fields);

    private static JsonObject CreateShape(string[] required, (string Name, JsonNode Value)[] fields)
    {
        var properties = new JsonObject();
        foreach (var (name, value) in fields) properties[name] = value;
        var result = new JsonObject
            { ["type"] = "object", ["properties"] = properties, ["additionalProperties"] = false };
        if (required.Length > 0) result["required"] = Strings(required);
        return result;
    }

    private static JsonObject Tool(string name, string description, JsonObject schema, bool readOnly = false)
    {
        var tool = new JsonObject { ["name"] = name, ["description"] = description, ["inputSchema"] = schema };
        if (readOnly)
            tool["annotations"] = new JsonObject { ["readOnlyHint"] = true };
        return tool;
    }

    private static JsonObject String() => new() { ["type"] = "string" };
    private static JsonObject Uuid() => new() { ["type"] = "string", ["format"] = "uuid" };
    private static JsonObject Boolean() => new() { ["type"] = "boolean" };

    private static JsonObject Integer(long? minimum = null, long? maximum = null)
    {
        var result = new JsonObject { ["type"] = "integer" };
        if (minimum.HasValue) result["minimum"] = minimum.Value;
        if (maximum.HasValue) result["maximum"] = maximum.Value;
        return result;
    }

    private static JsonObject Number() => new() { ["type"] = "number" };

    private static JsonObject Enum(params string[] values)
        => new() { ["type"] = "string", ["enum"] = Strings(values) };

    private static JsonArray Strings(params string[] values)
    {
        var result = new JsonArray();
        foreach (var value in values) result.Add(value);
        return result;
    }

    private static JsonObject Nullable(JsonObject value) => new()
        { ["oneOf"] = new JsonArray(value, new JsonObject { ["type"] = "null" }) };

    private static JsonObject IntegerOrNull() => Nullable(Integer(1));
    private static JsonObject CatalogFilterId()
    {
        var result = Nullable(Integer(int.MinValue, int.MaxValue));
        result["description"] = "Int32 equality filter; null omits this dimension. Unmatched IDs yield an empty page.";
        return result;
    }
    private static JsonObject Array(JsonObject value) => new() { ["type"] = "array", ["items"] = value };
}
