namespace SharpMind.Api.Infrastructure;

public static class Storage
{
    // Outside Development and Testing the app may run in a container, where a default folder inside the image is lost
    // on every update, so both storage paths must be set explicitly and the server refuses to start without them.
    public static bool NeedsDurablePaths(IHostEnvironment environment) => !environment.IsLocal();
}
