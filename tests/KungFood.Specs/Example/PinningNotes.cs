using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Specs.Example;

public class PinningNotes
{
    [Test]
    public async Task Pinning_a_note_puts_it_on_the_board()
    {
        await using var system = await StartAsync();

        var outcome = await system.Send<PinOutcome>(new PinNote("Buy oat milk"));

        await Assert.That(outcome).IsEqualTo(PinOutcome.Pinned);
        await Assert.That(system.Fake<InMemoryNoteBoard>().Notes).IsEquivalentTo(["Buy oat milk"]);
    }

    [Test]
    public async Task Pinning_a_blank_note_is_refused_and_leaves_the_board_empty()
    {
        await using var system = await StartAsync();

        var outcome = await system.Send<PinOutcome>(new PinNote("   "));

        await Assert.That(outcome).IsEqualTo(PinOutcome.TextIsBlank);
        await Assert.That(system.Fake<InMemoryNoteBoard>().Notes).IsEmpty();
    }

    [Test]
    public async Task Pinning_a_fourth_note_is_refused_because_the_board_holds_three()
    {
        await using var system = await StartAsync();
        foreach (var text in new[] { "One", "Two", "Three" })
            await system.Send<PinOutcome>(new PinNote(text));

        var outcome = await system.Send<PinOutcome>(new PinNote("Four"));

        await Assert.That(outcome).IsEqualTo(PinOutcome.BoardIsFull);
        await Assert.That(system.Fake<InMemoryNoteBoard>().Notes).IsEquivalentTo(["One", "Two", "Three"]);
    }

    [Test]
    public async Task Listing_the_notes_returns_what_was_pinned_in_order()
    {
        await using var system = await StartAsync();
        await system.Send<PinOutcome>(new PinNote("First"));
        await system.Send<PinOutcome>(new PinNote("  Second  "));

        var pinned = await system.Send<PinnedNotes>(new ListNotes());

        await Assert.That(pinned.Texts).IsEquivalentTo(["First", "Second"]);
    }

    private static Task<SpecSystem> StartAsync() =>
        SpecSystem.StartAsync(
            services =>
            {
                services.AddSingleton<InMemoryNoteBoard>();
                services.AddSingleton<INoteBoard>(sp => sp.GetRequiredService<InMemoryNoteBoard>());
            },
            typeof(PinNote).Assembly);
}
