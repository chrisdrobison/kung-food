using System.Text;
using KungFood.FoodWeights;

// dotnet run --project tools/food-weights -- <folder with the USDA SR Legacy csv files> [--mapping <file>] [--catalogue <file>] [--out <file>] [--nutrients-out <file>]
var folder = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
if (folder is null || !Directory.Exists(folder))
{
    Console.Error.WriteLine(
        "Usage: food-weights <folder with food.csv, food_portion.csv, nutrient.csv and food_nutrient.csv> [--mapping <file>] [--catalogue <file>] [--out <file>] [--nutrients-out <file>]"
    );
    return 2;
}

var data = Locate("src/KungFood.Domain/Data");
var mappingPath = Option("--mapping") ?? Path.Combine(data, "food-usda.json");
var cataloguePath = Option("--catalogue") ?? Path.Combine(data, "foods.json");
var outPath = Option("--out") ?? Path.Combine(data, "food-weights.json");
var nutrientsOutPath = Option("--nutrients-out") ?? Path.Combine(data, "food-nutrients.json");

try
{
    var mapping = WeightsBuilder.ReadMapping(mappingPath);
    var catalogue = WeightsBuilder.ReadCatalogueIds(cataloguePath);
    var result = WeightsBuilder.Build(folder, mapping, catalogue);
    var nutrients = NutrientsBuilder.Build(folder, mapping, catalogue);
    File.WriteAllText(outPath, result.Json, new UTF8Encoding(false));
    File.WriteAllText(nutrientsOutPath, nutrients.Json, new UTF8Encoding(false));
    Console.Write(result.Report.FormatText());
    Console.Write(nutrients.Report.FormatText());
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
