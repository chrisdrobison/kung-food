using System.Reflection;
using System.Text.RegularExpressions;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Interactors;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Architecture.Tests;

// Every query and command is scoped to a household. A message carries a Caller, a port method takes the
// household id, or each says why it works outside one. A new message or port method is unscoped until it does.
public partial class HouseholdScopeRules
{
    private const string CallerOwner = "src/KungFood.Interactors/Households/";

    [GeneratedRegex(@"\bnew\s+Caller\s*\(")]
    private static partial Regex CallerConstruction();

    private sealed record UnscopedMessage(Guid Id);

    private sealed record ScopedMessage(Caller Caller) : IHouseholdScoped;

    [OutsideHousehold("A sample that works across households.")]
    private sealed record ExemptMessage(Guid AccountId);

    private interface IUnscopedPort
    {
        Task<string?> FindAsync(Guid id);
    }

    private interface IScopedPort
    {
        Task<string?> FindAsync(Guid householdId, Guid id);
    }

    [OutsideHousehold("A sample port that works across households.")]
    private interface IExemptPort
    {
        Task<string?> FindAsync(Guid id);
    }

    private interface IPortWithAnExemptMethod
    {
        [OutsideHousehold("A sample method that works across households.")]
        Task<string?> FindAsync(Guid id);
    }

    [Test]
    public async Task The_scan_finds_the_handled_messages_and_the_ports()
    {
        var messages = HandledMessages();

        await Assert.That(messages).Contains(typeof(GetHousehold)).Because("the handler scan found no household message; the rules below would pass on nothing.");
        await Assert.That(messages.Count).IsGreaterThan(8);
        await Assert.That(Ports()).Contains(typeof(IHouseholdRepository));
        await Assert.That(Ports().Count).IsGreaterThan(1);
    }

    [Test]
    public async Task The_scan_tells_an_unscoped_message_or_port_method_from_a_scoped_one()
    {
        await Assert.That(UnscopedMessages([typeof(UnscopedMessage), typeof(ScopedMessage), typeof(ExemptMessage)]))
            .IsEquivalentTo([typeof(UnscopedMessage).Name]);
        await Assert.That(UnscopedPortMethods([typeof(IUnscopedPort), typeof(IScopedPort), typeof(IExemptPort), typeof(IPortWithAnExemptMethod)]))
            .IsEquivalentTo([$"{nameof(IUnscopedPort)}.{nameof(IUnscopedPort.FindAsync)}"]);
    }

    [Test]
    public async Task Every_command_and_query_acts_in_a_household_or_says_why_it_does_not()
    {
        await Assert.That(UnscopedMessages(HandledMessages())).IsEmpty()
            .Because("a message must implement IHouseholdScoped, carrying the Caller a transport got from ResolveCaller, "
                + "or carry [OutsideHousehold(\"why\")]. See doc/decisions/0007-household-scoping.md.");
    }

    [Test]
    public async Task Every_port_method_takes_the_household_id_or_says_why_it_does_not()
    {
        await Assert.That(UnscopedPortMethods(Ports())).IsEmpty()
            .Because("a port method over household data takes `Guid householdId` and treats another household's data as absent; "
                + "otherwise the method or its port carries [OutsideHousehold(\"why\")]. See doc/decisions/0007-household-scoping.md.");
    }

    [Test]
    public async Task Every_exemption_gives_a_reason()
    {
        var blank = HandledMessages().Cast<MemberInfo>()
            .Concat(Ports())
            .Concat(Ports().SelectMany(p => p.GetMethods()))
            .Where(member => member.GetCustomAttribute<OutsideHouseholdAttribute>() is { } exempt && string.IsNullOrWhiteSpace(exempt.Reason))
            .Select(member => member.Name);

        await Assert.That(blank).IsEmpty();
    }

    [Test]
    public async Task Only_the_household_handlers_make_a_Caller()
    {
        var makers = SourceTree.CSharpFiles("src")
            .Where(file => CallerConstruction().IsMatch(file.Text))
            .Select(file => file.Path)
            .ToList();

        await Assert.That(makers).IsNotEmpty().Because("no `new Caller(` found in src; the rule below would pass vacuously.");
        await Assert.That(makers.Where(path => !path.StartsWith(CallerOwner, StringComparison.Ordinal))).IsEmpty()
            .Because("a Caller is proof that the account is a member of the household. A transport gets one by sending ResolveCaller, never by constructing it.");
    }

    private static IReadOnlyList<Type> HandledMessages() =>
        [.. typeof(InteractorServices).Assembly.GetTypes()
            .Where(type => type.GetCustomAttribute<WolverineHandlerAttribute>() is not null)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(method => method.Name == "Handle")
            .Select(method => method.GetParameters()[0].ParameterType)
            .Distinct()];

    private static IReadOnlyList<Type> Ports() =>
        [.. typeof(IHouseholdRepository).Assembly.GetTypes().Where(type => type.IsInterface)];

    private static IEnumerable<string> UnscopedMessages(IEnumerable<Type> messages) =>
        messages
            .Where(message => !typeof(IHouseholdScoped).IsAssignableFrom(message)
                && message.GetCustomAttribute<OutsideHouseholdAttribute>() is null)
            .Select(message => message.Name);

    private static IEnumerable<string> UnscopedPortMethods(IEnumerable<Type> ports) =>
        ports
            .Where(port => port.GetCustomAttribute<OutsideHouseholdAttribute>() is null)
            .SelectMany(port => port.GetMethods().Select(method => (port, method)))
            .Where(entry => entry.method.GetCustomAttribute<OutsideHouseholdAttribute>() is null
                && !entry.method.GetParameters().Any(p => p.ParameterType == typeof(Guid) && p.Name == "householdId"))
            .Select(entry => $"{entry.port.Name}.{entry.method.Name}");
}
