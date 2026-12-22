using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class CanonicalSourceAddresses
{
    [Test]
    [Arguments("https://recipes.example/pancakes", "https://recipes.example/pancakes")]
    [Arguments("HTTPS://Recipes.Example/pancakes", "https://recipes.example/pancakes")]
    [Arguments("http://recipes.example/pancakes", "https://recipes.example/pancakes")]
    [Arguments("https://www.recipes.example/pancakes", "https://recipes.example/pancakes")]
    [Arguments("https://recipes.example/pancakes#comments", "https://recipes.example/pancakes")]
    [Arguments("https://recipes.example:443/pancakes", "https://recipes.example/pancakes")]
    [Arguments("http://recipes.example:80/pancakes", "https://recipes.example/pancakes")]
    [Arguments("https://recipes.example/pancakes/", "https://recipes.example/pancakes")]
    [Arguments("https://recipes.example/", "https://recipes.example")]
    [Arguments("https://recipes.example", "https://recipes.example")]
    [Arguments("https://recipes.example/Pancakes", "https://recipes.example/Pancakes")]
    [Arguments("https://recipes.example:8443/pancakes", "https://recipes.example:8443/pancakes")]
    [Arguments(
        "https://recipes.example/pancakes?utm_source=news&utm_medium=email",
        "https://recipes.example/pancakes"
    )]
    [Arguments(
        "https://recipes.example/pancakes?fbclid=a&gclid=b&mc_cid=c&mc_eid=d&igshid=e&ref=f",
        "https://recipes.example/pancakes"
    )]
    [Arguments(
        "https://recipes.example/pancakes?UTM_Source=x&Ref=y",
        "https://recipes.example/pancakes"
    )]
    [Arguments(
        "https://recipes.example/pancakes?id=2&utm_campaign=x&page=1",
        "https://recipes.example/pancakes?id=2&page=1"
    )]
    [Arguments(
        "https://recipes.example/pancakes?page=1&id=2",
        "https://recipes.example/pancakes?id=2&page=1"
    )]
    [Arguments(
        "https://recipes.example/pancakes?reference=3",
        "https://recipes.example/pancakes?reference=3"
    )]
    public async Task Two_spellings_of_one_page_have_one_canonical_form(
        string given,
        string canonical
    )
    {
        await Assert.That(SourceUrls.Canonicalise(new Uri(given))).IsEqualTo(canonical);
    }

    [Test]
    [Arguments("https://recipes.example/pancakes", "https://recipes.example/waffles")]
    [Arguments("https://recipes.example/Pancakes", "https://recipes.example/pancakes")]
    [Arguments("https://recipes.example/pancakes?id=2", "https://recipes.example/pancakes?id=3")]
    [Arguments("https://recipes.example/pancakes", "https://other.example/pancakes")]
    [Arguments("https://recipes.example/pancakes", "https://blog.recipes.example/pancakes")]
    [Arguments("https://recipes.example:8443/pancakes", "https://recipes.example/pancakes")]
    public async Task Different_pages_keep_different_canonical_forms(string a, string b)
    {
        await Assert
            .That(SourceUrls.Canonicalise(new Uri(a)))
            .IsNotEqualTo(SourceUrls.Canonicalise(new Uri(b)));
    }
}
