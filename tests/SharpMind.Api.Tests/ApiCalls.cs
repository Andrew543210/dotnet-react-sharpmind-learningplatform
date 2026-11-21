using System.Net.Http.Json;
using System.Text.Json;

namespace SharpMind.Api.Tests;

// The requests and answers most tests share, so a test names only what it is about.
public static class ApiCalls
{
    public static Task<JsonElement> Json(this HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>();

    public static string? Text(this JsonElement json, string name) => json.GetProperty(name).GetString();
}
