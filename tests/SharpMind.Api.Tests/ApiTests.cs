using System.Net;

namespace SharpMind.Api.Tests;

public sealed class ApiTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task UnknownApiAddressesAnswerWithAProblemInsteadOfThePage()
    {
        using var client = f.CreateClient();
        var response = await client.GetAsync("/api/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Адресу API не знайдено.", (await response.Json()).Text("title"));
    }
}
