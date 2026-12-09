namespace Oproto.Cedar.UnitTests;

public class PolicyBuilderTests
{
    private sealed class User
    {
        public string Department { get; set; } = "";

        public string? Notes { get; set; }
    }

    private sealed class Group
    {
    }

    private sealed class Invoice
    {
        public long Total { get; set; }

        public string Status { get; set; } = "";

        public string[] Tags { get; set; } = [];
    }

    private sealed class Ctx
    {
        public string Ip { get; set; } = "";
    }

    private enum Op
    {
        Read,
        Write,
    }

    private const string ReadAction = "readInvoice";

    // The static property form of the plan: expression body, and an initializer.
    private static Policy ExpressionBodied => Policy.Permit(
        p => p.Is<User>(),
        a => a.Equals(ReadAction),
        r => r.Is<Invoice>());

    private static Policy Initialized { get; } = Policy.Forbid(
        p => p.Any(),
        a => a.Any(),
        r => r.Any());

    private static Policy FromMethod() => Policy.Permit(
        p => p.Is<User>(),
        a => a.Equals(Op.Write),
        r => r.Is<Invoice>());

    [Fact]
    public void ActionIn_AcceptsConstantsEnumMembersAndAMix()
    {
        var constants = Policy.Permit(p => p.Is<User>(), a => a.In(ReadAction, "writeInvoice"), r => r.Is<Invoice>());
        var members = Policy.Permit(p => p.Is<User>(), a => a.In(Op.Read, Op.Write), r => r.Is<Invoice>());
        var mixed = Policy.Permit(p => p.Is<User>(), a => a.In(ReadAction, Op.Write), r => r.Is<Invoice>());
        constants.Should().BeOfType<Policy<User, Invoice>>();
        members.Should().BeOfType<Policy<User, Invoice>>();
        mixed.Should().BeOfType<Policy<User, Invoice>>();
    }

    [Fact]
    public void Permit_InfersThePrincipalAndResourceTypesFromTheLambdas()
    {
        var policy = Policy.Permit(p => p.Is<User>(), a => a.Equals(ReadAction), r => r.Is<Invoice>());

        policy.Should().BeOfType<Policy<User, Invoice>>();
    }

    [Fact]
    public void Forbid_InfersTheTypesToo()
    {
        var policy = Policy.Forbid(p => p.IsIn<User, Group>(Policy.Entity<Group>("finance")), a => a.Any(), r => r.Equals(Policy.Entity<Invoice>("1")));

        policy.Should().BeOfType<Policy<User, Invoice>>();
    }

    [Fact]
    public void AnyAndIn_GiveObjectTypedScopes()
    {
        var any = Policy.Permit(p => p.Any(), a => a.Any(), r => r.Any());
        var member = Policy.Permit(p => p.In(Policy.Entity<Group>("finance")), a => a.Equals(Op.Read), r => r.Any());

        any.Should().BeOfType<Policy<object, object>>();
        member.Should().BeOfType<Policy<object, object>>();
    }

    [Fact]
    public void Conditions_CompileWithTwoAndThreeParameters_AndTypedMembers()
    {
        var policy = Policy.Permit(p => p.Is<User>(), a => a.Equals(ReadAction), r => r.Is<Invoice>())
            .When((p, r) => p.Department == "finance" && r.Total > 100 && !r.Tags.Contains("hold"))
            .When((p, r) => Policy.Has(r.Status) || Policy.Has(p.Notes))
            .Unless((p, r) => r.Status == "Paid")
            .When<Ctx>((p, r, c) => c.Ip == "10.0.0.1")
            .Unless<Ctx>((p, r, c) => c.Ip == "")
            .Unless((p, r) => p.Department == "x");

        policy.Should().BeOfType<Policy<User, Invoice>>();
    }

    [Fact]
    public void EachCall_ReturnsANewInstance()
    {
        var first = Policy.Permit(p => p.Any(), a => a.Any(), r => r.Any());
        var second = first.When((p, r) => true);

        second.Should().NotBeSameAs(first);
    }

    [Fact]
    public void StaticMembers_ReturnAPolicy()
    {
        ExpressionBodied.Should().BeAssignableTo<Policy>();
        Initialized.Should().BeAssignableTo<Policy>();
        FromMethod().Should().BeAssignableTo<Policy>();
    }

    [Fact]
    public void EntityRef_KeepsTheId()
    {
        Policy.Entity<Group>("finance").Id.Should().Be("finance");
    }

    [Fact]
    public void Has_ReturnsFalse_AndNothingThrows()
    {
        Policy.Has(new Invoice().Status).Should().BeFalse();

        var act = () => Policy.Permit<User, Invoice>(p => null!, a => null!, r => null!).When((p, r) => p.Department == r.Status);

        act.Should().NotThrow();
    }

    [Fact]
    public void Policy_CannotBeDerivedOutsideTheAssembly()
    {
        var constructors = typeof(Policy).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        constructors.Should().NotBeEmpty();
        constructors.Should().OnlyContain(constructor => constructor.IsAssembly);
        typeof(Policy).IsAbstract.Should().BeTrue();
        typeof(Policy<,>).IsSealed.Should().BeTrue();
    }

    [Fact]
    public void ScopeAndClauseTypes_HaveNoPublicConstructor()
    {
        foreach (var type in new[] { typeof(EntityScope), typeof(ActionScope), typeof(ActionClause), typeof(ScopeClause<>), typeof(EntityRef<>), typeof(Policy<,>) })
        {
            type.GetConstructors().Should().BeEmpty(type.Name);
        }
    }
}
