namespace SharpMind.Api.Infrastructure;

public static class Storage
{
    // Outside Development and Testing the app may run in a container, where a default folder inside the image is lost
    // on every update, so the path must be set explicitly and the server refuses to start without it.
    public static bool NeedsDurablePaths(IHostEnvironment environment) => !environment.IsLocal();
}
