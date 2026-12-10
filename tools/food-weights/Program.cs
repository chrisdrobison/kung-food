using System.Text;
using KungFood.FoodWeights;

// dotnet run --project tools/food-weights -- <folder with the USDA SR Legacy csv files> [--mapping <file>] [--catalogue <file>] [--out <file>]
var folder = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
if (folder is null || !Directory.Exists(folder))
{
    Console.Error.WriteLine(
        "Usage: food-weights <folder with food.csv and food_portion.csv> [--mapping <file>] [--catalogue <file>] [--out <file>]"
    );
    return 2;
}

var foods = Locate("src/KungFood.Domain/Foods");
var mappingPath = Option("--mapping") ?? Path.Combine(foods, "food-usda.json");
var cataloguePath = Option("--catalogue") ?? Path.Combine(foods, "foods.json");
var outPath = Option("--out") ?? Path.Combine(foods, "food-weights.json");

try
{
    var result = WeightsBuilder.Build(
        folder,
        WeightsBuilder.ReadMapping(mappingPath),
        WeightsBuilder.ReadCatalogueIds(cataloguePath)
    );
    File.WriteAllText(outPath, result.Json, new UTF8Encoding(false));
    Console.Write(result.Report.Text());
    return 0;
}
catch (WeightsException failure)
{
    Console.Error.WriteLine(failure.Message);
    return 1;
}

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

static string Locate(string relative)
{
    for (
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        directory is not null;
        directory = directory.Parent
    )
        if (File.Exists(Path.Combine(directory.FullName, "KungFood.slnx")))
            return Path.Combine(directory.FullName, relative);
    return relative;
}
