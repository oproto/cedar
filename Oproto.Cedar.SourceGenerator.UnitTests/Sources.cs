using System.Text.Encodings.Web;
using System.Text.Json;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>C# test sources shared by the test classes.</summary>
internal static class Sources
{
    /// <summary>
    /// The Invoice sample of the plan: the example project declares the same types in examples/Oproto.Cedar.Examples/Billing.cs,
    /// and the golden files Golden/invoice.* hold the expected output.
    /// </summary>
    public const string Invoice = """
        using System;
        using Oproto.Cedar;

        [assembly: CedarNamespace("Billing")]

        namespace Oproto.Cedar.Examples;

        [CedarExternal("Identity::Tenant")]
        public sealed class TenantRef
        {
            [CedarAttribute] public string Plan { get; set; } = "";
        }

        [CedarEntity(MemberOf = typeof(TenantRef))]
        public class Invoice
        {
            [CedarAttribute] public Guid Id { get; set; }
            [CedarAttribute] public decimal Total { get; set; }
            [CedarAttribute] public DateTimeOffset DueDate { get; set; }
            [CedarAttribute] public InvoiceStatus Status { get; set; }
            [CedarAttribute] public string? Notes { get; set; }
            [CedarAttribute] public string[] Tags { get; set; } = Array.Empty<string>();
            [CedarAttribute] public BillingAddress BillTo { get; set; } = new();
            public string CustomerTaxId { get; set; } = "";
        }

        [CedarEnum(CedarEnumRepresentation.String)]
        public enum InvoiceStatus { Draft, Sent, Paid }

        [CedarRecord]
        public class BillingAddress
        {
            [CedarAttribute] public string City { get; set; } = "";
            [CedarAttribute] public string Country { get; set; } = "";
        }
        """;

    /// <summary>Plain classes that become inline records: nested, optional, and as a set element.</summary>
    public const string InlineRecord = """
        using System.Collections.Generic;
        using Oproto.Cedar;

        [assembly: CedarNamespace("Shop")]

        namespace Sample
        {
            [CedarEntity]
            public class Order
            {
                [CedarAttribute] public string Number { get; set; } = "";
                [CedarAttribute] public ShippingAddress ShipTo { get; set; } = new();
                [CedarAttribute] public List<OrderLine> Lines { get; set; } = new();
                public string InternalNote { get; set; } = "";
            }

            public class ShippingAddress
            {
                [CedarAttribute] public string Street { get; set; } = "";
                [CedarAttribute] public string? Zip { get; set; }
                [CedarAttribute] public GeoPoint? Where { get; set; }
                public string Ignored { get; set; } = "";
            }

            public struct GeoPoint
            {
                [CedarAttribute] public long Lat { get; set; }
                [CedarAttribute] public long Lon { get; set; }
            }

            public class OrderLine
            {
                [CedarAttribute] public string Sku { get; set; } = "";
                [CedarAttribute] public int Quantity { get; set; }
            }
        }
        """;

    /// <summary>A stub that declares a shape, an entity-valued attribute that points at it, and a string-form MemberOf.</summary>
    public const string StubWithShape = """
        using System.Collections.Generic;
        using Oproto.Cedar;

        [assembly: CedarNamespace("Projects")]

        namespace Sample
        {
            [CedarExternal("Identity::User")]
            public sealed class UserRef
            {
                [CedarAttribute] public string Email { get; set; } = "";
                [CedarAttribute] public int? Level { get; set; }
                [CedarAttribute(Name = "roles")] public HashSet<string> Roles { get; set; } = new();
            }

            [CedarEntity(MemberOf = "Org::Team")]
            public class Project
            {
                [CedarAttribute] public UserRef Owner { get; set; } = new();
            }
        }
        """;

    private const string Usings = "using System;\nusing System.Collections.Generic;\nusing System.Net;\nusing Oproto.Cedar;\n";

    // Types that the tests refer to from the property under test.
    private const string Support = """
        [CedarEnum(CedarEnumRepresentation.String)] public enum Color { Red, Green }
        [CedarEnum(CedarEnumRepresentation.Long)] public enum Level { Low = 1, High = 2 }
        public enum Plain { A, B }
        [CedarEntity] public class Customer { }
        [CedarRecord] public class Address { [CedarAttribute] public string City { get; set; } = ""; }
        public class Money
        {
            [CedarAttribute] public decimal Amount { get; set; }
            [CedarAttribute] public string Currency { get; set; } = "";
        }
        [CedarExternal("Identity::Tenant")] public sealed class TenantRef { }
        public class Custom { }
        """;

    /// <summary>
    /// A project with the Cedar namespace <paramref name="cedarNamespace"/> (none when null), the support types above and
    /// an entity <c>Subject</c> with the given members.
    /// </summary>
    public static string Subject(string members, string? cedarNamespace = "T", string extraTypes = "")
    {
        var namespaceAttribute = cedarNamespace is null ? string.Empty : "[assembly: CedarNamespace(\"" + cedarNamespace + "\")]\n";
        return Usings
            + namespaceAttribute
            + "namespace System { public readonly struct Ulid { } }\n"
            + "namespace Sample\n{\n"
            + Support + "\n"
            + "[CedarEntity] public class Subject\n{\n" + members + "\n}\n"
            + extraTypes + "\n}\n";
    }

    /// <summary>A source without the support types, for tests that need full control of the declarations.</summary>
    public static string Bare(string body, string? cedarNamespace = "T")
    {
        var namespaceAttribute = cedarNamespace is null ? string.Empty : "[assembly: CedarNamespace(\"" + cedarNamespace + "\")]\n";
        return Usings + namespaceAttribute + body + "\n";
    }

    /// <summary>The attribute <paramref name="attribute"/> of the entity as compact JSON, for example <c>{"type":"String"}</c>.</summary>
    public static string EntityAttribute(string schemaJson, string cedarNamespace, string entity, string attribute)
    {
        using var document = JsonDocument.Parse(schemaJson);
        var element = document.RootElement
            .GetProperty(cedarNamespace)
            .GetProperty("entityTypes")
            .GetProperty(entity)
            .GetProperty("shape")
            .GetProperty("attributes")
            .GetProperty(attribute);
        return Compact(element);
    }

    public static string Compact(JsonElement element) =>
        JsonSerializer.Serialize(element, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}
