using System.Text.Encodings.Web;
using System.Text.Json;

namespace Oproto.Cedar.SourceGenerator.UnitTests;

/// <summary>C# test sources shared by the test classes.</summary>
internal static class Sources
{
    /// <summary>
    /// The Invoice sample without actions and policies. The golden files Golden/invoice.* hold the expected output.
    /// The example project in examples/Oproto.Cedar.Examples/Billing.cs adds stubs, actions and policies to these types,
    /// and the golden files Golden/example.* hold its expected output.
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

    /// <summary>Two stubs, an entity and a record whose names are C# keywords, and plain ones. The type name constants must escape the keywords.</summary>
    public const string TypeNamesProject = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        namespace Sample
        {
            [CedarExternal("Identity::User")]
            public sealed class UserRef { }
            [CedarExternal("Identity::Group")]
            public sealed class GroupRef { }
            [CedarEntity]
            public class Invoice
            {
                [CedarAttribute] public string Number { get; set; } = "";
            }
            [CedarEntity]
            public class @event
            {
                [CedarAttribute] public string Name { get; set; } = "";
            }
            [CedarRecord]
            public class Address
            {
                [CedarAttribute] public string City { get; set; } = "";
            }
            [CedarRecord]
            public class @class
            {
                [CedarAttribute] public string Name { get; set; } = "";
            }
        }
        """;
    /// <summary>A project that declares one stub and nothing else.</summary>
    public const string OnlyStubs = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        namespace Sample
        {
            [CedarExternal("Identity::User")]
            public sealed class UserRef { }
        }
        """;
    // The types that the action samples refer to.
    private const string ActionSupport = """
        using Oproto.Cedar;

        [assembly: CedarNamespace("Billing")]

        namespace Sample
        {
            [CedarExternal("Identity::User")]
            public sealed class UserRef
            {
                [CedarAttribute] public string Department { get; set; } = "";
            }

            [CedarEntity]
            public class Invoice
            {
                [CedarAttribute] public string Number { get; set; } = "";
            }

            [CedarEntity]
            public class Report { }

            [CedarRecord]
            public class ApprovalContext
            {
                [CedarAttribute] public string Reason { get; set; } = "";
            }
        """;

    private const string ConstantActions = """

            [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
            public static class InvoiceActions
            {
                [CedarAction] public const string Read = "readInvoice";
                [CedarAction(Context = typeof(ApprovalContext))] public const string Approve = "approveInvoice";
                [CedarAction(Resource = typeof(Report))] public const string Export = "exportInvoices";
                public const string NotAnAction = "ignored";
            }
        """;

    private const string EnumActionsDeclaration = """

            [CedarActions(Principal = typeof(UserRef), Resource = typeof(Report))]
            public enum ReportAction
            {
                [CedarAction] View,
                [CedarAction(Context = typeof(ApprovalContext))] Archive,
                [CedarAction(Principal = typeof(Invoice), Resource = typeof(Invoice))] Print,
                NotAnAction,
            }
        """;

    private const string NoDefaultsActions = """

            [CedarActions]
            public static class AuditActions
            {
                [CedarAction] public const string Audit = "audit";
            }
        """;

    /// <summary>Constant-style actions: container defaults, a context, and a member that overrides the resource.</summary>
    public const string Actions = ActionSupport + ConstantActions + "\n    }\n";

    /// <summary>Enum-style actions: container defaults, a context, and a member that overrides both types.</summary>
    public const string EnumActions = ActionSupport + EnumActionsDeclaration + "\n    }\n";

    /// <summary>Both styles in one project, and a container without defaults, whose action gets empty type lists.</summary>
    public const string BothActionStyles = ActionSupport + ConstantActions + "\n" + EnumActionsDeclaration + "\n" + NoDefaultsActions + "\n    }\n";

