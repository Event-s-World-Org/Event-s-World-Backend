using System.Buffers;
using System.Security.Cryptography;
using EventsWorld.Modules.Files.Domain;
using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.Modules.Files.Application;

internal sealed class InspectedFile(
    MemoryStream content,
    string contentType,
    string extension,
    long sizeBytes,
    string sha256) : IDisposable
{
    public Stream Content { get; } = content;

    public string ContentType { get; } = contentType;

    public string Extension { get; } = extension;

    public long SizeBytes { get; } = sizeBytes;

    public string Sha256 { get; } = sha256;

    public void Dispose() => Content.Dispose();
}

/// <summary>
/// Reads an upload stream once with a strict 5 MB ceiling, validates its real media type
/// using magic bytes (never trusting extensions or Content-Type headers), and computes SHA-256.
/// </summary>
internal static class FileContentInspector
{
    public const long MaxFileSizeBytes = 5L * 1024 * 1024;
    private const int ChunkSize = 81920;
    private const int MaxSignatureLength = 8;

    private static ReadOnlySpan<byte> JpegSignature => [0xFF, 0xD8, 0xFF];
    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static ReadOnlySpan<byte> PdfSignature => [0x25, 0x50, 0x44, 0x46, 0x2D]; // "%PDF-"

    public static async Task<Result<InspectedFile>> InspectAsync(
        Stream source,
        FilePurposePolicy policy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(policy);

        // Fail fast when a seekable stream already declares a length above 5 MB.
        if (source.CanSeek && source.Length - source.Position > MaxFileSizeBytes)
        {
            return FileErrors.FileTooLarge;
        }

        var buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);
        var header = new byte[MaxSignatureLength];
        MemoryStream? output = null;

        try
        {
            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            output = new MemoryStream();

            var headerBytesRead = 0;
            string? detectedContentType = null;
            string? detectedExtension = null;
            long totalBytes = 0;

            while (true)
            {
                var read = await source.ReadAsync(buffer.AsMemory(0, ChunkSize), cancellationToken)
                    .ConfigureAwait(false);

                if (read == 0)
                {
                    break;
                }

                totalBytes += read;
                if (totalBytes > MaxFileSizeBytes)
                {
                    output.Dispose();
                    output = null;
                    return FileErrors.FileTooLarge;
                }

                if (headerBytesRead < MaxSignatureLength)
                {
                    var bytesToCopy = Math.Min(read, MaxSignatureLength - headerBytesRead);
                    buffer.AsSpan(0, bytesToCopy).CopyTo(header.AsSpan(headerBytesRead, bytesToCopy));
                    headerBytesRead += bytesToCopy;

                    if (headerBytesRead >= MaxSignatureLength)
                    {
                        if (!TryDetectFileType(header.AsSpan(), out detectedContentType, out detectedExtension) ||
                            !policy.Allows(detectedContentType))
                        {
                            output.Dispose();
                            output = null;
                            return FileErrors.InvalidFileType;
                        }
                    }
                }

                hasher.AppendData(buffer, 0, read);
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken)
                    .ConfigureAwait(false);
            }

            if (totalBytes == 0)
            {
                output.Dispose();
                output = null;
                return FileErrors.EmptyFile;
            }

            if (detectedContentType is null || detectedExtension is null)
            {
                if (!TryDetectFileType(header.AsSpan(0, headerBytesRead), out detectedContentType, out detectedExtension) ||
                    !policy.Allows(detectedContentType))
                {
                    output.Dispose();
                    output = null;
                    return FileErrors.InvalidFileType;
                }
            }

            output.Position = 0;
            var sha256 = Convert.ToHexStringLower(hasher.GetHashAndReset());
            var result = new InspectedFile(output, detectedContentType, detectedExtension, totalBytes, sha256);
            output = null; // Ownership transferred to InspectedFile.
            return result;
        }
        finally
        {
            output?.Dispose();
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    internal static bool TryDetectFileType(
        ReadOnlySpan<byte> header,
        out string contentType,
        out string extension)
    {
        if (header.StartsWith(JpegSignature))
        {
            contentType = FilePurposePolicy.JpegContentType;
            extension = "jpg";
            return true;
        }

        if (header.StartsWith(PngSignature))
        {
            contentType = FilePurposePolicy.PngContentType;
            extension = "png";
            return true;
        }

        if (header.StartsWith(PdfSignature))
        {
            contentType = FilePurposePolicy.PdfContentType;
            extension = "pdf";
            return true;
        }

        contentType = string.Empty;
        extension = string.Empty;
        return false;
    }
}
