using EventsWorld.Modules.Payments.Application;
using EventsWorld.Modules.Payments.Domain;
using EventsWorld.Modules.Payments.Infrastructure.Persistence.Configurations;
using EventsWorld.Shared.Infrastructure.Data;
using EventsWorld.Shared.Kernel.Domain;
using EventsWorld.Shared.Kernel.Results;
using Microsoft.EntityFrameworkCore;

namespace EventsWorld.Modules.Payments.Infrastructure.Persistence;

internal sealed class Ledger(PaymentsDbContext dbContext, IUnitOfWork unitOfWork) : ILedger
{
    public async Task<Result> RecordAsync(
        LedgerTransaction transaction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        var duplicate = await FindDuplicateAsync(transaction, cancellationToken).ConfigureAwait(false);
        if (duplicate is not null)
        {
            return Result.Failure(duplicate);
        }

        // The accounts are inserted right away, so they need the transaction the use case will commit.
        await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        unitOfWork.Enlist(dbContext);

        await AssignAccountsAsync(transaction, cancellationToken).ConfigureAwait(false);
        dbContext.LedgerTransactions.Add(transaction);

        return Result.Success();
    }

    public Task<LedgerTransaction?> FindApprovalAsync(
        Guid paymentSubmissionId,
        CancellationToken cancellationToken = default) =>
        dbContext.LedgerTransactions
            .AsNoTracking()
            .Include(t => t.Entries)
            .SingleOrDefaultAsync(
                t => t.PaymentSubmissionId == paymentSubmissionId && t.Type == LedgerTransactionType.PaymentApproved,
                cancellationToken);

    public async Task<Money> GetEventBalanceAsync(
        Guid eventId,
        string currency,
        CancellationToken cancellationToken = default)
    {
        var zero = Money.Zero(currency);
        var balance = await dbContext.AccountBalances
            .Where(b => b.EventId == eventId
                && b.Type == LedgerAccountType.OrganizerCash
                && b.Currency == zero.Currency)
            .SumAsync(b => b.Balance, cancellationToken)
            .ConfigureAwait(false);

        return new Money(balance, zero.Currency);
    }

    /// <summary>
    /// Only counts the organizer's cash: all the entries of a registration always sum to zero.
    /// </summary>
    public async Task<Money> GetRegistrationBalanceAsync(
        Guid registrationId,
        string currency,
        CancellationToken cancellationToken = default)
    {
        var zero = Money.Zero(currency);
        var balance = await dbContext.LedgerEntries
            .Where(e => e.RegistrationId == registrationId)
            .Join(
                dbContext.LedgerAccounts.Where(a =>
                    a.Type == LedgerAccountType.OrganizerCash && a.Currency == zero.Currency),
                entry => entry.AccountId,
                account => account.Id,
                (entry, _) => entry.Amount.Amount)
            .SumAsync(cancellationToken)
            .ConfigureAwait(false);

        return new Money(balance, zero.Currency);
    }

    private async Task<Error?> FindDuplicateAsync(LedgerTransaction transaction, CancellationToken cancellationToken)
    {
        switch (transaction.Type)
        {
            case LedgerTransactionType.PaymentApproved:
                var approved = await dbContext.LedgerTransactions
                    .AnyAsync(
                        t => t.PaymentSubmissionId == transaction.PaymentSubmissionId
                            && t.Type == LedgerTransactionType.PaymentApproved,
                        cancellationToken)
                    .ConfigureAwait(false);
                return approved ? LedgerErrors.AlreadyApproved : null;

            case LedgerTransactionType.Reversal:
                var reversed = await dbContext.LedgerTransactions
                    .AnyAsync(t => t.ReversedTransactionId == transaction.ReversedTransactionId, cancellationToken)
                    .ConfigureAwait(false);
                return reversed ? LedgerErrors.AlreadyReversed : null;

            default:
                return null;
        }
    }

    private async Task AssignAccountsAsync(LedgerTransaction transaction, CancellationToken cancellationToken)
    {
        var pending = transaction.Entries
            .Where(entry => entry.PendingAccount is not null)
            .Select(entry => entry.PendingAccount!)
            .Distinct()
            // Always in the same order, so two first payments of an event cannot deadlock.
            .OrderBy(key => key.Type)
            .ThenBy(key => key.Method)
            .ToList();

        if (pending.Count == 0)
        {
            return;
        }

        var accounts = await LoadAccountsAsync(transaction.EventId, cancellationToken).ConfigureAwait(false);
        var missing = pending.Where(key => !accounts.Any(account => account.Matches(key))).ToList();

        if (missing.Count > 0)
        {
            foreach (var key in missing)
            {
                await CreateAccountAsync(key, cancellationToken).ConfigureAwait(false);
            }

            accounts = await LoadAccountsAsync(transaction.EventId, cancellationToken).ConfigureAwait(false);
        }

        foreach (var entry in transaction.Entries.Where(entry => entry.PendingAccount is not null))
        {
            entry.AssignAccount(accounts.Single(account => account.Matches(entry.PendingAccount!)).Id);
        }
    }

    private Task<List<LedgerAccount>> LoadAccountsAsync(Guid eventId, CancellationToken cancellationToken) =>
        dbContext.LedgerAccounts
            .AsNoTracking()
            .Where(account => account.EventId == eventId)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// If another request is creating the same account, this waits for it to finish and then uses
    /// that account instead of failing.
    /// </summary>
    private async Task CreateAccountAsync(LedgerAccountKey key, CancellationToken cancellationToken)
    {
        var id = Guid.CreateVersion7();
        var type = LedgerValues.ToDatabase(key.Type);
        var method = key.Method is { } value ? LedgerValues.ToDatabase(value) : null;

        await dbContext.Database
            .ExecuteSqlAsync(
                $"""
                INSERT INTO payments.ledger_accounts (id, event_id, type, method, currency)
                VALUES ({id}, {key.EventId}, {type}, {method}, {key.Currency})
                ON CONFLICT DO NOTHING
                """,
                cancellationToken)
            .ConfigureAwait(false);
    }
}
