using NEngine.Kernel.Determinism;

namespace NEngine.Kernel.Attributes;

// Slot evaluation: a line-by-line port of the old engine's DogmaEvaluator.Evaluate arithmetic (oracle
// src/NEngine.Core/Dogma/DogmaGraph.cs:101-169, DogmaFormulaMath.Evaluate:208-229). Order of operations,
// fault precedence and every floating-point expression must stay exactly as written there.
public sealed partial class AttributeState
{
    private readonly Scratch scratch;

    /// <summary>First faulted slot among <paramref name="slots"/>, or -1. Use where the old engine evaluated a set of
    /// roots in one query: a fault in any of them aborted the whole query.</summary>
    public int FirstFault(ReadOnlySpan<int> slots)
    {
        for (var i = 0; i < slots.Length; i++) if (faults[slots[i]] != AttributeFault.None) return slots[i];
        return -1;
    }

    private AttributeFault Evaluate(int slot, out double result)
    {
        result = 0;
        var def = program.Slots[slot];
        if (!def.HasBase) return AttributeFault.DefaultMissing;
        var value = baseValues[slot];
        if (!double.IsFinite(value)) return AttributeFault.NonFinite;

        var fault = Collect(slot, def, out var count);
        if (fault != AttributeFault.None) return fault;
        var s = scratch;

        for (var i = 0; i < count; i++) s.Penalty[i] = 1;
        if (!def.Stackable)
        {
            fault = RankPenalties(count);
            if (fault != AttributeFault.None) return fault;
        }

        var start = 0;
        while (start < count)
        {
            var op = s.Op[start];
            var end = start;
            while (end < count && s.Op[end] == op) end++;
            if (op is ModifierOperation.PreAssign or ModifierOperation.PostAssign)
            {
                var bits = BitConverter.DoubleToInt64Bits(s.Source[start]);
                for (var k = start + 1; k < end; k++)
                    if (BitConverter.DoubleToInt64Bits(s.Source[k]) != bits) return AttributeFault.AssignmentConflict;
            }
            for (var k = start; k < end; k++)
            {
                var source = s.Source[k];
                switch (op)
                {
                    case ModifierOperation.PreAssign:
                    case ModifierOperation.PostAssign:
                        value = source;
                        break;
                    case ModifierOperation.ModAdd:
                        value = value + source;
                        break;
                    case ModifierOperation.ModSubtract:
                        value = value - source;
                        break;
                    default:
                        fault = Factor(op, source, out var factor);
                        if (fault != AttributeFault.None) return fault;
                        value = value * (1 + (factor - 1) * s.Penalty[k]);
                        break;
                }
                if (!double.IsFinite(value)) return AttributeFault.NonFinite;
            }
            start = end;
        }

        var hasLow = def.LowerBoundSlot >= 0;
        var hasHigh = def.UpperBoundSlot >= 0;
        double low = 0, high = 0;
        if (hasLow)
        {
            if (faults[def.LowerBoundSlot] != AttributeFault.None) return faults[def.LowerBoundSlot];
            low = values[def.LowerBoundSlot];
        }
        if (hasHigh)
        {
            if (faults[def.UpperBoundSlot] != AttributeFault.None) return faults[def.UpperBoundSlot];
            high = values[def.UpperBoundSlot];
        }
        if (hasLow && hasHigh && low > high) return AttributeFault.BoundRange;
        if (hasLow) value = DetMath.Max(value, low);
        if (hasHigh) value = DetMath.Min(value, high);
        result = value;
        return AttributeFault.None;
    }

    /// <summary>Merges active static modifiers and dynamic modifiers by (operation, order) and resolves sources in
    /// that order (old: <c>resolvedAll</c>), stopping at the first fault.</summary>
    private AttributeFault Collect(int slot, SlotDefinition def, out int count)
    {
        var dynamics = dynamicBySlot[slot];
        var dynamicCount = dynamics?.Count ?? 0;
        scratch.Ensure(def.ModifierCount + dynamicCount);
        var s = scratch;
        count = 0;
        int si = def.FirstModifier, se = def.FirstModifier + def.ModifierCount, di = 0;
        while (true)
        {
            while (si < se && !GuardActive(program.Modifiers[si].Guard)) si++;
            var takeStatic = si < se;
            var takeDynamic = di < dynamicCount;
            if (!takeStatic && !takeDynamic) return AttributeFault.None;
            if (takeStatic && takeDynamic)
            {
                var m = program.Modifiers[si];
                var d = dynamicPool[dynamics![di]];
                takeStatic = m.Operation != d.Operation ? m.Operation < d.Operation : m.Order < d.Order;
            }
            if (takeStatic)
            {
                var m = program.Modifiers[si++];
                var fault = ResolveStatic(m, out var source);
                if (fault != AttributeFault.None) return fault;
                s.Set(count++, m.Operation, m.PenaltyEligible, m.PenaltyGroup, m.Order, source);
            }
            else
            {
                var d = dynamicPool[dynamics![di++]];
                if (!double.IsFinite(d.Value)) return AttributeFault.NonFinite;
                s.Set(count++, d.Operation, d.PenaltyEligible, d.PenaltyGroup, d.Order, d.Value);
            }
        }
    }

