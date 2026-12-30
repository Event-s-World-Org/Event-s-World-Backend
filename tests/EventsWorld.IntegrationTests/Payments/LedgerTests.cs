using EventsWorld.IntegrationTests.Infrastructure;
using EventsWorld.Modules.Payments.Application;
using EventsWorld.Modules.Payments.Contracts;
using EventsWorld.Modules.Payments.Domain;
using EventsWorld.Modules.Payments.Infrastructure.Persistence;
using EventsWorld.Shared.Infrastructure.Data;
using EventsWorld.Shared.Kernel.Domain;
using EventsWorld.Shared.Kernel.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace EventsWorld.IntegrationTests.Payments;

/// <summary>Recording and reading the ledger as the use cases will, on a real PostgreSQL.</summary>
[Collection(DatabaseTestGroup.Name)]
public sealed class LedgerTests(PostgresFixture database)
{
    private static readonly Guid Actor = Guid.CreateVersion7();

    [Fact]
    public async Task Balances_AddTheApprovals_AndSubtractTheReversals()
    {
        var eventId = Guid.CreateVersion7();
        var byQr = Payment(eventId, 120m, PaymentMethod.Qr);
        var inCash = Payment(eventId, 80.50m, PaymentMethod.Cash);
        var fromAnotherEvent = Payment(Guid.CreateVersion7(), 999m, PaymentMethod.Qr);

        await ApproveAsync(byQr);
        await ApproveAsync(inCash);
        await ApproveAsync(fromAnotherEvent);

        Assert.Equal(new Money(200.50m, "BOB"), await EventBalanceAsync(eventId));
        Assert.Equal(new Money(120m, "BOB"), await RegistrationBalanceAsync(byQr.RegistrationId));
        Assert.Equal(new Money(80.50m, "BOB"), await RegistrationBalanceAsync(inCash.RegistrationId));

        Assert.True((await RevertAsync(byQr.PaymentSubmissionId)).IsSuccess);

        Assert.Equal(new Money(80.50m, "BOB"), await EventBalanceAsync(eventId));
        Assert.Equal(Money.Zero("BOB"), await RegistrationBalanceAsync(byQr.RegistrationId));
    }

    [Fact]
    public async Task Balances_WithoutPayments_AreZeroInTheEventsCurrency()
    {
        Assert.Equal(Money.Zero("BOB"), await EventBalanceAsync(Guid.CreateVersion7()));
        Assert.Equal(Money.Zero("BOB"), await RegistrationBalanceAsync(Guid.CreateVersion7()));
    }

    [Fact]
    public async Task SamePayment_CannotBeApprovedTwice()
    {
        var payment = Payment(Guid.CreateVersion7(), 50m);

        Assert.True((await ApproveAsync(payment)).IsSuccess);
        Assert.Equal(LedgerErrors.AlreadyApproved, (await ApproveAsync(payment)).Error);
    }

    [Fact]
    public async Task SameApproval_CannotBeRevertedTwice()
    {
        var payment = Payment(Guid.CreateVersion7(), 50m);
        await ApproveAsync(payment);

        Assert.True((await RevertAsync(payment.PaymentSubmissionId)).IsSuccess);
        Assert.Equal(LedgerErrors.AlreadyReversed, (await RevertAsync(payment.PaymentSubmissionId)).Error);
    }

    [Fact]
    public async Task AfterAReversal_ANewAttemptOfTheSameRegistrationCanBeApproved()
    {
        var first = Payment(Guid.CreateVersion7(), 50m);
        await ApproveAsync(first);
        await RevertAsync(first.PaymentSubmissionId);

        Assert.True((await ApproveAsync(first with { PaymentSubmissionId = Guid.CreateVersion7() })).IsSuccess);
        Assert.Equal(new Money(50m, "BOB"), await RegistrationBalanceAsync(first.RegistrationId));
    }

