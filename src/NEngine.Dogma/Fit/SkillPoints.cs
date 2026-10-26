using System;
using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public enum SkillPointUnavailable : byte
{
    UnknownSkillType, NotASkill, MissingSkillTimeConstant, InvalidSkillTimeConstant
}

public sealed record SkillPointResult(IReadOnlyList<long?>? Thresholds, long? MinimumSkillPoints,
    SkillPointUnavailable? UnavailableReason, int? ProjectedLevel);

/// <summary>Minimum SP and reported-SP threshold bucket, not trained/effective levels or training time.</summary>
public static class SkillPoints
{
    /// <summary>Consumes an admitted level (0..5) and optional nonnegative reported SP.</summary>
    public static SkillPointResult Compute(StaticData data, int typeId, int level, long? reportedSkillPoints = null)
    {
        if (!data.TryGetType(typeId, out var type))
            return new(null, null, SkillPointUnavailable.UnknownSkillType, null);
        if (type.CategoryId != 16) return new(null, null, SkillPointUnavailable.NotASkill, null);
        var thresholds = new long?[6];
        thresholds[0] = 0;
        SkillPointUnavailable? reason = null;
        if (!data.TryGetTypeAttribute(type, 275, out var rank)) reason = SkillPointUnavailable.MissingSkillTimeConstant;
        else if (!double.IsFinite(rank) || rank is <= 0 or > 1000)
            reason = SkillPointUnavailable.InvalidSkillTimeConstant;
        else
        {
            // Adopt frozen EveSkillPoints.Analyze: round AFTER full rank scaling, never rank-one first.
            for (var next = 1; next <= 5; next++)
                thresholds[next] = checked((long)Math.Round(250 * rank * Math.Pow(2, 2.5 * (next - 1)),
                    MidpointRounding.AwayFromZero));
        }
        int? projectedLevel = null;
        if (reason is null && reportedSkillPoints is { } reported)
        {
            projectedLevel = 0;
            for (var next = 1; next <= 5; next++)
                if (reported >= thresholds[next]!.Value) projectedLevel = next;
        }
        return new(thresholds, thresholds[level], reason, projectedLevel);
    }
}
