using KungFood.SampleData;
using KungFood.SampleData.Filling;
using KungFood.SampleData.Generating;
using KungFood.SampleData.Model;

try
{
    var address = LocalAddress.ReadAddress(
        args.FirstOrDefault() ?? Environment.GetEnvironmentVariable("KUNGFOOD_API_URL")
    );
    var folder = Path.Combine(AppContext.BaseDirectory, "Data");
    var request = GenerationRequest.ReadEnvironment();
    var sample = request is null
        ? SampleSetReader.ReadFolder(folder)
        : LargeHouseholdGenerator.GenerateSet(
            SampleSetReader.ReadLargeHousehold(folder),
            request,
            Path.Combine(folder, "photos")
        );

    await SampleFiller.FillAsync(address, sample, DateOnly.FromDateTime(DateTime.Now));

    var emails = string.Join(" or ", sample.Households.Households.Select(h => h.Email));
    var file = request is null ? "households.json" : "large-household.json";
    Console.WriteLine($"Sign in as {emails}. The password is in tools/sample-data/Data/{file}.");
    return 0;
}
catch (Exception e)
    when (e is SampleDataException or HttpRequestException or IOException or TaskCanceledException)
{
    Console.Error.WriteLine($"Stopped. {e.Message}");
    return 1;
}
