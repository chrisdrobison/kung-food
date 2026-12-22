using System.Reflection;
using System.Text.RegularExpressions;
using KungFood.Application.Households;
using KungFood.Domain.Households;
using KungFood.Interactors;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Architecture.Tests;

/// <summary>Every query, command and port method is household-scoped or allow-listed with a reason.</summary>
public partial class HouseholdScopeRules
{
    private const string CallerOwner = "src/KungFood.Interactors/Households/";

    [GeneratedRegex(@"\bnew\s+Caller\s*\(")]
    private static partial Regex MatchCallerConstruction();

    private const string AllowListFile =
        "tests/KungFood.Architecture.Tests/HouseholdScopeAllowList.cs";

    private sealed record UnscopedMessage(Guid Id);

    private sealed record ScopedMessage(Caller Caller) : IHouseholdScoped;

    private sealed record ExemptMessage(Guid AccountId);

    private interface IUnscopedPort
    {
        Task<string?> FindAsync(Guid id);
    }

    private interface IScopedPort
    {
        Task<string?> FindAsync(Guid householdId, Guid id);
    }

    private interface IExemptPort
    {
        Task<string?> FindAsync(Guid id);
    }

    private interface IPortWithAnExemptMethod
    {
        Task<string?> FindAsync(Guid id);
    }

    private static readonly IReadOnlyDictionary<Type, string> SampleMessages = new Dictionary<
        Type,
        string
    >
    {
        [typeof(ExemptMessage)] = "A sample that works across households.",
    };

    private static readonly IReadOnlyList<PortExemption> SamplePorts =
    [
        new(typeof(IExemptPort), null, "A sample port that works across households."),
        new(
            typeof(IPortWithAnExemptMethod),
            nameof(IPortWithAnExemptMethod.FindAsync),
            "A sample method that works across households."
        ),
    ];

    [Test]
    public async Task The_scan_finds_the_handled_messages_and_the_ports()
    {
        var messages = FindHandledMessages();

        await Assert
            .That(messages)
            .Contains(typeof(GetHousehold))
            .Because(
                "the handler scan found no household message; the rules below would pass on nothing."
            );
        await Assert.That(messages.Count).IsGreaterThan(8);
        await Assert.That(FindPorts()).Contains(typeof(IHouseholdRepository));
        await Assert.That(FindPorts().Count).IsGreaterThan(1);
    }

    [Test]
    public async Task The_scan_tells_an_unscoped_message_or_port_method_from_a_scoped_one()
    {
        await Assert
            .That(
                FindUnscopedMessages(
                    [typeof(UnscopedMessage), typeof(ScopedMessage), typeof(ExemptMessage)],
                    SampleMessages
                )
            )
            .IsEquivalentTo([typeof(UnscopedMessage).Name]);
        await Assert
            .That(
                FindUnscopedPortMethods(
                    [
                        typeof(IUnscopedPort),
                        typeof(IScopedPort),
                        typeof(IExemptPort),
                        typeof(IPortWithAnExemptMethod),
                    ],
                    SamplePorts
                )
            )
            .IsEquivalentTo([$"{nameof(IUnscopedPort)}.{nameof(IUnscopedPort.FindAsync)}"]);
    }

    [Test]
    public async Task The_scan_tells_a_stale_or_blank_allow_list_entry_from_a_good_one()
    {
        var messages = new Dictionary<Type, string>
        {
            [typeof(ExemptMessage)] = "A sample that works across households.",
            [typeof(ScopedMessage)] = "Is scoped, so it needs no entry.",
            [typeof(UnscopedMessage)] = " ",
        };
        var ports = new PortExemption[]
        {
            new(typeof(IExemptPort), null, "Fine."),
            new(typeof(IScopedPort), null, "Every method is scoped."),
            new(typeof(IScopedPort), nameof(IScopedPort.FindAsync), "Takes the household id."),
            new(typeof(IUnscopedPort), "Renamed", "No such method."),
            new(typeof(IUnscopedPort), nameof(IUnscopedPort.FindAsync), ""),
        };

        await Assert
            .That(
                FindStaleMessageEntries(
                    messages,
                    [typeof(ExemptMessage), typeof(ScopedMessage), typeof(UnscopedMessage)]
                )
            )
            .IsEquivalentTo([typeof(ScopedMessage).Name]);
        await Assert
            .That(FindStalePortEntries(ports))
            .IsEquivalentTo([
                nameof(IScopedPort),
                $"{nameof(IScopedPort)}.{nameof(IScopedPort.FindAsync)}",
                $"{nameof(IUnscopedPort)}.Renamed",
            ]);
        await Assert
            .That(FindBlankReasons(messages, ports))
            .IsEquivalentTo([
                typeof(UnscopedMessage).Name,
                $"{nameof(IUnscopedPort)}.{nameof(IUnscopedPort.FindAsync)}",
            ]);
    }

    [Test]
    public async Task Every_command_and_query_acts_in_a_household_or_is_in_the_allow_list()
    {
        await Assert
            .That(FindUnscopedMessages(FindHandledMessages(), HouseholdScopeAllowList.Messages))
            .IsEmpty()
            .Because(
                "scope the message with a Caller (implement IHouseholdScoped; a transport gets the Caller from ResolveCaller), "
                    + $"or add it to {AllowListFile} with a reason. See doc/decisions/0007-household-scoping.md."
            );
    }