    /// <summary>
    /// Actions with several principal and resource types: a container default listed in unsorted order, an action that replaces
    /// the resources by a plural with a duplicate, an action that replaces both sides by the singular properties, and an
    /// action that sets an empty array and keeps the container default.
    /// </summary>
    public const string MultiTypeActions = """
        using Oproto.Cedar;
        [assembly: CedarNamespace("Billing")]
        namespace Sample
        {
            [CedarExternal("Identity::User")]
            public sealed class UserRef
            {
                [CedarAttribute] public string Department { get; set; } = "";
            }
            [CedarExternal("Identity::Group")]
            public sealed class GroupRef { }
            [CedarEntity]
            public class Invoice
            {
                [CedarAttribute] public string Number { get; set; } = "";
            }
            [CedarEntity]
            public class Receipt { }
            [CedarEntity]
            public class Report { }
            [CedarActions(Principals = new[] { typeof(UserRef), typeof(GroupRef) }, Resources = new[] { typeof(Receipt), typeof(Invoice) })]
            public static class InvoiceActions
            {
                [CedarAction] public const string Read = "readInvoice";
                [CedarAction(Resources = new[] { typeof(Report), typeof(Invoice), typeof(Report) })] public const string Export = "exportInvoices";
                [CedarAction(Principal = typeof(GroupRef), Resource = typeof(Report))] public const string Print = "printInvoice";
                [CedarAction(Principals = new System.Type[0])] public const string Keep = "keepInvoice";
            }
        }
        """;
    /// <summary>
    /// Raw policies: a static policy, a template, a pinned name with a description, Windows line endings and a policy whose text
    /// holds characters that JSON has to escape.
    /// </summary>
    public const string RawPolicies = """"
        using Oproto.Cedar;

        [assembly: CedarNamespace("Billing")]

        namespace Sample
        {
            [CedarEntity]
            public class Invoice
            {
                [CedarAttribute] public string Number { get; set; } = "";
            }

            public static class InvoicePolicies
            {
                [CedarPolicy]
                public const string FinanceCanReadInvoices = """
                    permit (
                        principal in Identity::Group::"finance",
                        action == Billing::Action::"readInvoice",
                        resource is Billing::Invoice
                    );
                    """;

                [CedarPolicy(Name = "invoice-delegation", Description = "A template: the principal and the resource are linked later.")]
                public const string Delegation = """
                    permit (
                        principal == ?principal,
                        action == Billing::Action::"readInvoice",
                        resource == ?resource
                    );
                    """;

                [CedarPolicy]
                public const string WindowsLineEndings = "permit (principal, action, resource)\r\nwhen { true };\r\n";

                [CedarPolicy]
                public const string QuotedText = "forbid (principal, action, resource)\nwhen { resource.Number == \"a\\\\b\" };";
            }
        }
        """";

