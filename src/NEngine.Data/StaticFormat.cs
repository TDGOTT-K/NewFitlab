using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace NEngine.Data;

/// <summary>V1 prefix, then required versioned extensions. Old readers ignore the tail.</summary>
internal static class StaticFormat
{
    public const int Version = 1;
    private const uint Magic = 0x4453464E; // "NFSD"
    private const uint LocalizedMagic = 0x4E4C464E; // "NFLN"
    private const int LocalizedVersion = 1;
    private const uint MarketMagic = 0x4B4D464E; // "NFMK"
    private const int MarketVersion = 1;
    private const uint DescriptionMagic = 0x4454464E; // "NFTD"
    private const int DescriptionVersion = 1;
    private const uint TraitsMagic = 0x5454464E; // "NFTT"
    private const int TraitsVersion = 1;
    private const uint MutationPreferenceMagic = 0x504D464E; // "NFMP"
    private const int MutationPreferenceVersion = 1;
    private const uint VariationsMagic = 0x5256464E; // "NFVR"
    private const int VariationsVersion = 1;
    private const uint BoosterEffectsMagic = 0x4542464E; // "NFBE"
    private const int BoosterEffectsVersion = 1;

    public static void Write(StaticTables t, Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(Magic);
        w.Write(Version);
        w.Write(t.Build);
        w.Write(t.SourceSha256);
        Table(w, t.Types);
        Table(w, t.TypeAttributes);
        Table(w, t.TypeEffects);
        Table(w, t.Skills);
        Table(w, t.Groups);
        Table(w, t.Attributes);
        Table(w, t.Effects);
        Table(w, t.Modifiers);
        Table(w, t.Mutaplasmids);
        Table(w, t.MutaRanges);
        Table(w, t.MutaMappings);
        Table(w, t.Names);
        w.Write(LocalizedMagic);
        w.Write(LocalizedVersion);
        Table(w, t.LocalizedNames);
        w.Write(MarketMagic);
        w.Write(MarketVersion);
        Table(w, t.MarketGroups);
        Table(w, t.TypeMarkets);
        w.Write(DescriptionMagic);
        w.Write(DescriptionVersion);
        Table(w, t.TypeDescriptions);
        Table(w, t.DescriptionTranslations);
        Table(w, t.DescriptionBytes);
        w.Write(TraitsMagic);
        w.Write(TraitsVersion);
        Table(w, t.TypeTraits);
        Table(w, t.TraitSkills);
        Table(w, t.TraitBonuses);
        Table(w, t.TraitTranslations);
        Table(w, t.TraitBytes);
        w.Write(MutationPreferenceMagic);
        w.Write(MutationPreferenceVersion);
        Table(w, t.MutaPreferences);
        w.Write(VariationsMagic);
        w.Write(VariationsVersion);
        Table(w, t.TypeVariations);
        w.Write(BoosterEffectsMagic);
        w.Write(BoosterEffectsVersion);
        Table(w, t.BoosterEffects);
    }

