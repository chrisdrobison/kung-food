namespace KungFood.Specs.Example;

public interface INoteBoard
{
    Task<IReadOnlyList<string>> NotesAsync();

    Task AddAsync(string text);
}
