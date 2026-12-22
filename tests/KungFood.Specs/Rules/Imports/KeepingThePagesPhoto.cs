using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class KeepingThePagesPhoto
{
    [Test]
    [Arguments("data:image/png;base64,AAAA")]
    [Arguments("ftp://recipes.example/p.jpg")]
    [Arguments("javascript:alert(1)")]
    [Arguments("https://user:secret@recipes.example/p.jpg")]
    public async Task An_image_address_that_is_not_plain_http_or_https_is_never_fetched(
        string address
    )
    {
        var page = new Uri("https://recipes.example/pancakes");

        await Assert.That(ImportImageRules.ResolveAddress(address, page)).IsNull();
    }
}
