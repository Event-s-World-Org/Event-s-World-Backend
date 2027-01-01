using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Shared.Kernel.Domain;

namespace EventsWorld.Modules.Payments.Domain;

/// <summary>The payment an organizer or collaborator has just approved or collected.</summary>
/// <param name="EventId">The event that receives the money.</param>
/// <param name="RegistrationId">The registration being paid.</param>
/// <param name="PaymentSubmissionId">The payment attempt. Each attempt can be approved only once.</param>
/// <param name="Method">By QR or in cash.</param>
/// <param name="Amount">The amount charged, always positive.</param>
internal sealed record ApprovedPayment(
    Guid EventId,
    Guid RegistrationId,
    Guid PaymentSubmissionId,
    PaymentMethod Method,
    Money Amount);
