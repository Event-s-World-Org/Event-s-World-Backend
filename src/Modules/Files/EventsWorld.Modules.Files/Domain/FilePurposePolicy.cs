using System.Collections.Frozen;
using EventsWorld.Modules.Files.Contracts;

namespace EventsWorld.Modules.Files.Domain;

internal enum FileBucketKind
{
    Public = 1,
    Private = 2
}

/// <summary>
/// Immutable storage and validation rules for a <see cref="FilePurpose"/>.
/// </summary>
internal sealed record FilePurposePolicy(
    FilePurpose Purpose,
    FileBucketKind BucketKind,
    string Prefix,
    FrozenSet<string> AllowedContentTypes,
    int? RetentionYears)
{
    public const string JpegContentType = "image/jpeg";
    public const string PngContentType = "image/png";
    public const string PdfContentType = "application/pdf";

    private static readonly FrozenSet<string> ImageTypes =
        new[] { JpegContentType, PngContentType }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> VoucherTypes =
        new[] { JpegContentType, PngContentType, PdfContentType }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<FilePurpose, FilePurposePolicy> Policies =
        new Dictionary<FilePurpose, FilePurposePolicy>
        {
            [FilePurpose.EventCover] = new(
                FilePurpose.EventCover,
                FileBucketKind.Public,
                "covers",
                ImageTypes,
                RetentionYears: null),

            [FilePurpose.PaymentQr] = new(
                FilePurpose.PaymentQr,
                FileBucketKind.Private,
                "payment-qrs",
                ImageTypes,
                RetentionYears: null),

            [FilePurpose.PaymentVoucher] = new(
                FilePurpose.PaymentVoucher,
                FileBucketKind.Private,
                "vouchers",
                VoucherTypes,
                RetentionYears: 5),

            [FilePurpose.RefundProof] = new(
                FilePurpose.RefundProof,
                FileBucketKind.Private,
                "refund-proofs",
                VoucherTypes,
                RetentionYears: 5),
        }.ToFrozenDictionary();

    public bool IsPublic => BucketKind == FileBucketKind.Public;

    public static bool TryGet(FilePurpose purpose, out FilePurposePolicy policy) =>
        Policies.TryGetValue(purpose, out policy!);

    public DateTimeOffset? ComputeRetainUntil(DateTimeOffset createdAt) =>
        RetentionYears is int years ? createdAt.AddYears(years) : null;

    public string BuildObjectKey(string extension)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);
        var normalizedExtension = extension.TrimStart('.').ToLowerInvariant();
        return $"{Prefix}/{Guid.NewGuid():N}.{normalizedExtension}";
    }

    public bool Allows(string contentType) => AllowedContentTypes.Contains(contentType);
}
