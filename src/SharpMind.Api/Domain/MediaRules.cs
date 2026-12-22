using System.Buffers.Binary;
using System.Text;

namespace SharpMind.Api.Domain;

public static class MediaRules
{
    public const int MaxVideoBytes = 100 * 1024 * 1024;
    public const int MaxImageBytes = 5 * 1024 * 1024;
    // The largest video together with its captions, transcript and form fields.
    public const int MaxRequestBytes = 106_000_000;
    public const int MaxTitleLength = 160;
    public const int MinTranscriptLength = 40;
    public const int MaxTranscriptLength = 12_000;
    public const int MaxCaptionsBytes = 200 * 1024;
    public const int MaxCaptionsLength = 200_000;
    public const int MaxFilesPerCourse = 100;
    // Enough of a file to recognise every accepted format.
    public const int HeaderBytes = 64;
    public static readonly string[] ContentTypes = ["image/png", "image/jpeg", "image/webp", "video/mp4", "video/webm"];

    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly byte[] JpegSignature = [255, 216, 255];
    private static readonly byte[] EbmlSignature = [26, 69, 223, 163];
    private static readonly string[] Mp4Brands = ["isom", "iso2", "iso4", "iso5", "iso6", "mp41", "mp42", "avc1", "M4V ", "dash"];

    public static bool IsVideo(string contentType) => contentType.StartsWith("video/", StringComparison.Ordinal);

    // The type comes from the content itself, never from the name or header the browser sent; null when it is not accepted.
    public static string? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(PngSignature)) return "image/png";
        if (header.StartsWith(JpegSignature)) return "image/jpeg";
        if (header.Length >= 12 && header.StartsWith("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8)) return "image/webp";
        if (IsMp4(header)) return "video/mp4";
        // Matroska shares the EBML magic number; WebM declares the "webm" DocType in the EBML header.
        if (header.StartsWith(EbmlSignature) && header.IndexOf("webm"u8) > EbmlSignature.Length) return "video/webm";
        return null;
    }

    // ISO BMFF also carries HEIC/AVIF images and QuickTime files, so only MP4 major brands are accepted.
    private static bool IsMp4(ReadOnlySpan<byte> header)
    {
        if (header.Length < 16 || !header.Slice(4, 4).SequenceEqual("ftyp"u8)) return false;
        var size = BinaryPrimitives.ReadUInt32BigEndian(header);
        return size >= 16 && size % 4 == 0 && Mp4Brands.Contains(Encoding.ASCII.GetString(header.Slice(8, 4)));
    }
}
