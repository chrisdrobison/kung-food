namespace KungFood.Kitchen.Tests;

public sealed record ParserFixtureRow(string Id, string Input, string Expected)
{
    public override string ToString() => Id;
}
