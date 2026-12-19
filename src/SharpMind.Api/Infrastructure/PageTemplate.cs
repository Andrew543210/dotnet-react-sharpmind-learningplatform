namespace SharpMind.Api.Infrastructure;

// The built page of the client.
public sealed class PageTemplate(IWebHostEnvironment environment)
{
    // Null when the client is not built, as in development, where Vite serves it.
    public async Task<string?> Read(CancellationToken cancellationToken)
    {
        var file = environment.WebRootFileProvider.GetFileInfo("index.html");
        if (!file.Exists) return null;
        using var reader = new StreamReader(file.CreateReadStream());
        return await reader.ReadToEndAsync(cancellationToken);
    }
}
