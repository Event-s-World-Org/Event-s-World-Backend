namespace EventsWorld.Modules.Files.Contracts;

/// <summary>
/// Business purpose of a stored file. Determines bucket visibility (public vs private),
/// allowed real MIME types, key prefix and retention period.
/// </summary>
public enum FilePurpose
{
    EventCover = 1,
    PaymentQr = 2,
    PaymentVoucher = 3,
    RefundProof = 4
}
