# Examples
`Oproto.Cedar.Examples` declares a small billing model in `Billing.cs`: an `Invoice` entity that is a member of `Identity::Tenant`, which another project owns, plus a string enum and a record.
The source generator turns the declarations into a Cedar schema fragment at build time, and the `Oproto.Cedar` build task writes the fragment to `bin/cedar` after every build. The project imports `Oproto.Cedar/build/Oproto.Cedar.targets` directly, which stands in for the import that NuGet adds for a `PackageReference`. `Program.cs` only prints the schema:
```bash
# Build, which writes bin/cedar/Oproto.Cedar.Examples.cedarschema.json and bin/cedar/Oproto.Cedar.Examples.cedarexternals.json
dotnet build examples/Oproto.Cedar.Examples
# Print the Cedar schema
dotnet run --project examples/Oproto.Cedar.Examples
```
- `<AssemblyName>.cedarschema.json` is a Cedar JSON schema. `cedar validate` reads it directly once the types that it references exist.
- `<AssemblyName>.cedarexternals.json` lists the types that this project refers to but does not own, such as `Identity::Tenant`.
The `cedar-validation` CI job builds this project, merges the generated fragment with hand-written fixtures using the merge tool and validates the result. See [tests/fixtures/cedar](../tests/fixtures/cedar/README.md).
