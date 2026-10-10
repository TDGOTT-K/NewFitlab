using NEngine.Kernel.Attributes;

namespace NEngine.Rules.Eve.Combat.Damp;

/// <summary>Fitted source 309/566; explicit stop intent belongs to the stationary captured experiment.</summary>
public sealed record DampParameters(double RangePercent, double ScanPercent, long StopAtUs);

/// <summary>Fitted hull program, live sensor slots and unchanged receiver attributes.</summary>
public sealed record DampReceiver(AttributeProgram Program, int RangeSlot, int ScanSlot,
    double Multiplier, double Signature);