    // The types that the typed policy samples refer to: stubs of another project with a declared shape, a Long enum and a String
    // enum, a record for the billing address and one for the context of an action, an entity that uses all of them, and the actions.
    private const string TypedSupport = """
        using System;
        using System.Linq;
        using Oproto.Cedar;

        [assembly: CedarNamespace("Billing")]

        namespace Sample
        {
            [CedarExternal("Identity::User")]
            public sealed class UserRef
            {
                [CedarAttribute] public string Department { get; set; } = "";
                [CedarAttribute] public string[] Roles { get; set; } = Array.Empty<string>();
                [CedarAttribute] public long Level { get; set; }
            }

            [CedarExternal("Identity::Group")]
            public sealed class GroupRef { }

            [CedarExternal("Identity::Tenant")]
            public sealed class TenantRef { }

            [CedarEnum(CedarEnumRepresentation.String)]
            public enum InvoiceStatus { Draft, Sent, Paid }

            [CedarEnum(CedarEnumRepresentation.Long)]
            public enum Priority { Low = 1, High = 5 }

            [CedarRecord]
            public class BillingAddress
            {
                [CedarAttribute] public string City { get; set; } = "";
                [CedarAttribute] public string Country { get; set; } = "";
            }

            [CedarRecord]
            public class ApprovalContext
            {
                [CedarAttribute] public string Reason { get; set; } = "";
                [CedarAttribute] public bool MfaPresent { get; set; }
                [CedarAttribute] public long Attempts { get; set; }
            }

            [CedarEntity(MemberOf = typeof(TenantRef))]
            public class Invoice
            {
                [CedarAttribute] public string Number { get; set; } = "";
                [CedarAttribute] public long Quantity { get; set; }
                [CedarAttribute] public decimal Total { get; set; }
                [CedarAttribute] public InvoiceStatus Status { get; set; }
                [CedarAttribute] public Priority Priority { get; set; }
                [CedarAttribute] public string? Notes { get; set; }
                [CedarAttribute(Name = "ship-to")] public string? ShipTo { get; set; }
                [CedarAttribute] public string[] Tags { get; set; } = Array.Empty<string>();
                [CedarAttribute] public bool Locked { get; set; }
                [CedarAttribute] public BillingAddress BillTo { get; set; } = new();
                [CedarAttribute] public UserRef Owner { get; set; } = new();
            }

            [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
            public static class InvoiceActions
            {
                [CedarAction] public const string Read = "readInvoice";
                [CedarAction(Context = typeof(ApprovalContext))] public const string Approve = "approveInvoice";
            }

            [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
            public enum AdminAction
            {
                [CedarAction] Void,
            }
        """;

    private const string TypedPolicyMembers = """

            public static class InvoicePolicies
            {
                // A static property with an expression body, a pinned name and a description.
                [CedarPolicy(Name = "finance-can-read-invoices", Description = "Finance reads unpaid invoices.")]
                public static Policy FinanceCanRead => Policy.Permit(
                        principal: p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>("finance")),
                        action: a => a.Equals(InvoiceActions.Read),
                        resource: r => r.Is<Invoice>())
                    .When((p, r) => r.Status != InvoiceStatus.Paid);

                // A static property with an initializer.
                [CedarPolicy]
                public static Policy OwnerCanRead { get; } = Policy.Permit(
                        principal: p => p.Is<UserRef>(),
                        action: a => a.Equals(InvoiceActions.Read),
                        resource: r => r.Is<Invoice>())
                    .When((p, r) => p == r.Owner);

                // A static method, the context of the action, Contains, Long comparisons and an unless clause.
                [CedarPolicy]
                public static Policy ApproveWithMfa() => Policy.Permit(
                        principal: p => p.Is<UserRef>(),
                        action: a => a.Equals(InvoiceActions.Approve),
                        resource: r => r.Is<Invoice>())
                    .When<ApprovalContext>((p, r, c) => c.MfaPresent && c.Attempts < 3 && p.Roles.Contains("approver"))
                    .Unless((p, r) => r.Locked || Policy.Has(r.Notes) && r.Notes == "hold");

                // Forbid, an action that is an enum member, a Long enum and every ordering operator.
                [CedarPolicy]
                public static Policy NoVoidOfUrgentInvoices => Policy.Forbid(
                        principal: p => p.Any(),
                        action: a => a.Equals(AdminAction.Void),
                        resource: r => r.Is<Invoice>())
                    .When((p, r) => r.Priority >= Priority.High && r.Quantity > 0)
                    .When((p, r) => r.Quantity <= 100 || r.Quantity != 50 && r.Quantity == 7 && r.Quantity >= -1);

                // A path through a record, parentheses that Cedar needs, Has, an entity-valued attribute and a bare boolean.
                [CedarPolicy]
                public static Policy NotInOslo => Policy.Permit(
                        principal: p => p.Is<UserRef>(),
                        action: a => a.Equals(InvoiceActions.Read),
                        resource: r => r.Is<Invoice>())
                    .When((p, r) => !(r.BillTo.City == "Oslo" || r.BillTo.Country == "NO") && r.Tags.Contains("hold"))
                    .When((p, r) => (r.Locked || Policy.Has(r.Notes)) && p.Level >= 3 && !Policy.Has(r.ShipTo))
                    .When((p, r) => p.Department == r.Owner.Department)
                    .Unless((p, r) => !r.Locked);

                // An attribute with a name that Cedar cannot write after a dot, and a string that needs escapes.
                [CedarPolicy]
                public static Policy QuotedNames => Policy.Permit(
                        principal: p => p.Any(),
                        action: a => a.Equals(InvoiceActions.Read),
                        resource: r => r.Is<Invoice>())
                    .When((p, r) => Policy.Has(r.ShipTo) && r.ShipTo == "a\"b\\c\nd");

                // The scopes In, Equals and Any, and an entity as an operand.
                [CedarPolicy]
                public static Policy SpecificInvoice => Policy.Permit(
                        principal: p => p.In(Policy.Entity<GroupRef>("admins")),
                        action: a => a.Any(),
                        resource: r => r.Equals(Policy.Entity<Invoice>("inv-1")))
                    .When((p, r) => p == Policy.Entity<UserRef>("alice"));

                // The scope IsIn with a parent of another project, and a boolean constant.
                [CedarPolicy]
                public static Policy TenantInvoices => Policy.Permit(
                        principal: p => p.Any(),
                        action: a => a.Any(),
                        resource: r => r.IsIn<Invoice, TenantRef>(Policy.Entity<TenantRef>("acme")))
                    .When((p, r) => r.Locked == false || r.Status == InvoiceStatus.Draft);
            }
        """;