    [Fact]
    public async Task TwoApprovalsOfTheSamePaymentAtTheSameTime_OnlyOneIsSaved()
    {
        var payment = Payment(Guid.CreateVersion7(), 50m);

        using var first = database.Api.Services.CreateScope();
        using var second = database.Api.Services.CreateScope();

        // The first one still has not committed when the second one looks for duplicates.
        Assert.True((await RecordAsync(first, Approval(payment))).IsSuccess);
        var racing = Task.Run(async () =>
        {
            var result = await RecordAsync(second, Approval(payment));
            Assert.True(result.IsSuccess);
            await CommitAsync(second);
        });

        await WaitForBlockedInsertAsync();
        await CommitAsync(first);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => racing);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        Assert.Equal(new Money(50m, "BOB"), await EventBalanceAsync(payment.EventId));
    }

    [Fact]
    public async Task TwoFirstPaymentsOfAnEventAtTheSameTime_ShareTheSameAccounts()
    {
        var eventId = Guid.CreateVersion7();

        using var first = database.Api.Services.CreateScope();
        using var second = database.Api.Services.CreateScope();

        Assert.True((await RecordAsync(first, Approval(Payment(eventId, 10m)))).IsSuccess);
        var racing = Task.Run(async () =>
        {
            Assert.True((await RecordAsync(second, Approval(Payment(eventId, 20m)))).IsSuccess);
            await CommitAsync(second);
        });

        await WaitForBlockedInsertAsync();
        await CommitAsync(first);
        await racing;

        Assert.Equal(2, await CountAccountsAsync(eventId));
        Assert.Equal(new Money(30m, "BOB"), await EventBalanceAsync(eventId));
    }

    [Fact]
    public async Task Rollback_LeavesNothing_NotEvenTheAccounts()
    {
        var payment = Payment(Guid.CreateVersion7(), 50m);

        using (var scope = database.Api.Services.CreateScope())
        {
            await RecordAsync(scope, Approval(payment));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().RollbackAsync();
        }

        using (var scope = database.Api.Services.CreateScope())
        {
            // A use case that never commits, for example because a later step failed.
            await RecordAsync(scope, Approval(payment));
        }

        Assert.Equal(0, await CountAccountsAsync(payment.EventId));
        Assert.Equal(Money.Zero("BOB"), await EventBalanceAsync(payment.EventId));
    }

    [Fact]
    public async Task WhenTheDatabaseRejectsTheCommit_TheUnitOfWorkReportsTheRealError()
    {
        using var scope = database.Api.Services.CreateScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var payments = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

        await unitOfWork.BeginTransactionAsync();
        await payments.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO payments.ledger_transactions
                (id, type, event_id, registration_id, payment_submission_id, actor_user_id, occurred_at, entry_count)
            VALUES ({Guid.CreateVersion7()}, 'payment_approved', {Guid.CreateVersion7()}, {Guid.CreateVersion7()},
                {Guid.CreateVersion7()}, {Actor}, now(), 2)
            """);

        var error = await Assert.ThrowsAsync<PostgresException>(() => unitOfWork.CommitAsync());

        Assert.Equal("ledger_transaction_complete", error.ConstraintName);
    }

    private static ApprovedPayment Payment(Guid eventId, decimal amount, PaymentMethod method = PaymentMethod.Qr) =>
        new(eventId, Guid.CreateVersion7(), Guid.CreateVersion7(), method, new Money(amount, "BOB"));

    private static LedgerTransaction Approval(ApprovedPayment payment) =>
        LedgerTransaction.PaymentApproved(payment, Actor, DateTimeOffset.UtcNow).Value;

    private static Task<Result> RecordAsync(IServiceScope scope, LedgerTransaction transaction) =>
        scope.ServiceProvider.GetRequiredService<ILedger>().RecordAsync(transaction);

    private static Task CommitAsync(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();

    private async Task<Result> ApproveAsync(ApprovedPayment payment)
    {
        using var scope = database.Api.Services.CreateScope();
        var result = await RecordAsync(scope, Approval(payment));
        if (result.IsSuccess)
        {
            await CommitAsync(scope);
        }

        return result;
    }

    private async Task<Result> RevertAsync(Guid paymentSubmissionId)
    {
        using var scope = database.Api.Services.CreateScope();
        var original = await scope.ServiceProvider.GetRequiredService<ILedger>().FindApprovalAsync(paymentSubmissionId);
        Assert.NotNull(original);

        var reversal = LedgerTransaction.Reversal(original, "Comprobante equivocado", Actor, DateTimeOffset.UtcNow);
        var result = await RecordAsync(scope, reversal.Value);
        if (result.IsSuccess)
        {
            await CommitAsync(scope);
        }

        return result;
    }

    private async Task<Money> EventBalanceAsync(Guid eventId)
    {
        using var scope = database.Api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPaymentsModule>().GetEventBalanceAsync(eventId, "BOB");
    }

    private async Task<Money> RegistrationBalanceAsync(Guid registrationId)
    {
        using var scope = database.Api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPaymentsModule>()
            .GetRegistrationBalanceAsync(registrationId, "BOB");
    }

    private async Task<int> CountAccountsAsync(Guid eventId)
    {
        using var scope = database.Api.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PaymentsDbContext>()
            .LedgerAccounts.CountAsync(a => a.EventId == eventId);
    }

    /// <summary>Waits until a connection is blocked by the uncommitted accounts of another one.</summary>
    private async Task WaitForBlockedInsertAsync()
    {
        await using var connection = await PostgresFixture.OpenAsync(database.AdminConnectionString);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND query LIKE '%ledger_accounts%'",
            connection);

        for (var attempt = 0; attempt < 100; attempt++)
        {
            if ((long)(await command.ExecuteScalarAsync())! > 0)
            {
                return;
            }

            await Task.Delay(50);
        }

        Assert.Fail("The second request never waited for the first one.");
    }
}
