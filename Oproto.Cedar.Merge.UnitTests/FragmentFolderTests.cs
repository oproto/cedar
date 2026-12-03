namespace Oproto.Cedar.Merge.UnitTests;

public class FragmentFolderTests
{
    [Fact]
    public void SourceInASubfolderIsNamedAfterTheFolder()
    {
        using var folder = new TempFolder();
        folder.WriteSource("billing", "Oproto.Billing", policies: true);

        var discovery = FragmentFolder.Discover(folder.Path, null);

        discovery.Diagnostics.Should().BeEmpty();
        var source = discovery.Sources.Should().ContainSingle().Subject;
        source.Name.Should().Be("billing");
        source.AssemblyName.Should().Be("Oproto.Billing");
        source.SchemaFile.Should().Be("billing/Oproto.Billing.cedarschema.json");
        source.ExternalsFile.Should().Be("billing/Oproto.Billing.cedarexternals.json");
        source.PoliciesFile.Should().Be("billing/Oproto.Billing.cedarpolicies.json");
        source.PoliciesJson.Should().NotBeNull();
    }

    [Fact]
    public void FilesDirectlyInTheRootUseTheStemAsName()
    {
        using var folder = new TempFolder();
        folder.WriteSource(string.Empty, "Billing");

        var source = FragmentFolder.Discover(folder.Path, null).Sources.Should().ContainSingle().Subject;

        source.Name.Should().Be("Billing");
        source.SchemaFile.Should().Be("Billing.cedarschema.json");
        source.PoliciesJson.Should().BeNull();
        source.PoliciesFile.Should().BeNull();
    }

    [Fact]
    public void NestedFoldersKeepTheirRelativePath()
    {
        using var folder = new TempFolder();
        folder.WriteSource("team/billing", "x");
        folder.WriteSource("fragments/identity/bin/cedar", "y");

        var names = FragmentFolder.Discover(folder.Path, null).Sources.Select(s => s.Name);

        names.Should().Equal("fragments/identity/bin/cedar", "team/billing");
    }

    [Fact]
    public void NameOverrideReplacesTheComputedName()
    {
        using var folder = new TempFolder();
        folder.WriteSource("deep/er", "x");

        var source = FragmentFolder.Discover(folder.Path, null, "custom").Sources.Should().ContainSingle().Subject;

        source.Name.Should().Be("custom");
        source.SchemaFile.Should().Be("deep/er/x.cedarschema.json");
    }

    [Fact]
    public void ExcludeGlobsAreMatchedAgainstTheRelativePath()
    {
        using var folder = new TempFolder();
        folder.WriteSource("billing", "a");
        folder.WriteSource("billing/obj", "b");
        folder.WriteSource("identity", "c");
        folder.WriteSource("tests", "d");

        var discovery = FragmentFolder.Discover(folder.Path, new[] { "**/obj/**", "tests/*.json" });

        discovery.Diagnostics.Should().BeEmpty();
        discovery.Sources.Select(s => s.Name).Should().Equal("billing", "identity");
    }

    [Fact]
    public void ExcludeOfOneFileOfASourceLeavesAnUnpairedFile()
    {
        using var folder = new TempFolder();
        folder.WriteSource("billing", "a");

        var discovery = FragmentFolder.Discover(folder.Path, new[] { "billing/a.cedarexternals.json" });

        discovery.Sources.Should().BeEmpty();
        discovery.Diagnostics.Should().ContainSingle().Which.Code.Should().Be(MergeCodes.MissingExternals);
    }

    [Fact]
    public void SchemaWithoutExternalsIsCedarm002()
    {
        using var folder = new TempFolder();
        folder.Write("billing/a.cedarschema.json");

        var discovery = FragmentFolder.Discover(folder.Path, null);

        discovery.Sources.Should().BeEmpty();
        var diagnostic = discovery.Diagnostics.Should().ContainSingle().Subject;
        diagnostic.Code.Should().Be(MergeCodes.MissingExternals);
        diagnostic.Severity.Should().Be(MergeSeverity.Error);
        diagnostic.Sources.Should().Equal("billing");
        diagnostic.Message.Should().Contain("billing/a.cedarschema.json").And.Contain("a.cedarexternals.json");
    }

