namespace KungFood.SampleData.Filling;

/// <summary>What one section added and what was already there.</summary>
public sealed class Tally(string section)
{
    public int Added { get; private set; }

    public int Kept { get; private set; }

    public void CountAdded()
    {
        if (++Added % 100 == 0)
            Console.WriteLine($"{section}: {Added} added so far");
    }

    public void CountKept() => Kept++;

    public void Print() => Console.WriteLine($"{section}: {Added} added, {Kept} already there");
}
