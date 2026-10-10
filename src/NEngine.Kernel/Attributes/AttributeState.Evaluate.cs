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
                    if (BitConverter.DoubleToInt64Bits(s.Source[k]) != bits)
                    {
                        replay?.Modifier(AttributeReplayKind.AssignmentCheck, s.Order[k], op,
                            s.Source[start], s.Source[k], fault: AttributeFault.AssignmentConflict);
                        return AttributeFault.AssignmentConflict;
                    }
                replay?.Modifier(AttributeReplayKind.AssignmentCheck, s.Order[start], op, s.Source[start]);
            }
            for (var k = start; k < end; k++)
            {
                var source = s.Source[k];
                var before = value;
                double? appliedFactor = null;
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
                        replay?.Modifier(AttributeReplayKind.Factor, s.Order[k], op, source,
                            result: fault == AttributeFault.None ? factor : null, fault: fault);
                        if (fault != AttributeFault.None) return fault;
                        appliedFactor = factor;
                        value = value * (1 + (factor - 1) * s.Penalty[k]);
                        break;
                }
                fault = double.IsFinite(value) ? AttributeFault.None : AttributeFault.NonFinite;
                replay?.Modifier(AttributeReplayKind.Apply, s.Order[k], op, before, source,
                    appliedFactor, s.Penalty[k], value, fault);
                if (fault != AttributeFault.None) return fault;
            }
            start = end;
        }

        var hasLow = def.LowerBoundSlot >= 0;
        var hasHigh = def.UpperBoundSlot >= 0;
        double low = 0, high = 0;
        if (hasLow)
        {
            replay?.Add(new(AttributeReplayKind.LowerRead, slot, RelatedSlot: def.LowerBoundSlot,
                Result: faults[def.LowerBoundSlot] == AttributeFault.None ? values[def.LowerBoundSlot] : null,
                Fault: faults[def.LowerBoundSlot]));
            if (faults[def.LowerBoundSlot] != AttributeFault.None) return faults[def.LowerBoundSlot];
            low = values[def.LowerBoundSlot];
        }
        if (hasHigh)
        {
            replay?.Add(new(AttributeReplayKind.UpperRead, slot, RelatedSlot: def.UpperBoundSlot,
                Result: faults[def.UpperBoundSlot] == AttributeFault.None ? values[def.UpperBoundSlot] : null,
                Fault: faults[def.UpperBoundSlot]));
            if (faults[def.UpperBoundSlot] != AttributeFault.None) return faults[def.UpperBoundSlot];
            high = values[def.UpperBoundSlot];
        }
        if (hasLow && hasHigh)
        {
            var rangeFault = low > high ? AttributeFault.BoundRange : AttributeFault.None;
            replay?.Add(new(AttributeReplayKind.BoundRangeCheck, slot, Input: low, Operand: high, Fault: rangeFault));
            if (rangeFault != AttributeFault.None) return rangeFault;
        }
        if (hasLow)
        {
            var before = value;
            value = DetMath.Max(value, low);
            replay?.Add(new(AttributeReplayKind.LowerApply, slot, RelatedSlot: def.LowerBoundSlot,
                Input: before, Operand: low, Result: value));
        }
        if (hasHigh)
        {
            var before = value;
            value = DetMath.Min(value, high);
            replay?.Add(new(AttributeReplayKind.UpperApply, slot, RelatedSlot: def.UpperBoundSlot,
                Input: before, Operand: high, Result: value));
        }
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
                var fault = ResolveStatic(si - 1, m, out var source);
                replay?.Source(si - 1, m, source, fault);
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

    private AttributeFault ResolveStatic(int index, CompiledModifier m, out double source)
    {
        switch (m.SourceKind)
        {
            case ModifierSourceKind.Slot:
                source = values[m.Source];
                return faults[m.Source];
            case ModifierSourceKind.Formula:
                return EvaluateFormula(index, m.Source, m.SourceLength, out source);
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
            replay?.Modifier(AttributeReplayKind.PenaltyFactor, s.Order[i], s.Op[i], s.Source[i],
                result: fault == AttributeFault.None ? factor : null, fault: fault);
            if (fault != AttributeFault.None) return fault;
            if (factor == 1) continue;
            s.Factor[i] = factor;
            s.Index[ranked++] = i;
        }
        if (ranked == 0) return AttributeFault.None;
        // Array.Sort's comparer adapter allocates when a live dynamic effect adds a second ranked modifier.
        // Slots are small; insertion order uses the same total comparer and reuses the owned scratch array.
        for (var r = 1; r < ranked; r++)
        {
            var value = s.Index[r];
            var before = r - 1;
            while (before >= 0 && s.PenaltyOrder.Compare(s.Index[before], value) > 0)
            {
                s.Index[before + 1] = s.Index[before];
                before--;
            }
            s.Index[before + 1] = value;
        }
        var rank = 0;
        for (var r = 0; r < ranked; r++)
        {
            var i = s.Index[r];
            if (r > 0)
            {
                var p = s.Index[r - 1];
                if (s.Group[p] != s.Group[i] || s.Factor[p] < 1 != s.Factor[i] < 1) rank = 0;
            }
            var assignedRank = rank++;
            s.Penalty[i] = StackingPenalty.ForRank(assignedRank);
            replay?.Modifier(AttributeReplayKind.Penalty, s.Order[i], s.Op[i], factor: s.Factor[i],
                penalty: s.Penalty[i], group: s.Group[i], rank: assignedRank);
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

    private AttributeFault EvaluateFormula(int modifier, int start, int length, out double result)
    {
        var stack = scratch.Stack;
        var top = 0;
        result = 0;
        for (var n = start; n < start + length; n++)
        {
            var node = program.FormulaNodes[n];
            double v;
            double? leftOperand = null, rightOperand = null;
            switch (node.Op)
            {
                case FormulaOp.Constant:
                    v = node.Constant;
                    break;
                case FormulaOp.Slot:
                    if (faults[node.Slot] != AttributeFault.None)
                    {
                        replay?.Formula(modifier, n, node, null, null, null, faults[node.Slot]);
                        return faults[node.Slot];
                    }
                    v = values[node.Slot];
                    break;
                default:
                    var right = stack[--top];
                    var left = stack[--top];
                    leftOperand = left; rightOperand = right;
                    if (node.Op == FormulaOp.Divide && right == 0)
                    {
                        replay?.Formula(modifier, n, node, left, right, null, AttributeFault.DivideByZero);
                        return AttributeFault.DivideByZero;
                    }
                    v = node.Op switch
                    {
                        FormulaOp.Add => AttributeScalarArithmetic.Add(left, right),
                        FormulaOp.Multiply => AttributeScalarArithmetic.Multiply(left, right),
                        FormulaOp.Divide => AttributeScalarArithmetic.IeeeDivide(left, right),
                        FormulaOp.Minimum => DetMath.Min(left, right),
                        _ => DetMath.Max(left, right),
                    };
                    break;
            }
            var fault = AttributeScalarArithmetic.Finite(v) != AttributeFault.None ? AttributeFault.NonFinite
                : node.RequirePositive && v <= 0 ? AttributeFault.FormulaDomain : AttributeFault.None;
            replay?.Formula(modifier, n, node, leftOperand, rightOperand, v, fault);
            if (fault != AttributeFault.None) return fault;
            stack[top++] = v;
        }
        result = stack[0];
        return AttributeFault.None;
    }
}
