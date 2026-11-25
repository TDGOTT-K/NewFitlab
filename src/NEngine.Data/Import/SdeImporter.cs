using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NEngine.Data.Import;

/// <summary>Official SDE jsonl zip to the engine's binary static file. The only JSON reader in the engine.
/// Unknown modifier shapes fail the import rather than being skipped.</summary>
public static partial class SdeImporter
{
    // Type fields the SDE keeps outside typeDogma; injected as attributes when typeDogma lacks them.
    private static readonly (string Field, int AttributeId)[] TypeFieldAttributes =
        [("mass", 4), ("capacity", 38), ("volume", 161), ("radius", 162)];

    public static void Import(string zipPath, int build, string outputPath)
    {
        var sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(zipPath)));
        using var zip = ZipFile.OpenRead(zipPath);
        var tables = Build(zip, build, sha);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        var temp = outputPath + ".tmp";
        using (var file = File.Create(temp)) StaticFormat.Write(tables, file);
        File.Move(temp, outputPath, overwrite: true);
    }

    internal static StaticTables Build(ZipArchive zip, int build, string sha)
    {
        var names = new NameBuffer();
        var localized = new List<LocalizedNameRow>();
        var categories = Rows(zip, "categories").ToDictionary(r => Id(r), r => r);
        foreach (var r in categories.Values) AddLocalized(r, "name", SdeNameKind.Category, names, localized);
        foreach (var r in Rows(zip, "dogmaUnits"))
            AddLocalized(r, "displayName", SdeNameKind.Unit, names, localized);
        var groups = new List<GroupRow>();
        var groupCategory = new Dictionary<int, int>();
        foreach (var r in Rows(zip, "groups").OrderBy(Id))
        {
            var category = r.GetProperty("categoryID").GetInt32();
            if (!categories.ContainsKey(category)) throw Bad("groups", Id(r), "unknown categoryID");
            var (start, length) = names.Add(English(r, "name"));
            groups.Add(new(Id(r), category, Bool(r, "published"), start, length));
            groupCategory.Add(Id(r), category);
            AddLocalized(r, "name", SdeNameKind.Group, names, localized);
        }

        var attributes = new List<AttributeDef>();
        var skillPairs = new SortedDictionary<int, (int Skill, int Level)>();
        foreach (var r in Rows(zip, "dogmaAttributes").OrderBy(Id))
        {
            var name = r.GetProperty("name").GetString()!;
            var (start, length) = names.Add(name);
            attributes.Add(new(Id(r), Double(r, "defaultValue"), Bool(r, "stackable"), Bool(r, "highIsGood"),
                Int(r, "unitID"), Int(r, "minAttributeID"), Int(r, "maxAttributeID"), start, length));
            RecordSkillPair(skillPairs, name, Id(r));
            AddLocalized(r, "displayName", SdeNameKind.Attribute, names, localized);
        }

        var modifiers = new List<Modifier>();
        var effects = new List<EffectDef>();
        var boosterEffects = new List<BoosterEffectDeclaration>();
        foreach (var r in Rows(zip, "dogmaEffects").OrderBy(Id))
        {
            var start = modifiers.Count;
            if (r.TryGetProperty("modifierInfo", out var info))
                foreach (var m in info.EnumerateArray()) modifiers.Add(ParseModifier(Id(r), m));
            var (nameStart, nameLength) = names.Add(r.GetProperty("name").GetString()!);
            var category = r.GetProperty("effectCategoryID").GetInt32();
            if (category is < 0 or > (int)EffectCategory.System) throw Bad("dogmaEffects", Id(r), "unknown category");
            effects.Add(new(Id(r), (EffectCategory)category,
                Bool(r, "isOffensive"), Bool(r, "isAssistance"), Int(r, "durationAttributeID"),
                Int(r, "dischargeAttributeID"), Int(r, "rangeAttributeID"), Int(r, "falloffAttributeID"),
                Int(r, "trackingSpeedAttributeID"), Int(r, "resistanceAttributeID"),
                start, modifiers.Count - start, nameStart, nameLength));
            if (r.TryGetProperty("fittingUsageChanceAttributeID", out var chance))
            {
                var label = r.TryGetProperty("displayName", out var displayName)
                    && displayName.TryGetProperty("en", out var english) ? english.GetString() ?? "" : "";
                var (labelStart, labelLength) = names.Add(label);
                boosterEffects.Add(new(Id(r), chance.GetInt32(), labelStart, labelLength));
            }
        }

        var dogma = Rows(zip, "typeDogma").ToDictionary(r => Id(r), r => r);
        var types = new List<TypeRow>();
        var typeAttributes = new List<TypeAttribute>();
        var typeEffects = new List<TypeEffect>();
        var skills = new List<SkillRequirement>();
        var typeMarkets = new List<TypeMarketRow>();
        var variations = new List<TypeVariationRow>();
        var metaGroups = MetaGroups(zip, names, localized);
        var typeIds = new HashSet<int>();
        var descriptions = new DescriptionBuffer();
        foreach (var r in Rows(zip, "types").OrderBy(Id))
        {
            var id = Id(r);
            if (!typeIds.Add(id)) throw Bad("types", id, "duplicate type ID");
            var variation = Variation(r);
            if (variation.ParentTypeId >= 0 || variation.MetaGroupId >= 0) variations.Add(variation);
            if (r.TryGetProperty("marketGroupID", out var market))
                typeMarkets.Add(new(id, market.GetInt32()));
            var group = r.GetProperty("groupID").GetInt32();
            if (!groupCategory.TryGetValue(group, out var category)) throw Bad("types", id, "unknown groupID");
            var values = new SortedDictionary<int, double>();
            var flags = new List<TypeEffect>();
            if (dogma.TryGetValue(id, out var d))
            {
                if (d.TryGetProperty("dogmaAttributes", out var list))
                    foreach (var a in list.EnumerateArray())
                        values.Add(a.GetProperty("attributeID").GetInt32(), a.GetProperty("value").GetDouble());
                if (d.TryGetProperty("dogmaEffects", out var fx))
                    foreach (var e in fx.EnumerateArray())
                        flags.Add(new(e.GetProperty("effectID").GetInt32(), e.GetProperty("isDefault").GetBoolean()));
            }
            foreach (var (field, attribute) in TypeFieldAttributes)
                if (!values.ContainsKey(attribute) && r.TryGetProperty(field, out var v))
                    values.Add(attribute, v.GetDouble());

            var attributeStart = typeAttributes.Count;
            typeAttributes.AddRange(values.Select(kv => new TypeAttribute(kv.Key, kv.Value)));
            var effectStart = typeEffects.Count;
            typeEffects.AddRange(flags.OrderBy(f => f.EffectId));
            var skillStart = skills.Count;
            foreach (var (skill, level) in skillPairs.Values)
                if (values.TryGetValue(skill, out var s) && s > 0)
                    skills.Add(new((int)s, values.TryGetValue(level, out var l) ? (int)l : 0));
            var (nameStart, nameLength) = names.Add(English(r, "name"));
            types.Add(new(id, group, category, Bool(r, "published"), attributeStart, values.Count,
                effectStart, flags.Count, skillStart, skills.Count - skillStart, nameStart, nameLength));
            AddLocalized(r, "name", SdeNameKind.Type, names, localized);
            descriptions.Add(r);
        }

        var (mutas, ranges, maps, preferences) = Mutaplasmids(zip);
        var marketGroups = MarketGroups(zip, names, localized);
        ValidateMarket(marketGroups, typeMarkets);
        ValidateVariations(variations, typeIds, metaGroups);
        var tables = new StaticTables
        {
            Build = build, SourceSha256 = sha, Types = [.. types], TypeAttributes = [.. typeAttributes],
            TypeEffects = [.. typeEffects], Skills = [.. skills], Groups = [.. groups], Attributes = [.. attributes],
            Effects = [.. effects], Modifiers = [.. modifiers], Mutaplasmids = mutas, MutaRanges = ranges,
            MutaMappings = maps, MutaPreferences = preferences, Names = names.ToArray(),
            MarketGroups = marketGroups, TypeMarkets = [.. typeMarkets],
            TypeVariations = [.. variations],
            BoosterEffects = [.. boosterEffects],
            TypeDescriptions = [.. descriptions.Types], DescriptionTranslations = [.. descriptions.Translations],
            DescriptionBytes = descriptions.Bytes(),
            LocalizedNames = localized.OrderBy(n => n.Kind).ThenBy(n => n.Id).ThenBy(n => n.Language).ToArray(),
        };
        AddTraits(tables, zip, typeIds);
        return tables;
    }

    private static (MutaplasmidRow[], MutaRange[], MutaMapping[], MutaPreferenceRow[]) Mutaplasmids(ZipArchive zip)
    {
        var rows = new List<MutaplasmidRow>();
        var ranges = new List<MutaRange>();
        var maps = new List<MutaMapping>();
        var preferences = new List<MutaPreferenceRow>();
        foreach (var r in Rows(zip, "dynamicItemAttributes").OrderBy(Id))
        {
            var rangeStart = ranges.Count;
            foreach (var a in r.GetProperty("attributeIDs").EnumerateArray().OrderBy(Id))
            {
                ranges.Add(new(Id(a), a.GetProperty("min").GetDouble(), a.GetProperty("max").GetDouble()));
                if (a.TryGetProperty("highIsGood", out var preference))
                    preferences.Add(new(Id(r), Id(a), preference.GetBoolean()));
            }
            var mapStart = maps.Count;
            foreach (var m in r.GetProperty("inputOutputMapping").EnumerateArray())
            {
                var result = m.GetProperty("resultingType").GetInt32();
                foreach (var input in m.GetProperty("applicableTypes").EnumerateArray().Select(x => x.GetInt32())
                             .Order())
                    maps.Add(new(input, result));
            }
            rows.Add(new(Id(r), rangeStart, ranges.Count - rangeStart, mapStart, maps.Count - mapStart));
        }
        return ([.. rows], [.. ranges], [.. maps], [.. preferences]);
    }

    private static void RecordSkillPair(SortedDictionary<int, (int Skill, int Level)> pairs, string name, int id)
    {
        var match = SkillAttribute().Match(name);
        if (!match.Success) return;
        var slot = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        pairs.TryGetValue(slot, out var pair);
        pairs[slot] = match.Groups[2].Success ? (pair.Skill, id) : (id, pair.Level);
    }

    [GeneratedRegex("^requiredSkill([0-9]+)(Level)?$")]
    private static partial Regex SkillAttribute();
}
