namespace KungFood.Specs.Example;

public record PinNote(string Text);

public enum PinOutcome
{
    Pinned,
    TextIsBlank,
    BoardIsFull,
}

public interface INoteBoard
{
    Task<IReadOnlyList<string>> NotesAsync();

    Task AddAsync(string text);
}

public static class PinNoteHandler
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
}
