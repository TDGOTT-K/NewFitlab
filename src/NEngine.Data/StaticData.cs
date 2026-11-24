using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace NEngine.Data;

/// <summary>Read-only SDE tables. Load once per process and share; every lookup is allocation-free
/// except the name index, which is built on first use.</summary>
public sealed partial class StaticData
{
    private readonly StaticTables t;
    private readonly int[] typeIndex, attributeIndex, effectIndex;
    private readonly int[] boosterEffectIndex;
    private readonly Dictionary<int, int> groupIndex = [], mutaIndex = [];
    private readonly HashSet<int> mutationResultTypes = [];
    private readonly Dictionary<(int MutaplasmidTypeId, int AttributeId), bool> mutaPreferences = [];
    private Dictionary<string, int>? typeByName;

    private StaticData(StaticTables tables)
    {
        t = tables;
        typeIndex = Dense(t.Types, r => r.TypeId);
        attributeIndex = Dense(t.Attributes, r => r.AttributeId);
        effectIndex = Dense(t.Effects, r => r.EffectId);
        boosterEffectIndex = Dense(t.BoosterEffects, r => r.EffectId);
        for (var i = 0; i < t.Groups.Length; i++) groupIndex.Add(t.Groups[i].GroupId, i);
        for (var i = 0; i < t.Mutaplasmids.Length; i++) mutaIndex.Add(t.Mutaplasmids[i].TypeId, i);
        foreach (var mapping in t.MutaMappings) mutationResultTypes.Add(mapping.ResultTypeId);
        foreach (var preference in t.MutaPreferences)
            mutaPreferences.Add((preference.MutaplasmidTypeId, preference.AttributeId), preference.HighIsGood);
    }

    /// <summary>The environment variable that overrides the static data file location.</summary>
    public const string PathVariable = "NENGINE_STATIC";

    public int Build => t.Build;
    public string SourceSha256 => t.SourceSha256;
    public ReadOnlySpan<TypeRow> Types => t.Types;
    public ReadOnlySpan<GroupRow> Groups => t.Groups;
    public ReadOnlySpan<EffectDef> Effects => t.Effects;
    public ReadOnlySpan<AttributeDef> Attributes => t.Attributes;

    public static StaticData Load(string path) => Load(path, "explicit path", Environment.CurrentDirectory);

    private static StaticData Load(string path, string source, string repositoryRoot)
    {
        path = Path.GetFullPath(path);
        var entryPoint = Path.Combine(Path.GetFullPath(repositoryRoot), "ne.ps1").Replace("'", "''");
        var recovery = $"Re-run import: $env:{PathVariable}=$null; & '{entryPoint}' data";
        var context = $"Static data file '{path}' (source: {source}). {recovery}";
        if (!File.Exists(path)) throw new FileNotFoundException(context, path);
        try
        {
            return new(StaticFormat.Read(File.ReadAllBytes(path)));
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException($"{error.Message} {context}", error);
        }
    }

    /// <summary>Loads from <see cref="PathVariable"/>, or from <c>.cache/static/current.bin</c>
    /// under the given root.</summary>
    public static StaticData LoadDefault(string repositoryRoot)
    {
        var configured = Environment.GetEnvironmentVariable(PathVariable);
        var path = configured ?? Path.Combine(repositoryRoot, ".cache", "static", "current.bin");
        return Load(path, configured is null ? "repo default" : PathVariable, repositoryRoot);
    }

    internal static StaticData FromTables(StaticTables tables) => new(tables);

    public bool TryGetType(int typeId, out TypeRow row) => TryGet(t.Types, typeIndex, typeId, out row);
    public ref readonly TypeRow Type(int typeId) => ref t.Types[Require(typeIndex, typeId, "type")];

    public ReadOnlySpan<TypeAttribute> TypeAttributes(in TypeRow type)
        => t.TypeAttributes.AsSpan(type.AttributeStart, type.AttributeCount);
    public ReadOnlySpan<TypeEffect> TypeEffects(in TypeRow type)
        => t.TypeEffects.AsSpan(type.EffectStart, type.EffectCount);
    public ReadOnlySpan<SkillRequirement> RequiredSkills(in TypeRow type)
        => t.Skills.AsSpan(type.SkillStart, type.SkillCount);

