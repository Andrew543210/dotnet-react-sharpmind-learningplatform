using System.Net;

namespace SharpMind.Api.Tests;

public sealed class ApiTests(ApiFixture f) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task UnknownApiAddressesAnswerWithAProblemInsteadOfThePage()
    {
        using var client = f.CreateClient();
        foreach (var response in new[] { await client.GetAsync("/api/does-not-exist"), await f.Send(client, "/api/courses/1/nothing-here") })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("Адресу API не знайдено.", (await response.Json()).Text("title"));
        }
    }
}
