using System.Net.Http.Json;
using System.Text.Json;

namespace KungFood.Web.Tests;

/// <summary>Assertions on problem details responses.</summary>
internal static class ProblemAssertions
{
    /// <summary>Asserts the status and problem type of a refusal and returns its body.</summary>
    public static async Task<JsonElement> AssertProblem(
        HttpResponseMessage response,
        int status,
        string slug
    )
    {
        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
        return problem;
    }
}
