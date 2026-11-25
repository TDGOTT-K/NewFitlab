using System.Runtime.InteropServices;

namespace NEngine.Data;

// Rows are blittable so the binary file maps straight onto them. Field order is the file layout:
// append new fields at the end and bump StaticFormat.Version.

/// <summary>One item type. Attribute and effect lists are ranges into the shared CSR arrays.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TypeRow(
    int TypeId, int GroupId, int CategoryId, bool Published,
    int AttributeStart, int AttributeCount, int EffectStart, int EffectCount,
    int SkillStart, int SkillCount, int NameStart, int NameLength);

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TypeAttribute(int AttributeId, double Value);

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct TypeEffect(int EffectId, bool IsDefault);

/// <summary>A required skill, derived at import from the requiredSkillN / requiredSkillNLevel
/// attribute pairs.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct SkillRequirement(int SkillTypeId, int Level);

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct GroupRow(int GroupId, int CategoryId, bool Published, int NameStart, int NameLength);

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct AttributeDef(
    int AttributeId, double DefaultValue, bool Stackable, bool HighIsGood, int UnitId,
    int MinAttributeId, int MaxAttributeId, int NameStart, int NameLength);

public enum EffectCategory : byte
{
    Passive = 0, Active = 1, Target = 2, Area = 3, Online = 4, Overload = 5, Dungeon = 6, System = 7,
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct EffectDef(
    int EffectId, EffectCategory Category, bool IsOffensive, bool IsAssistance,
    int DurationAttributeId, int DischargeAttributeId, int RangeAttributeId, int FalloffAttributeId,
    int TrackingSpeedAttributeId, int ResistanceAttributeId,
    int ModifierStart, int ModifierCount, int NameStart, int NameLength);

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct BoosterEffectDeclaration(int EffectId, int ChanceAttributeId,
    int DisplayNameStart, int DisplayNameLength);

public enum ModifierFunc : byte
{
    ItemModifier, LocationModifier, LocationGroupModifier,
    LocationRequiredSkillModifier, OwnerRequiredSkillModifier, EffectStopper,
}

public enum ModifierDomain : byte { Ship, Char, Item, Other, Target, Structure }

/// <summary>One parsed modifierInfo entry. Filter is the group id or skill type id, depending on Func;
/// for EffectStopper, Filter is the stopped effect id and the attribute ids are -1.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct Modifier(
    ModifierFunc Func, ModifierDomain Domain, int Operation,
    int ModifiedAttributeId, int ModifyingAttributeId, int Filter);

/// <summary>A mutaplasmid: which attributes it rolls, and which input types it turns into which result type.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct MutaplasmidRow(int TypeId, int RangeStart, int RangeCount, int MapStart, int MapCount);

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct MutaRange(int AttributeId, double Min, double Max);

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct MutaMapping(int InputTypeId, int ResultTypeId);

/// <summary>An explicit dynamicItemAttributes display declaration, not an effective roll preference.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public readonly record struct MutaPreferenceRow(int MutaplasmidTypeId, int AttributeId, bool HighIsGood);