    private bool GuardActive(int guard) => guard == 0 || (guard > 0 ? GetGuard(guard - 1) : !GetGuard(-guard - 1));

    private AttributeFault ResolveStatic(CompiledModifier m, out double source)
    {
        switch (m.SourceKind)
        {
            case ModifierSourceKind.Slot:
                source = values[m.Source];
                return faults[m.Source];
            case ModifierSourceKind.Formula:
                return EvaluateFormula(m.Source, m.SourceLength, out source);
            default:
                source = m.Constant;
                return AttributeFault.None;
        }
    }

    /// <summary>Old: penalty ranking over <c>PenaltyEligible &amp;&amp; op in {0,1,4,5,6} &amp;&amp; factor !=
    /// 1</c>, grouped by
    /// (PenaltyGroup, factor &lt; 1), ranked by |factor-1| descending then ordinal id.</summary>
    private AttributeFault RankPenalties(int count)
    {
        var s = scratch;
        var ranked = 0;
        for (var i = 0; i < count; i++)
        {
            if (!s.Eligible[i] || s.Op[i] is ModifierOperation.PreAssign or ModifierOperation.ModAdd
                    or ModifierOperation.ModSubtract or ModifierOperation.PostAssign) continue;
            var fault = Factor(s.Op[i], s.Source[i], out var factor);
            if (fault != AttributeFault.None) return fault;
            if (factor == 1) continue;
            s.Factor[i] = factor;
            s.Index[ranked++] = i;
        }
        if (ranked == 0) return AttributeFault.None;
        Array.Sort(s.Index, 0, ranked, s.PenaltyOrder);
        var rank = 0;
        for (var r = 0; r < ranked; r++)
        {
            var i = s.Index[r];
            if (r > 0)
            {
                var p = s.Index[r - 1];
                if (s.Group[p] != s.Group[i] || s.Factor[p] < 1 != s.Factor[i] < 1) rank = 0;
            }
            s.Penalty[i] = StackingPenalty.ForRank(rank++);
        }
        return AttributeFault.None;
    }

    private static AttributeFault Factor(ModifierOperation op, double value, out double factor)
    {
        switch (op)
        {
            case ModifierOperation.PreDivide:
            case ModifierOperation.PostDivide:
                factor = value == 0 ? 0 : 1 / value;
                return value == 0 ? AttributeFault.DivideByZero : AttributeFault.None;
            case ModifierOperation.PostPercent:
                factor = 1 + value / 100;
                return AttributeFault.None;
            default:
                factor = value;
                return AttributeFault.None;
        }
    }

    private AttributeFault EvaluateFormula(int start, int length, out double result)
    {
        var stack = scratch.Stack;
        var top = 0;
        result = 0;
        for (var n = start; n < start + length; n++)
        {
            var node = program.FormulaNodes[n];
            double v;
            switch (node.Op)
            {
                case FormulaOp.Constant:
                    v = node.Constant;
                    break;
                case FormulaOp.Slot:
                    if (faults[node.Slot] != AttributeFault.None) return faults[node.Slot];
                    v = values[node.Slot];
                    break;
                default:
                    var right = stack[--top];
                    var left = stack[--top];
                    if (node.Op == FormulaOp.Divide && right == 0) return AttributeFault.DivideByZero;
                    v = node.Op switch
                    {
                        FormulaOp.Add => left + right,
                        FormulaOp.Multiply => left * right,
                        FormulaOp.Divide => left / right,
                        FormulaOp.Minimum => DetMath.Min(left, right),
                        _ => DetMath.Max(left, right),
                    };
                    break;
            }
            if (!double.IsFinite(v)) return AttributeFault.NonFinite;
            if (node.RequirePositive && v <= 0) return AttributeFault.FormulaDomain;
            stack[top++] = v;
        }
        result = stack[0];
        return AttributeFault.None;
    }
}
