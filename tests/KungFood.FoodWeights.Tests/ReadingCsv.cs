namespace KungFood.FoodWeights.Tests;

public class ReadingCsv
{
    [Test]
    public async Task Quoted_fields_keep_their_commas_doubled_quotes_and_line_breaks()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(
            path,
            "\"a\",\"b\"\r\n\"x, y\",\"say \"\"hi\"\"\"\r\n\"line\nbreak\",\"\"\r\n"
        );
        try
        {
            var rows = Csv.Read(path).ToList();

            await Assert.That(rows.Count).IsEqualTo(2);
            await Assert.That(rows[0]["a"]).IsEqualTo("x, y");
            await Assert.That(rows[0]["b"]).IsEqualTo("say \"hi\"");
            await Assert.That(rows[1]["a"]).IsEqualTo("line\nbreak");
            await Assert.That(rows[1]["b"]).IsEqualTo("");
        }
        finally
        {
            File.Delete(path);
        }
    }
}
