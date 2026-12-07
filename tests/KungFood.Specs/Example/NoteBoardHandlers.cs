using Wolverine.Attributes;

namespace KungFood.Specs.Example;

[WolverineHandler]
public static class NoteBoardHandlers
{
    public const int Capacity = 3;

    public static async Task<PinOutcome> Handle(PinNote command, INoteBoard board)
    {
        if (string.IsNullOrWhiteSpace(command.Text))
            return PinOutcome.TextIsBlank;

        if ((await board.NotesAsync()).Count >= Capacity)
            return PinOutcome.BoardIsFull;

        await board.AddAsync(command.Text.Trim());
        return PinOutcome.Pinned;
    }

    public static async Task<PinnedNotes> Handle(ListNotes query, INoteBoard board) =>
        new(await board.NotesAsync());
}