    /// <summary>The type's own value for an attribute, if it declares one. Lists are sorted by attribute id.</summary>
    public bool TryGetTypeAttribute(in TypeRow type, int attributeId, out double value)
    {
        var list = TypeAttributes(type);
        int lo = 0, hi = list.Length - 1;
        while (lo <= hi)
        {
            var mid = (lo + hi) >>> 1;
            var id = list[mid].AttributeId;
            if (id == attributeId) { value = list[mid].Value; return true; }
            if (id < attributeId) lo = mid + 1; else hi = mid - 1;
        }
        value = 0;
        return false;
    }

    public bool TryGetGroup(int groupId, out GroupRow row)
    {
        var found = groupIndex.TryGetValue(groupId, out var i);
        row = found ? t.Groups[i] : default;
        return found;
    }

    public bool TryGetAttribute(int attributeId, out AttributeDef row)
        => TryGet(t.Attributes, attributeIndex, attributeId, out row);
    public ref readonly AttributeDef Attribute(int attributeId)
        => ref t.Attributes[Require(attributeIndex, attributeId, "attribute")];

    public bool TryGetEffect(int effectId, out EffectDef row) => TryGet(t.Effects, effectIndex, effectId, out row);
    public ref readonly EffectDef Effect(int effectId) => ref t.Effects[Require(effectIndex, effectId, "effect")];
    public bool TryGetBoosterEffect(int effectId, out BoosterEffectDeclaration row)
        => TryGet(t.BoosterEffects, boosterEffectIndex, effectId, out row);
    public ReadOnlySpan<Modifier> Modifiers(in EffectDef effect)
        => t.Modifiers.AsSpan(effect.ModifierStart, effect.ModifierCount);

    public bool TryGetMutaplasmid(int typeId, out MutaplasmidRow row)
    {
        var found = mutaIndex.TryGetValue(typeId, out var i);
        row = found ? t.Mutaplasmids[i] : default;
        return found;
    }
    public ReadOnlySpan<MutaRange> MutaRanges(in MutaplasmidRow row)
        => t.MutaRanges.AsSpan(row.RangeStart, row.RangeCount);
    public ReadOnlySpan<MutaMapping> MutaMappings(in MutaplasmidRow row)
        => t.MutaMappings.AsSpan(row.MapStart, row.MapCount);

    /// <summary>Explicit source override only. Null means absent; AttributeDef is never substituted.</summary>
    public bool? MutaHighIsGoodOverride(int mutaplasmidTypeId, int attributeId)
        => mutaPreferences.TryGetValue((mutaplasmidTypeId, attributeId), out var value) ? value : null;

    /// <summary>Explicit dynamicItemAttributes mapping result; never inferred from names or categories.</summary>
    public bool IsMutationResultType(int typeId) => mutationResultTypes.Contains(typeId);

    public string Name(int start, int length) => Encoding.UTF8.GetString(t.Names, start, length);
    public string Name(in TypeRow type) => Name(type.NameStart, type.NameLength);
    public string Name(in AttributeDef attribute) => Name(attribute.NameStart, attribute.NameLength);
    public string Name(in EffectDef effect) => Name(effect.NameStart, effect.NameLength);

    /// <summary>English type name to id, case-insensitive. On duplicate names a published type wins,
    /// then the lower id.</summary>
    public bool TryFindType(string name, out int typeId)
    {
        typeByName ??= BuildNameIndex();
        return typeByName.TryGetValue(name.Trim(), out typeId);
    }

    private Dictionary<string, int> BuildNameIndex()
    {
        var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var type in t.Types)
        {
            var name = Name(type);
            if (!index.TryGetValue(name, out var existing) || (type.Published && !Type(existing).Published))
                index[name] = type.TypeId;
        }
        return index;
    }

    private static int[] Dense<T>(T[] rows, Func<T, int> id)
    {
        var max = -1;
        foreach (var row in rows) max = Math.Max(max, id(row));
        var index = new int[max + 1];
        Array.Fill(index, -1);
        for (var i = 0; i < rows.Length; i++) index[id(rows[i])] = i;
        return index;
    }

    private static bool TryGet<T>(T[] rows, int[] index, int id, out T row) where T : struct
    {
        var found = (uint)id < (uint)index.Length && index[id] >= 0;
        row = found ? rows[index[id]] : default;
        return found;
    }

    private static int Require(int[] index, int id, string what)
    {
        if ((uint)id < (uint)index.Length && index[id] >= 0) return index[id];
        throw new KeyNotFoundException($"Unknown {what} id {id}.");
    }
}
