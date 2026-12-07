namespace KungFood.Specs.Example;

public sealed class InMemoryNoteBoard : INoteBoard
{
    private readonly List<string> _notes = [];

    public IReadOnlyList<string> Notes => _notes;

    public Task<IReadOnlyList<string>> NotesAsync() => Task.FromResult<IReadOnlyList<string>>([.. _notes]);

    public Task AddAsync(string text)
    {
        _notes.Add(text);
        return Task.CompletedTask;
    }
}
