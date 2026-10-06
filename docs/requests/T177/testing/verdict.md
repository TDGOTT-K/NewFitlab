# T177 independent testing

Author base is91348d00addd96081930c5e1f23a3bea02920416. Stopped production is
e59ce0f856664efe3466970f2f3aea415788336e. Original independent test commit is
e2372d9e9587f8bb909a363f284ae66d981059ef; actual original combination is
c21f1f98788dc064cba93483fe801c5c5a022588 in C:/AO-T177-newfitlab-4/validation-round1.
Its prepare455517c274454112b88b375fd662bb9b passed. Integration build
artifacts/probes/37eb19169abe4b5282785e5267176816/result.json failed with exit1, no timeout,
zero warnings and eight test compilation errors. No tests ran on that version. The failure is preserved.

Own test repair reads Scope from the public qualification result and uses predicate overloads of
Assert.Single required by xUnit2031. No production defect is inferred. Repaired execution is pending;
the fixed natural public preflight6894f15 demonstrates reference feasibility only. No product PASS is claimed.
