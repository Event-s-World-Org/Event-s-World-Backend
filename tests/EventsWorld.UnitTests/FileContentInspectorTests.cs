using System.Security.Cryptography;
using EventsWorld.Modules.Files.Application;
using EventsWorld.Modules.Files.Contracts;
using EventsWorld.Modules.Files.Domain;
using EventsWorld.Shared.Kernel.Results;

namespace EventsWorld.UnitTests;

public sealed class FileContentInspectorTests
{
    private static readonly byte[] MinimalJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
    private static readonly byte[] MinimalPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];
    private static readonly byte[] MinimalPdf = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();
    private static readonly byte[] WindowsExecutable = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00]; // "MZ"

    [Fact]
    public async Task InspectAsync_ExecutableDisguisedAsJpg_ShouldReturnUnsupportedMediaType()
    {
        Assert.True(FilePurposePolicy.TryGet(FilePurpose.EventCover, out var policy));
        using var stream = new MemoryStream(WindowsExecutable);

        var result = await FileContentInspector.InspectAsync(stream, policy);

        Assert.True(result.IsFailure);
        Assert.Equal("files.invalid_file_type", result.Error.Code);
        Assert.Equal(ErrorType.UnsupportedMediaType, result.Error.Type);
    }

    [Theory]
    [InlineData(FilePurpose.EventCover)]
    [InlineData(FilePurpose.PaymentQr)]
    public async Task InspectAsync_PdfForImageOnlyPurpose_ShouldReturnUnsupportedMediaType(FilePurpose purpose)
    {
        Assert.True(FilePurposePolicy.TryGet(purpose, out var policy));
        using var stream = new MemoryStream(MinimalPdf);

        var result = await FileContentInspector.InspectAsync(stream, policy);

        Assert.True(result.IsFailure);
        Assert.Equal("files.invalid_file_type", result.Error.Code);
    }

    [Theory]
    [InlineData(FilePurpose.PaymentVoucher)]
    [InlineData(FilePurpose.RefundProof)]
    public async Task InspectAsync_PdfForVoucherOrRefund_ShouldSucceedWithSha256(FilePurpose purpose)
    {
        Assert.True(FilePurposePolicy.TryGet(purpose, out var policy));
        using var stream = new MemoryStream(MinimalPdf);

        var result = await FileContentInspector.InspectAsync(stream, policy);

        Assert.True(result.IsSuccess);
        using var inspected = result.Value;
        Assert.Equal("application/pdf", inspected.ContentType);
        Assert.Equal("pdf", inspected.Extension);
        Assert.Equal(MinimalPdf.LongLength, inspected.SizeBytes);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(MinimalPdf)), inspected.Sha256);
    }

    [Fact]
    public async Task InspectAsync_ValidJpegAndPng_ShouldDetectRealTypeAndHash()
    {
        Assert.True(FilePurposePolicy.TryGet(FilePurpose.EventCover, out var policy));

        using var jpegStream = new MemoryStream(MinimalJpeg);
        var jpegResult = await FileContentInspector.InspectAsync(jpegStream, policy);
        Assert.True(jpegResult.IsSuccess);
        using var jpeg = jpegResult.Value;
        Assert.Equal("image/jpeg", jpeg.ContentType);
        Assert.Equal("jpg", jpeg.Extension);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(MinimalJpeg)), jpeg.Sha256);

        using var pngStream = new MemoryStream(MinimalPng);
        var pngResult = await FileContentInspector.InspectAsync(pngStream, policy);
        Assert.True(pngResult.IsSuccess);
        using var png = pngResult.Value;
        Assert.Equal("image/png", png.ContentType);
        Assert.Equal("png", png.Extension);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(MinimalPng)), png.Sha256);
    }

    [Fact]
    public async Task InspectAsync_EmptyStream_ShouldReturnEmptyFileError()
    {
        Assert.True(FilePurposePolicy.TryGet(FilePurpose.EventCover, out var policy));
        using var stream = new MemoryStream([]);

        var result = await FileContentInspector.InspectAsync(stream, policy);

        Assert.True(result.IsFailure);
        Assert.Equal("files.empty_file", result.Error.Code);
    }

    [Fact]
    public async Task InspectAsync_NonSeekableStreamLargerThan5Mb_ShouldStopReadingEarlyAndReturn413()
    {
        Assert.True(FilePurposePolicy.TryGet(FilePurpose.PaymentVoucher, out var policy));
        // Simulates a 50 MB upload stream; fails immediately if reader keeps draining past 6 MB.
        using var stream = new OversizedNonSeekableStream(
            header: MinimalPdf,
            declaredTotalBytes: 50L * 1024 * 1024,
            maxAllowedReadBytes: 6L * 1024 * 1024);

        var result = await FileContentInspector.InspectAsync(stream, policy);

        Assert.True(result.IsFailure);
        Assert.Equal("files.file_too_large", result.Error.Code);
        Assert.Equal(ErrorType.PayloadTooLarge, result.Error.Type);
        Assert.True(stream.TotalBytesRead < 6L * 1024 * 1024);
    }

    private sealed class OversizedNonSeekableStream(
        byte[] header,
        long declaredTotalBytes,
        long maxAllowedReadBytes) : Stream
    {
        public long TotalBytesRead { get; private set; }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (TotalBytesRead >= declaredTotalBytes)
            {
                return ValueTask.FromResult(0);
            }

            if (TotalBytesRead > maxAllowedReadBytes)
            {
                throw new InvalidOperationException("Inspector read too much data into memory before rejecting.");
            }

            var toCopy = (int)Math.Min(buffer.Length, declaredTotalBytes - TotalBytesRead);
            var span = buffer.Span[..toCopy];
            span.Clear();

            if (TotalBytesRead == 0)
            {
                var headerLen = Math.Min(header.Length, toCopy);
                header.AsSpan(0, headerLen).CopyTo(span);
            }

            TotalBytesRead += toCopy;
            return ValueTask.FromResult(toCopy);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
