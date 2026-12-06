using Microsoft.Extensions.Options;

namespace SharpMind.Api.Infrastructure;

// Where uploaded files live; the database keeps only their records.
public interface IMediaStorage
{
    // Writes the already read header and the rest of the upload; fails if the file exists.
    Task Save(Guid id, ReadOnlyMemory<byte> header, Stream rest, CancellationToken cancellationToken);
    // Called once no record points to the file, so one that cannot be removed now is only logged as an orphan.
    void Delete(Guid id);
}

public sealed class FileMediaStorage(IOptions<MediaOptions> options, ILogger<FileMediaStorage> logger) : IMediaStorage
{
    private string PathOf(Guid id) => Path.Combine(options.Value.RootPath!, id.ToString("N"));

    public async Task Save(Guid id, ReadOnlyMemory<byte> header, Stream rest, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(options.Value.RootPath!);
        await using var output = new FileStream(PathOf(id), FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        await output.WriteAsync(header, cancellationToken);
        await rest.CopyToAsync(output, cancellationToken);
    }

    public void Delete(Guid id)
    {
        try { File.Delete(PathOf(id)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.MediaFileKept(ex, id); }
    }
}
