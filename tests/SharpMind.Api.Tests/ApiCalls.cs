using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SharpMind.Api.Tests;

// The requests and answers most tests share, so a test names only what it is about.
public static class ApiCalls
{
    public static Task<JsonElement> Json(this HttpResponseMessage response) => response.Content.ReadFromJsonAsync<JsonElement>();

    public static Task<JsonElement> GetJson(this HttpClient client, string path) => client.GetFromJsonAsync<JsonElement>(path);

    public static async Task<HttpStatusCode> Status(this Task<HttpResponseMessage> request) => (await request).StatusCode;

    public static async Task<JsonElement> Succeeds(this Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return response.StatusCode == HttpStatusCode.NoContent ? default : await response.Json();
    }

    public static int Number(this JsonElement json, string name) => json.GetProperty(name).GetInt32();

    public static string? Text(this JsonElement json, string name) => json.GetProperty(name).GetString();

    public static JsonElement[] Items(this JsonElement page) => [.. page.GetProperty("items").EnumerateArray()];
}
