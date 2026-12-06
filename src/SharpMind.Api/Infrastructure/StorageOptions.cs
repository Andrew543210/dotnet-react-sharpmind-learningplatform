namespace SharpMind.Api.Infrastructure;

public sealed class MediaOptions
{
    public string? RootPath { get; set; }
}

public static class Storage
{
    // Outside Development and Testing the app may run in a container, where a default folder inside the image is lost
    // on every update, so both storage paths must be set explicitly and the server refuses to start without them.
    public static bool NeedsDurablePaths(IHostEnvironment environment) => !environment.IsLocal();

    private static string? DefaultRoot(IHostEnvironment environment) =>
        NeedsDurablePaths(environment) ? null : Path.Combine(environment.ContentRootPath, "data", "media");

    public static IServiceCollection AddStorage(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<MediaOptions>().Bind(configuration.GetSection("Media"))
            // Validation runs after this, so the default folder is filled in only where it is allowed.
            .PostConfigure(o => o.RootPath = string.IsNullOrWhiteSpace(o.RootPath) ? DefaultRoot(environment) : Path.GetFullPath(o.RootPath))
            .Validate(o => o.RootPath is not null, "Set Media__RootPath to a durable directory for uploaded media.")
            .ValidateOnStart();
        services.AddSingleton<IMediaStorage, FileMediaStorage>();
        return services;
    }
}
