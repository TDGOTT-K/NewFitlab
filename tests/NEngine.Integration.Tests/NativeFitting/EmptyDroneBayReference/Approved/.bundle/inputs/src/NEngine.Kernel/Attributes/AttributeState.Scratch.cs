namespace NEngine.Kernel.Attributes;

public sealed partial class AttributeState
{
    /// <summary>Per-state evaluation buffers. Grows once to the largest slot; no per-recompute allocation.</summary>
    private sealed class Scratch
    {
        public ModifierOperation[] Op = [];
        public bool[] Eligible = [];
        public int[] Group = [];
        public long[] Order = [];
        public double[] Source = [];
        public double[] Factor = [];
        public double[] Penalty = [];
        public int[] Index = [];
        public double[] Stack = new double[256];
        public readonly PenaltyComparer PenaltyOrder;

        public Scratch(int capacity)
        {
            PenaltyOrder = new PenaltyComparer(this);
            Ensure(capacity);
        }

        public void Ensure(int capacity)
        {
            if (Op.Length >= capacity) return;
            var n = Math.Max(capacity, Math.Max(8, Op.Length * 2));
            Op = new ModifierOperation[n];
            Eligible = new bool[n];
            Group = new int[n];
            Order = new long[n];
            Source = new double[n];
            Factor = new double[n];
            Penalty = new double[n];
            Index = new int[n];
        }

        public void Set(int i, ModifierOperation op, bool eligible, int group, long order, double source)
        {
            Op[i] = op;
            Eligible[i] = eligible;
            Group[i] = group;
            Order[i] = order;
            Source[i] = source;
        }
    }

    /// <summary>(penalty group, factor &lt; 1, |factor - 1| descending, modifier order). Total order within a
    /// slot.</summary>
    private sealed class PenaltyComparer(Scratch s) : IComparer<int>
    {
        public int Compare(int a, int b)
        {
            if (s.Group[a] != s.Group[b]) return s.Group[a].CompareTo(s.Group[b]);
            var na = s.Factor[a] < 1;
            var nb = s.Factor[b] < 1;
            if (na != nb) return na ? -1 : 1;
            var c = Magnitude(s.Factor[b]).CompareTo(Magnitude(s.Factor[a]));
            return c != 0 ? c : s.Order[a].CompareTo(s.Order[b]);
        }

        private static double Magnitude(double factor)
        {
            var d = factor - 1;
            return d < 0 ? -d : d;
        }
    }
}
