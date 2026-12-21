using System;

namespace NEngine.Kernel.Diagnostics;

/// <summary>
/// Marks a member whose size grows with the world (all ships, all modules, all entities). Iterating it is
/// legitimate while a module is built (constructor, Initialize, Bind) and in cold paths, never while a boundary
/// runs: a boundary must touch only the entities that have work in it. Analyzer NE0006 enforces this.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Method)]
public sealed class WorldSizedAttribute : Attribute;

/// <summary>Code that never runs inside a boundary (projections, explanations, hosts); exempt from NE0006.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
public sealed class ColdPathAttribute : Attribute;
