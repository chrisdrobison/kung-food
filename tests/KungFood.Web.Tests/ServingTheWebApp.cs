namespace KungFood.Web.Tests;

public class ServingTheWebApp
{
    private const string IndexHtml = StubbedWebRootSite.IndexHtml;

    [Test]
    public async Task A_deep_link_to_a_route_gets_the_apps_index_page()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/some/route");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(IndexHtml);
    }

    [Test]
    public async Task The_site_root_gets_the_apps_index_page()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(IndexHtml);
    }

    [Test]
    public async Task A_deep_link_containing_a_dot_gets_the_apps_index_page()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/recipes/1.5-kg-bread");

        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(IndexHtml);
    }

    [Test]
    public async Task A_route_that_starts_like_the_public_pages_but_is_not_under_c_is_still_the_app()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/cookbooks/join");

        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(IndexHtml);
    }

    [Test]
    public async Task An_address_under_c_is_the_public_pages_and_never_the_apps_index_page()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/c/a/b/c/d");

        await Assert.That((int)response.StatusCode).IsEqualTo(404);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsNotEqualTo(IndexHtml);
    }

    [Test]
    public async Task Built_assets_are_served_as_files()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/assets/app.js");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("console.log('app');");
    }

    [Test]
    public async Task An_unknown_api_path_is_not_found_rather_than_the_index_page()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/api/nope");

        await Assert.That((int)response.StatusCode).IsEqualTo(404);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsNotEqualTo(IndexHtml);
    }

    [Test]
    public async Task Health_endpoints_are_still_served()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var health = await client.GetAsync("/health");
        var alive = await client.GetAsync("/alive");

        await Assert.That(await health.Content.ReadAsStringAsync()).IsEqualTo("Healthy");
        await Assert.That(await alive.Content.ReadAsStringAsync()).IsEqualTo("Healthy");
    }

    [Test]
    public async Task The_provider_list_answers_with_json()
    {
        using var site = new StubbedWebRootSite();
        using var client = site.CreateClient();

        var response = await client.GetAsync("/api/auth/providers");

        await Assert.That((int)response.StatusCode).IsEqualTo(200);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/json");
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("\"google\"");
    }
}