    /// <summary>
    /// Typed policies that use every allowed expression: both enum representations, Permit and Forbid, the property, initializer
    /// and method forms, the context of an action, and the scopes Any, Is, In, IsIn and Equals.
    /// </summary>
    public const string TypedPolicies = TypedSupport + TypedPolicyMembers + "\n    }\n";

    // Action sets: two actions that share the context ApprovalContext, an enum action, and policies that name several actions.
    private const string ActionSetMembers = """
            [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice), Context = typeof(ApprovalContext))]
            public static class ShippingActions
            {
                [CedarAction] public const string Cancel = "cancelShipment";
                [CedarAction] public const string Reroute = "rerouteShipment";
            }
            public static class ActionSetPolicies
            {
                // Constants, no context read.
                [CedarPolicy]
                public static Policy ReadOrApprove => Policy.Permit(
                        principal: p => p.Is<UserRef>(),
                        action: a => a.In(InvoiceActions.Read, InvoiceActions.Approve),
                        resource: r => r.Is<Invoice>());
                // Two actions with the same context: the context can be read.
                [CedarPolicy]
                public static Policy CancelOrReroute => Policy.Permit(
                        principal: p => p.Is<UserRef>(),
                        action: a => a.In(ShippingActions.Cancel, ShippingActions.Reroute),
                        resource: r => r.Is<Invoice>())
                    .When<ApprovalContext>((p, r, c) => c.MfaPresent);
                // A repeated action stays at its first position.
                [CedarPolicy]
                public static Policy CancelDeduped => Policy.Permit(
                        principal: p => p.Is<UserRef>(),
                        action: a => a.In(ShippingActions.Cancel, ShippingActions.Reroute, ShippingActions.Cancel),
                        resource: r => r.Is<Invoice>());
                // The order as written, not sorted.
                [CedarPolicy]
                public static Policy RerouteThenCancel => Policy.Forbid(
                        principal: p => p.Any(),
                        action: a => a.In(ShippingActions.Reroute, ShippingActions.Cancel),
                        resource: r => r.Is<Invoice>());
                // A constant and an enum member in one list.
                [CedarPolicy]
                public static Policy VoidOrRead => Policy.Permit(
                        principal: p => p.Is<UserRef>(),
                        action: a => a.In(AdminAction.Void, InvoiceActions.Read),
                        resource: r => r.Is<Invoice>());
                // One element is still a list.
                [CedarPolicy]
                public static Policy ReadOne => Policy.Permit(
                        principal: p => p.Any(),
                        action: a => a.In(InvoiceActions.Read),
                        resource: r => r.Any());
            }
        """;
    /// <summary>Typed policies that name several actions with <c>a.In(...)</c>. Golden/policies-action-sets.* hold the expected output.</summary>
    public const string ActionSetPolicySamples = TypedSupport + ActionSetMembers + "\n    }\n";