    [Fact]
    public void ExternalsWithoutSchemaIsCedarm003()
    {
        using var folder = new TempFolder();
        folder.Write("billing/a.cedarexternals.json");

        var diagnostic = FragmentFolder.Discover(folder.Path, null).Diagnostics.Should().ContainSingle().Subject;

        diagnostic.Code.Should().Be(MergeCodes.MissingSchema);
        diagnostic.Message.Should().Contain("a.cedarschema.json");
    }

    [Fact]
    public void PoliciesWithoutSchemaIsCedarm003()
    {
        using var folder = new TempFolder();
        folder.Write("billing/a.cedarpolicies.json");

        FragmentFolder.Discover(folder.Path, null).Diagnostics.Should().ContainSingle().Which.Code.Should().Be(MergeCodes.MissingSchema);
    }

    [Fact]
    public void UnpairedFilesDoNotHideCompleteSources()
    {
        using var folder = new TempFolder();
        folder.WriteSource("good", "a");
        folder.Write("bad/b.cedarschema.json");

        var discovery = FragmentFolder.Discover(folder.Path, null);

        discovery.Sources.Select(s => s.Name).Should().Equal("good");
        discovery.Diagnostics.Should().ContainSingle();
    }

    [Fact]
    public void OtherFilesAreIgnoredWithoutAWarning()
    {
        using var folder = new TempFolder();
        folder.WriteSource("billing", "a");
        folder.Write("billing/README.md", "text");
        folder.Write("billing/other.json", "{}");
        folder.Write("billing/a.cedarschema.json.bak", "{}");
        folder.Write("billing/.cedarschema.json", "{}");

        var discovery = FragmentFolder.Discover(folder.Path, null);

        discovery.Diagnostics.Should().BeEmpty();
        discovery.Sources.Should().ContainSingle();
    }

    [Fact]
    public void SourcesAreInOrdinalOrderOfTheirNames()
    {
        using var folder = new TempFolder();
        folder.WriteSource("alpha", "x");
        folder.WriteSource("Zed", "x");
        folder.WriteSource("Beta", "x");

        FragmentFolder.Discover(folder.Path, null).Sources.Select(s => s.Name).Should().Equal("Beta", "Zed", "alpha");
    }

    [Fact]
    public void TwoStemsInOneDirectoryGiveTwoSourcesWithTheSameName()
    {
        // The library does not decide what to do about it: CedarMerger.Merge rejects duplicate names and the tool reports them.
        using var folder = new TempFolder();
        folder.WriteSource("billing", "a");
        folder.WriteSource("billing", "b");

        var sources = FragmentFolder.Discover(folder.Path, null).Sources;

        sources.Select(s => s.Name).Should().Equal("billing", "billing");
        sources.Select(s => s.AssemblyName).Should().BeEquivalentTo(new[] { "a", "b" });
    }

    [Fact]
    public void DiscoveredSourcesCanBeMerged()
    {
        using var folder = new TempFolder();
        folder.WriteSource("billing", "Billing");
        folder.WriteSource("identity", "Identity");

        var result = CedarMerger.Merge(FragmentFolder.Discover(folder.Path, null).Sources);

        result.ShouldSucceed();
        result.Report.Counts.Namespaces.Should().Be(2);
        result.Report.Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public void MissingFolderThrowsDirectoryNotFound()
    {
        var act = () => FragmentFolder.Discover(Path.Combine(Path.GetTempPath(), "cedar-merge-missing-" + Guid.NewGuid().ToString("N")), null);

        act.Should().Throw<DirectoryNotFoundException>();
    }

    [Fact]
    public void EmptyFolderGivesNothing()
    {
        using var folder = new TempFolder();

        var discovery = FragmentFolder.Discover(folder.Path, null);

        discovery.Sources.Should().BeEmpty();
        discovery.Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public void FilesAreReadAsText()
    {
        using var folder = new TempFolder();
        folder.WriteSource("billing", "a");
        folder.Write("billing/a.cedarschema.json", "{\"Billing\":{}}");

        FragmentFolder.Discover(folder.Path, null).Sources[0].SchemaJson.Should().Be("{\"Billing\":{}}");
    }
}
