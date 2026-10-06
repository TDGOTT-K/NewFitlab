# Ordinary missile specialization cycle edges

The source is frozen d45e7547f6daba2a9d94707ac30d85b2e60b59c8,
EveFitting.cs:654-663 and DogmaGraph.cs:232-260. The independent public-reference preflight uses
unmodified original SDE and actual Analyze plus Compile/ExportGraph/EvaluateBase for one, zero and two
targets. Independent validation owns the expected graph and binary64 cycle values.

After the existing ordinary state and effect-category gates, empty modifierInfo selects specialization
only for effect1851, source category16, type20209/20210/20211/20212/20213/25718, effect category0 and
exact name selfRof. These are frozen branch conditions. Nonempty declarations use the original declarative
path. Wrong metadata retains the original state/category or missing-adapter result.

Classification carries a dedicated specialization decision. Application consumes that decision once at
the original instance/effect ordinal and invokes the internal trusted specialization factory. The helper
consumes the original instance plan, source and effect metadata. Targets satisfy the existing
OwnerRequiresSkill predicate for the source OwnerId and actual TypeId, then category7 only, in ordinal
instance Id order. Offline modules remain targets. There is no mounted-charge or payload semantic binding.
Current admitted instances all have OwnerId=pilot; this does not claim multi-owner input support.

Each edge has Id=<source>.<effect>.<target>, source293, target51, operation6,
PenaltyEligible=false, PenaltyGroup=default and Formula=null. It references the graph's final293, including
effect163 and later declarations; it does not precompute SDE values or multiply training level again.

The trusted expansion retains the original InstancePlan reference, input/data identities, effect record
and read-only edge collection. Its state is ResolvedTargets for nonempty targets and ResolvedNoTargets
for zero targets. Ordinary coverage uses AppliedStatic or ResolvedNoTargets respectively, with the actual
edge count. Explicit public empty declarations still return RequiresAdapter.

Old missile damage mappings, selector behavior, effect order, semantic results, diagnostic precedence,
resource and pilot suffixes, failure with no executable Plan, CompileExpanded and explanation objects
retain their existing behavior. No public Kernel API, input, qualification, Host output or Files/CLI
interface changes. Five Pending statuses and broader product/runtime/battle gates retain their scope.
