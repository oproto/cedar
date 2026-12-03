using Oproto.Cedar.Merge.Internal;

namespace Oproto.Cedar.Merge.UnitTests;

public class InternalTests
{
    [Fact]
    public void ReaderKeepsNumbersAsRawText()
    {
        var node = JsonReader.Parse("{\"a\":1,\"b\":1.50,\"c\":-0,\"d\":1e3}");

        node.Get("a")!.Text.Should().Be("1");
        node.Get("b")!.Text.Should().Be("1.50");
        node.Get("c")!.Text.Should().Be("-0");
        node.Get("d")!.Text.Should().Be("1e3");
    }

    [Fact]
    public void ReaderKeepsTheMemberOrder()
    {
        JsonReader.Parse("{\"z\":1,\"a\":2,\"m\":3}").Keys.Should().Equal("z", "a", "m");
    }

    [Fact]
    public void ReaderRejectsDuplicateMembers()
    {
        var act = () => JsonReader.Parse("{\"a\":1,\"a\":2}");

        act.Should().Throw<FragmentFormatException>();
    }

    [Fact]
    public void EqualityIgnoresObjectOrderOnly()
    {
        StructuralEquality.AreEqual(JsonReader.Parse("{\"a\":1,\"b\":[1,2]}"), JsonReader.Parse("{\"b\":[1,2],\"a\":1}")).Should().BeTrue();
        StructuralEquality.AreEqual(JsonReader.Parse("[1,2]"), JsonReader.Parse("[2,1]")).Should().BeFalse();
        StructuralEquality.AreEqual(JsonReader.Parse("{\"a\":1}"), JsonReader.Parse("{\"a\":1,\"b\":1}")).Should().BeFalse();
        StructuralEquality.AreEqual(JsonReader.Parse("{\"a\":\"1\"}"), JsonReader.Parse("{\"a\":1}")).Should().BeFalse();
        StructuralEquality.AreEqual(JsonReader.Parse("{\"a\":true}"), JsonReader.Parse("{\"a\":false}")).Should().BeFalse();
        StructuralEquality.AreEqual(JsonReader.Parse("{\"a\":null}"), JsonReader.Parse("{\"a\":null}")).Should().BeTrue();
    }

    [Fact]
    public void WriterPrettyPrintsLikeTheGenerator()
    {
        var node = JsonReader.Parse("{\"b\":{},\"a\":[],\"c\":[1,\"x\"],\"d\":{\"e\":true,\"f\":null}}");

        JsonTextWriter.Serialize(node, compact: false, sortKeys: true).Should().Be(
            "{\n  \"a\": [],\n  \"b\": {},\n  \"c\": [\n    1,\n    \"x\"\n  ],\n  \"d\": {\n    \"e\": true,\n    \"f\": null\n  }\n}");
    }

    [Fact]
    public void WriterCompactModeHasNoWhitespace()
    {
        var node = JsonReader.Parse("{\"b\":{},\"a\":[ 1 , \"x y\" ]}");

        JsonTextWriter.Serialize(node, compact: true, sortKeys: true).Should().Be("{\"a\":[1,\"x y\"],\"b\":{}}");
        JsonTextWriter.Serialize(node, compact: true, sortKeys: false).Should().Be("{\"b\":{},\"a\":[1,\"x y\"]}");
    }

    [Fact]
    public void WriterSortsOrdinally()
    {
        var node = JsonReader.Parse("{\"b\":1,\"B\":2,\"a\":3,\"_\":4}");

        JsonTextWriter.Serialize(node, compact: true, sortKeys: true).Should().Be("{\"B\":2,\"_\":4,\"a\":3,\"b\":1}");
    }

    [Fact]
    public void WriterEscapesLikeTheGenerator()
    {
        var node = JNode.Object().Set("k", JNode.String("a\"b\\c\nd\re\tf\u0001g\u007fh\u2028i é"));

        JsonTextWriter.Serialize(node, compact: true, sortKeys: false).Should().Be(
            "{\"k\":\"a\\\"b\\\\c\\nd\\re\\tf\\u0001g\\u007fh\\u2028i é\"}");
    }
}