    [Test]
    public async Task Every_port_method_takes_the_household_id_or_is_in_the_allow_list()
    {
        await Assert
            .That(FindUnscopedPortMethods(FindPorts(), HouseholdScopeAllowList.Ports))
            .IsEmpty()
            .Because(
                "a port method over household data takes `Guid householdId` and treats another household's data as absent; "
                    + $"otherwise add it to {AllowListFile} with a reason. See doc/decisions/0007-household-scoping.md."
            );
    }

    [Test]
    public async Task Every_allow_list_entry_gives_a_reason()
    {
        await Assert
            .That(FindBlankReasons(HouseholdScopeAllowList.Messages, HouseholdScopeAllowList.Ports))
            .IsEmpty()
            .Because($"give each entry in {AllowListFile} a reason it works outside a household.");
    }

    [Test]
    public async Task Every_allow_list_entry_is_still_needed()
    {
        await Assert
            .That(FindStaleMessageEntries(HouseholdScopeAllowList.Messages, FindHandledMessages()))
            .IsEmpty()
            .Because(
                $"remove the entry from {AllowListFile}: the message is not handled, or it is household-scoped now."
            );
        await Assert
            .That(FindStalePortEntries(HouseholdScopeAllowList.Ports))
            .IsEmpty()
            .Because(
                $"remove or fix the entry in {AllowListFile}: the method no longer exists, or it takes householdId now."
            );
    }

    [Test]
    public async Task Only_the_household_handlers_make_a_Caller()
    {
        var makers = SourceTree
            .ReadCSharpFiles("src")
            .Where(file => MatchCallerConstruction().IsMatch(file.Text))
            .Select(file => file.Path)
            .ToList();

        await Assert
            .That(makers)
            .IsNotEmpty()
            .Because("no `new Caller(` found in src; the rule below would pass vacuously.");
        await Assert
            .That(makers.Where(path => !path.StartsWith(CallerOwner, StringComparison.Ordinal)))
            .IsEmpty()
            .Because(
                "a Caller is proof that the account is a member of the household. A transport gets one by sending ResolveCaller, never by constructing it."
            );
    }

    private static IReadOnlyList<Type> FindHandledMessages() =>
        [
            .. typeof(InteractorServices)
                .Assembly.GetTypes()
                .Where(type => type.GetCustomAttribute<WolverineHandlerAttribute>() is not null)
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
                .Where(method => method.Name == "Handle")
                .Select(method => method.GetParameters()[0].ParameterType)
                .Distinct(),
        ];

    private static IReadOnlyList<Type> FindPorts() =>
        [.. typeof(IHouseholdRepository).Assembly.GetTypes().Where(type => type.IsInterface)];

    private static IEnumerable<string> FindUnscopedMessages(
        IEnumerable<Type> messages,
        IReadOnlyDictionary<Type, string> allowed
    ) =>
        messages
            .Where(message =>
                !typeof(IHouseholdScoped).IsAssignableFrom(message) && !allowed.ContainsKey(message)
            )
            .Select(message => message.Name);

    private static IEnumerable<string> FindUnscopedPortMethods(
        IEnumerable<Type> ports,
        IReadOnlyList<PortExemption> allowed
    ) =>
        ports
            .Where(port => !allowed.Any(entry => entry.Port == port && entry.Member is null))
            .SelectMany(port => port.GetMethods().Select(method => (port, method)))
            .Where(entry =>
                !TakesHouseholdId(entry.method)
                && !allowed.Any(exempt =>
                    exempt.Port == entry.port && exempt.Member == entry.method.Name
                )
            )
            .Select(entry => $"{entry.port.Name}.{entry.method.Name}");

    private static IEnumerable<string> FindStaleMessageEntries(
        IReadOnlyDictionary<Type, string> allowed,
        IReadOnlyCollection<Type> handled
    ) =>
        allowed
            .Keys.Where(message =>
                typeof(IHouseholdScoped).IsAssignableFrom(message) || !handled.Contains(message)
            )
            .Select(message => message.Name);

    private static IEnumerable<string> FindStalePortEntries(IReadOnlyList<PortExemption> allowed) =>
        allowed
            .Where(entry =>
                entry.Member is null
                    ? entry.Port.GetMethods().All(TakesHouseholdId)
                    : entry.Port.GetMethod(entry.Member) is not { } method
                        || TakesHouseholdId(method)
            )
            .Select(entry =>
                entry.Member is null ? entry.Port.Name : $"{entry.Port.Name}.{entry.Member}"
            );

    private static IEnumerable<string> FindBlankReasons(
        IReadOnlyDictionary<Type, string> messages,
        IReadOnlyList<PortExemption> ports
    ) =>
        messages
            .Where(entry => string.IsNullOrWhiteSpace(entry.Value))
            .Select(entry => entry.Key.Name)
            .Concat(
                ports
                    .Where(entry => string.IsNullOrWhiteSpace(entry.Reason))
                    .Select(entry =>
                        entry.Member is null ? entry.Port.Name : $"{entry.Port.Name}.{entry.Member}"
                    )
            );

    private static bool TakesHouseholdId(MethodInfo method) =>
        method.GetParameters().Any(p => p.ParameterType == typeof(Guid) && p.Name == "householdId");
}
