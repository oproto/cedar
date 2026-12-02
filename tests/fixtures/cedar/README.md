# Cedar validation fixture

This is a hand-written sample that proves the `cedar-validation` CI job runs. It is not a design statement.

- `schema.cedarschema.json`: Cedar JSON schema with the empty namespace, entity types `User` and `Document`, and one action `view` that applies to `User` on `Document`.
- `policies.cedar`: one permit policy for that action.

The job will be pointed at generated output once the generator exists.

```bash
cedar validate \
  --schema tests/fixtures/cedar/schema.cedarschema.json \
  --schema-format json \
  --policies tests/fixtures/cedar/policies.cedar
```
