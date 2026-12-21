# Official attribute metadata (Host/MCP)

This is a catalog transport, not a scenario-script global or a new fitting rule.
Call `catalog.attribute` with named parameters:

```json
{"schemaVersion":"attribute-info-v1","attributeId":50}
```

The response includes engine/data identity, `attributeId`,
`source: "official-sde:dogmaAttributes+dogmaUnits"`, `semantics: "static-attribute-definition"`,
`info` (the existing name, localized display-name and unit shape), and `definition`:

```json
{"defaultValue":0,"stackable":true,"highIsGood":false,"minAttributeId":null,"maxAttributeId":null}
```

These are raw imported declarations. Bounds are **attribute IDs**, not evaluated numeric limits.
Negative imported reference sentinels become `null`; zero/nonnegative IDs remain unchanged, even unresolved.
No unit declaration means both `unitId` and `unit` are null. Missing localized labels remain missing keys;
explicit empty strings remain empty. No name/unit fallback or language synthesis is added.

`defaultValue` is not a replacement for an unavailable fitted value. `stackable` is not a declaration that
every modifier source is exempt from stacking penalties. `highIsGood` is not a global item rating and does
not incorporate mutation-specific source overrides. Official flags are preserved without interpretation.

Unknown IDs, extra/duplicate/missing/null fields, non-Int32 IDs and wrong versions reject with `-32602`.
Existing catalog and `fit-eval-v1` shapes/results are unchanged. The strict request/response definitions are
in `src/NEngine.Host/Fitting/attribute-info-v1.schema.json`; MCP discovery exposes the same input contract.

`python -B tools/capture/attribute_definitions.py --sde <pinned ZIP>` checks the new metadata fixture against
the locked official source without third-party dependencies, builds, writes or deletion. With `jsonschema`
available, add `--schemas` for schema validation or `--dotnet <dotnet>` after building to additionally verify
actual Host/MCP responses, admission and existing catalog/fit goldens. The initial
fixture was generated only by this collector's exclusive-create `--output` option; no prior references change,
and these metadata controls add no `ne check` fitted-reference credit.
