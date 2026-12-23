using KungFood.SampleData;
using KungFood.SampleData.Filling;
using KungFood.SampleData.Model;

try
{
    var address = LocalAddress.ReadAddress(
        args.FirstOrDefault() ?? Environment.GetEnvironmentVariable("KUNGFOOD_API_URL")
    );
    var sample = SampleSetReader.ReadFolder(Path.Combine(AppContext.BaseDirectory, "Data"));

    await SampleFiller.FillAsync(address, sample, DateOnly.FromDateTime(DateTime.Now));

    var emails = string.Join(" or ", sample.Households.Households.Select(h => h.Email));
    Console.WriteLine(
        $"Sign in as {emails}. The password is in tools/sample-data/Data/households.json."
    );
    return 0;
}
catch (Exception e)
    when (e is SampleDataException or HttpRequestException or IOException or TaskCanceledException)
{
    Console.Error.WriteLine($"Stopped. {e.Message}");
    return 1;
}