    public static StaticTables Read(ReadOnlySpan<byte> bytes)
    {
        var r = new SpanReader(bytes);
        if (r.UInt32() != Magic) throw new InvalidDataException("Not a NewFitlab static data file.");
        var version = r.Int32();
        if (version != Version)
            throw new InvalidDataException($"Static data format {version}, engine expects {Version}. Re-run import.");
        var tables = new StaticTables
        {
            Build = r.Int32(), SourceSha256 = r.String(),
            Types = r.Table<TypeRow>(), TypeAttributes = r.Table<TypeAttribute>(),
            TypeEffects = r.Table<TypeEffect>(), Skills = r.Table<SkillRequirement>(),
            Groups = r.Table<GroupRow>(), Attributes = r.Table<AttributeDef>(), Effects = r.Table<EffectDef>(),
            Modifiers = r.Table<Modifier>(), Mutaplasmids = r.Table<MutaplasmidRow>(),
            MutaRanges = r.Table<MutaRange>(), MutaMappings = r.Table<MutaMapping>(), Names = r.Table<byte>(),
        };
        if (r.Remaining < 8 || r.UInt32() != LocalizedMagic || r.Int32() != LocalizedVersion)
            throw new InvalidDataException("Static data needs localization extension v1. Re-run import.");
        tables.LocalizedNames = r.Table<LocalizedNameRow>();
        if (r.Remaining < 8 || r.UInt32() != MarketMagic || r.Int32() != MarketVersion)
            throw new InvalidDataException("Static data needs market extension v1. Re-run import.");
        tables.MarketGroups = r.Table<MarketGroupRow>();
        tables.TypeMarkets = r.Table<TypeMarketRow>();
        if (r.Remaining < 8 || r.UInt32() != DescriptionMagic || r.Int32() != DescriptionVersion)
            throw new InvalidDataException("Static data needs description extension v1. Re-run import.");
        tables.TypeDescriptions = r.Table<TypeDescriptionRow>();
        tables.DescriptionTranslations = r.Table<DescriptionTranslationRow>();
        tables.DescriptionBytes = r.Table<byte>();
        if (r.Remaining < 8 || r.UInt32() != TraitsMagic || r.Int32() != TraitsVersion)
            throw new InvalidDataException("Static data needs traits extension v1. Re-run import.");
        tables.TypeTraits = r.Table<TypeTraitsRow>();
        tables.TraitSkills = r.Table<TraitSkillRow>();
        tables.TraitBonuses = r.Table<TraitBonusRow>();
        tables.TraitTranslations = r.Table<TraitTranslationRow>();
        tables.TraitBytes = r.Table<byte>();
        if (r.Remaining < 8 || r.UInt32() != MutationPreferenceMagic || r.Int32() != MutationPreferenceVersion)
            throw new InvalidDataException("Static data needs mutation preference extension v1. Re-run import.");
        tables.MutaPreferences = r.Table<MutaPreferenceRow>();
        if (r.Remaining < 8 || r.UInt32() != VariationsMagic || r.Int32() != VariationsVersion)
            throw new InvalidDataException("Static data needs type variations extension v1. Re-run import.");
        tables.TypeVariations = r.RequiredTable<TypeVariationRow>("type variations extension v1");
        if (r.Remaining < 8 || r.UInt32() != BoosterEffectsMagic || r.Int32() != BoosterEffectsVersion)
            throw new InvalidDataException("Static data needs booster effects extension v1. Re-run import.");
        tables.BoosterEffects = r.RequiredTable<BoosterEffectDeclaration>("booster effects extension v1");
        return tables;
    }

    private static void Table<T>(BinaryWriter w, T[] rows) where T : unmanaged
    {
        w.Write(rows.Length);
        w.Write(MemoryMarshal.AsBytes(rows.AsSpan()));
    }

    private ref struct SpanReader(ReadOnlySpan<byte> bytes)
    {
        private readonly ReadOnlySpan<byte> bytes = bytes;
        private int at;
        public int Remaining => bytes.Length - at;

        public uint UInt32() { var v = BitConverter.ToUInt32(bytes[at..]); at += 4; return v; }
        public int Int32() { var v = BitConverter.ToInt32(bytes[at..]); at += 4; return v; }

        public string String()
        {
            // BinaryWriter.Write(string) prefixes a 7-bit encoded length.
            int length = 0, shift = 0;
            byte b;
            do { b = bytes[at++]; length |= (b & 0x7F) << shift; shift += 7; } while ((b & 0x80) != 0);
            var s = Encoding.UTF8.GetString(bytes.Slice(at, length));
            at += length;
            return s;
        }

        public T[] Table<T>() where T : unmanaged
        {
            var count = Int32();
            var size = count * Unsafe.SizeOf<T>();
            var rows = MemoryMarshal.Cast<byte, T>(bytes.Slice(at, size)).ToArray();
            at += size;
            return rows;
        }

        public T[] RequiredTable<T>(string extension) where T : unmanaged
        {
            if (Remaining < 4) throw new InvalidDataException($"Static data needs {extension}. Re-run import.");
            var count = BitConverter.ToInt32(bytes[at..]);
            if (count < 0 || (long)count * Unsafe.SizeOf<T>() > Remaining - 4)
                throw new InvalidDataException($"Static data needs {extension}. Re-run import.");
            return Table<T>();
        }
    }
}
