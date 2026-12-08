using KungFood.Domain.Imports;

namespace KungFood.DataSources.RecipePages;

/// <summary>Collects steps in the order a page gives them; steps outside a named section share an unnamed one. Tips are kept apart as notes.</summary>
internal sealed class StepSectionsBuilder
{
    private readonly List<string?> names = [];
    private readonly List<List<string>> sections = [];
    private List<string>? current;

    public List<string> Notes { get; } = [];

    public void BeginSection(string? name)
    {
        current = [];
        names.Add(name);
        sections.Add(current);
    }

    public void EndSection() => current = null;

    public void Add(string step)
    {
        if (current is null)
            BeginSection(null);
        current!.Add(step);
    }

    public IReadOnlyList<ExtractedStepSection> Build() =>
        [
            .. sections
                .Select((steps, i) => new ExtractedStepSection(names[i], steps))
                .Where(section => section.Steps.Count > 0),
        ];
}
