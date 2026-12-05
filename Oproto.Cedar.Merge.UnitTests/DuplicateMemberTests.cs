using Oproto.Cedar.Merge.Internal;
using static Oproto.Cedar.Merge.UnitTests.Frag;
namespace Oproto.Cedar.Merge.UnitTests;
/// <summary>
/// The merge rejects a member name that occurs twice in one JSON object, on every target framework. The check
/// does not use <c>JsonDocumentOptions.AllowDuplicateProperties</c>, which exists only from .NET 9.
/// </summary>
public class DuplicateMemberTests
{
    [Theory]
    [InlineData("{\"a\":1,\"a\":2}", "a")]
    [InlineData("{\"a\":1,\"b\":2,\"a\":3}", "a")]
    [InlineData("{\"a\":{\"b\":1,\"b\":2}}", "b")]
    [InlineData("{\"a\":{\"b\":{\"c\":{\"dup\":1,\"dup\":null}}}}", "dup")]
    [InlineData("[{\"x\":1,\"x\":2}]", "x")]
    [InlineData("{\"a\":[1,[{\"k\":[{\"inner\":true,\"inner\":false}]}]]}", "inner")]
    [InlineData("{\"a\":1,\"\\u0061\":2}", "a")]
    [InlineData("{\"\":1,\"\":2}", "")]
    public void ADuplicateMemberNameIsRejectedAndNamed(string json, string name)
    {
        var act = () => JsonReader.Parse(json);
        act.Should().Throw<FragmentFormatException>().Which.Message.Should().Contain("'" + name + "'");
    }
    [Theory]
    [InlineData("{\"a\":1,\"A\":2}")]
    [InlineData("{\"a\":{\"b\":1,\"B\":2},\"A\":{\"b\":1}}")]
    [InlineData("{\"a\":{\"x\":1},\"b\":{\"x\":2}}")]
    [InlineData("[{\"x\":1},{\"x\":2}]")]
    [InlineData("{\"a\":{\"a\":{\"a\":1}}}")]
    public void MembersThatDifferInCaseOrSitInOtherObjectsAreNotDuplicates(string json)
    {
        var act = () => JsonReader.Parse(json);
        act.Should().NotThrow();
    }
    [Fact]
    public void CaseDifferencesKeepBothMembersInOrder()
    {
        JsonReader.Parse("{\"a\":1,\"A\":2}").Keys.Should().Equal("a", "A");
    }
    [Theory]
    [InlineData("schema")]
    [InlineData("externals")]
    [InlineData("policies")]
    public void AMergeReportsADuplicateMemberAsInvalidJsonAndNamesIt(string file)
    {
        var schema = file == "schema" ? "{\"Billing\":{\"entityTypes\":{\"Invoice\":{},\"Invoice\":{}},\"actions\":{}}}" : Schema(Ns("Billing"));
        var externals = file == "externals"
            ? "{\"formatVersion\":1,\"assembly\":\"a\",\"namespace\":\"Billing\",\"externalTypes\":[{\"name\":\"X::Y\",\"name\":\"X::Z\"}]}"
            : Externals("Billing", "a");
        var policies = file == "policies"
            ? "{\"formatVersion\":1,\"assembly\":\"a\",\"namespace\":\"Billing\",\"policies\":[{\"name\":\"p\",\"kind\":\"static\",\"statement\":\"s\",\"statement\":\"t\"}]}"
            : Policies("Billing", "a");
        var diagnostic = Run(new FragmentSource("a", schema, externals, policies)).Single(MergeCodes.InvalidJson);
        diagnostic.Sources.Should().Equal("a");
        diagnostic.Message.Should().Contain(file);
        diagnostic.Message.Should().Contain(file switch { "schema" => "'Invoice'", "externals" => "'name'", _ => "'statement'" });
    }
}