    /// <summary>
    /// A project that looks like the example project: the Invoice sample, stubs of an identity project, actions in both styles,
    /// a raw policy with a decimal comparison, a template, and typed policies as a property, a method and a Forbid.
    /// </summary>
    public const string ExamplePolicies = """"
        using System;
        using System.Collections.Generic;
        using Oproto.Cedar;

        [assembly: CedarNamespace("Billing")]

        namespace Oproto.Cedar.Examples;

        [CedarExternal("Identity::Tenant")]
        public sealed class TenantRef
        {
            [CedarAttribute] public string Plan { get; set; } = "";
        }

        [CedarExternal("Identity::User")]
        public sealed class UserRef
        {
            [CedarAttribute] public string Department { get; set; } = "";
            [CedarAttribute] public HashSet<string> Roles { get; set; } = new();
        }

        [CedarExternal("Identity::Group")]
        public sealed class GroupRef { }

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

        public abstract class CallerContext
        {
            [CedarAttribute] public string RequestId { get; set; } = "";
            [CedarAttribute] public bool MfaPresent { get; set; }
        }
        [CedarRecord]
        public class ReadContext : CallerContext { }
        [CedarRecord]
        public class RequestContext : CallerContext
        {
            [CedarAttribute] public string? ApprovalTicket { get; set; }
        }

        [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
        public static class InvoiceActions
        {
            [CedarAction(Context = typeof(ReadContext))] public const string Read = "readInvoice";
            [CedarAction(Context = typeof(RequestContext))] public const string Approve = "approveInvoice";
        }

        [CedarActions(Principal = typeof(UserRef), Resource = typeof(Invoice))]
        public enum InvoiceAdminAction
        {
            [CedarAction] Void,
        }

        public static class InvoicePolicies
        {
            [CedarPolicy(Description = "Tenant members read sent invoices.")]
            public const string TenantReadsSentInvoices = """
                permit (
                    principal is Identity::User,
                    action == Billing::Action::"readInvoice",
                    resource is Billing::Invoice
                )
                when {
                    resource.Status == "Sent" &&
                    resource.Total.greaterThan(decimal("0.0")) &&
                    resource in Identity::Tenant::"acme"
                };
                """;

            [CedarPolicy]
            public const string DelegatedRead = """
                permit (
                    principal == ?principal,
                    action == Billing::Action::"readInvoice",
                    resource == ?resource
                );
                """;

            [CedarPolicy(Name = "finance-can-read-invoices")]
            public static Policy FinanceCanReadInvoices => Policy.Permit(
                    principal: p => p.IsIn<UserRef, GroupRef>(Policy.Entity<GroupRef>("finance")),
                    action: a => a.Equals(InvoiceActions.Read),
                    resource: r => r.Is<Invoice>())
                .When((p, r) => r.Status != InvoiceStatus.Paid);

            [CedarPolicy]
            public static Policy ApproversNeedMfa() => Policy.Permit(
                    principal: p => p.Is<UserRef>(),
                    action: a => a.Equals(InvoiceActions.Approve),
                    resource: r => r.Is<Invoice>())
                .When<RequestContext>((p, r, c) => p.Roles.Contains("approver") && c.MfaPresent);

            [CedarPolicy]
            public static Policy NobodyVoidsPaidInvoices => Policy.Forbid(
                    principal: p => p.Any(),
                    action: a => a.Equals(InvoiceAdminAction.Void),
                    resource: r => r.Is<Invoice>())
                .When((p, r) => r.Status == InvoiceStatus.Paid);
        }
        """";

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
