namespace NEngine.Core.Fitting;

/// <summary>Pure transactions: neither previews nor failed operations mutate their input.</summary>
public static class FittingEditor
{
    public static EditSession Create(FittingCatalog catalog, FitBlueprint initial, bool saved = false)
    {
        var compiler = new FittingCompiler(catalog);
        RequireLegal(compiler.Analyze(initial));
        return new() { Catalog = Wire.Clone(catalog), CatalogHash = compiler.CatalogHash,
            Initial = Wire.Clone(initial), Working = Wire.Clone(initial), Saved = saved ? Wire.Clone(initial) : null };
    }

    public static FittingAnalysis Inspect(EditSession session) => Validate(session).Analyze(session.Working);

    public static EditPreview Preview(EditSession session, long expectedRevision, List<EditCommand> commands)
    {
        var compiler = Validate(session);
        CheckRevision(session, expectedRevision);
        var candidate = Change(Wire.Clone(session.Working), commands);
        var before = compiler.Analyze(session.Working);
        var after = compiler.Analyze(candidate);
        return new(session.Revision, Wire.Hash(candidate), candidate, after,
            after.Resources.Select(r => { var b = before.Resources.Single(x => x.Id == r.Id);
                return new ResourceDelta(r.Id, r.Unit, b.Used, r.Used, b.Capacity, r.Capacity); }).ToArray());
    }

    public static SessionTransition Execute(EditSession input, long expectedRevision, string requestId,
        string operation, List<EditCommand>? commands = null)
    {
        var compiler = Validate(input);
        var transition = RevisionKernel.Execute<EditSession,FitBlueprint,EditCommand>(input, expectedRevision, requestId,
            operation, commands, Change, fit => RequireLegal(compiler.Analyze(fit)));
        return new(transition.Session, Result(transition.Session, transition.Receipt, transition.Replayed, compiler));
    }

    private static EditResult Result(EditSession session, EditReceipt receipt, bool replay, FittingCompiler compiler)
        => new(session.Revision, receipt.AppliedRevision, receipt.AppliedBlueprintHash, replay, session.Dirty,
            session.Status, Wire.Clone(session.Working), compiler.Analyze(session.Working));
    private static FittingCompiler Validate(EditSession session)
    {
        if (session.SchemaVersion != 1 || session.Revision < 0 || session.Status is not ("open" or "discarded"))
            throw new EngineException("SESSION_SCHEMA", "Invalid edit session.");
        var compiler = new FittingCompiler(session.Catalog);
        if (compiler.CatalogHash != session.CatalogHash) throw new EngineException("CATALOG_HASH", "Catalog snapshot changed.");
        RequireLegal(compiler.Analyze(session.Working));
        return compiler;
    }
    private static void CheckRevision(EditSession session, long expected) => RevisionKernel.CheckRevision(session, expected);
    private static void RequireLegal(FittingAnalysis analysis)
    {
        if (!analysis.InstallationValid) throw new EngineException("INSTALLATION_REJECTED", string.Join("; ", analysis.Errors.Select(e => e.Message)));
    }
    private static FitBlueprint Change(FitBlueprint fit, List<EditCommand> commands)
    {
        if (commands.Count is < 1 or > 128) throw new EngineException("EDIT_SIZE", "Use 1..128 commands.");
        foreach (var c in commands)
        {
            string[] allowed = c.Kind switch {
                "install" => ["item"], "replace" => ["instanceId", "item"], "remove" => ["instanceId"],
                "setMutations" => ["instanceId", "mutations"], "setOnline" => ["instanceId", "online"],
                "setSkills" => ["skills"], "setShip" => ["shipTypeId"], "setName" => ["name"], "setTags" => ["tags"], "setMode" => ["modeId"],
                _ => throw new EngineException("EDIT_COMMAND", c.Kind) };
            var supplied = new Dictionary<string, object?> { ["item"] = c.Item, ["instanceId"] = c.InstanceId,
                ["mutations"] = c.Mutations, ["online"] = c.Online, ["skills"] = c.Skills,
                ["shipTypeId"] = c.ShipTypeId, ["name"] = c.Name, ["tags"] = c.Tags, ["modeId"] = c.ModeId };
            if (supplied.Any(p => p.Value is not null && !allowed.Contains(p.Key)))
                throw new EngineException("EDIT_ARGUMENTS", "Unexpected field for " + c.Kind);
            int Index() { var i = fit.Items.FindIndex(x => x.Id == c.InstanceId);
                return i >= 0 ? i : throw new EngineException("INSTANCE_NOT_FOUND", c.InstanceId ?? "Missing identity."); }
            T Need<T>(T? value) where T : class => value ?? throw new EngineException("EDIT_ARGUMENTS", c.Kind);
            switch (c.Kind)
            {
                case "install": fit.Items.Add(Wire.Clone(Need(c.Item))); break;
                case "replace": fit.Items[Index()] = Wire.Clone(Need(c.Item)); break;
                case "remove": fit.Items.RemoveAt(Index()); break;
                case "setMutations": { var i = Index(); fit.Items[i] = fit.Items[i] with { Mutations = Wire.Clone(Need(c.Mutations)) }; break; }
                case "setOnline": { var i = Index(); fit.Items[i] = fit.Items[i] with { Online = c.Online ?? throw new EngineException("EDIT_ARGUMENTS", c.Kind) }; break; }
                case "setSkills": fit = fit with { Skills = Wire.Clone(Need(c.Skills)) }; break;
                case "setShip": fit = fit with { ShipTypeId = Need(c.ShipTypeId) }; break;
                case "setMode": fit = fit with { ModeId = c.ModeId }; break;
                case "setName": fit = fit with { Name = Need(c.Name) }; break;
                case "setTags": fit = fit with { Tags = Wire.Clone(Need(c.Tags)) }; break;
                default: throw new EngineException("EDIT_COMMAND", c.Kind);
            }
        }
        return fit;
    }
}
