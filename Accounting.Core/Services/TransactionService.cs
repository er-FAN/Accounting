using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Accounting.Core.Models;
using Accounting.Core.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Core.Services;

/// <summary>
/// Application service for real-world transactions. Every operation updates the real account balances,
/// and, where money crosses the system boundary, the matching virtual-ledger movement,
/// all inside one database transaction.
/// </summary>
public interface ITransactionService
{
    /// <summary>
    /// Records money entering a real account. The amount is automatically placed in the
    /// unallocated-holding virtual account until an administrator allocates it.
    /// </summary>
    Task<Transaction> RecordInboundAsync(
        Transaction transaction,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records money leaving a real account. The same amount is debited from
    /// <paramref name="sourceVirtualAccountId"/>, so real and virtual totals stay equal.
    /// </summary>
    Task<Transaction> RecordOutboundAsync(
        Transaction transaction,
        Guid sourceVirtualAccountId,
        Guid? scheduledTaskId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a transfer between two real accounts of the owner. Virtual balances are unaffected.
    /// </summary>
    Task<Transaction> RecordInternalTransferAsync(
        Transaction transaction,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reverses a posted transaction non-destructively: a mirror transaction is posted,
    /// all linked virtual movements are reversed, and the original is marked Reversed.
    /// </summary>
    Task<Transaction> ReverseAsync(
        Guid transactionId,
        string? reason = null,
        CancellationToken cancellationToken = default);

    Task<Transaction?> GetByIdAsync(Guid transactionId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Transaction>> SearchAsync(
        Guid? partyId = null,
        Guid? realAccountId = null,
        TransactionDirection? direction = null,
        TransactionStatus? status = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default);
}

public class TransactionService : ITransactionService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly VirtualLedger _ledger;

    public TransactionService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
        _ledger = new VirtualLedger(unitOfWork);
    }

    // ------------------------------------------------------------------
    // Record
    // ------------------------------------------------------------------

    public async Task<Transaction> RecordInboundAsync(
        Transaction transaction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        transaction.Direction = TransactionDirection.Inbound;

        if (transaction.DestinationRealAccountId is null)
            throw new ArgumentException("حساب واقعی مقصد برای تراکنش ورودی الزامی است.", nameof(transaction));

        if (transaction.SourceRealAccountId is not null)
            throw new ArgumentException("تراکنش ورودی نباید حساب واقعی مبدأ داشته باشد.", nameof(transaction));

        Normalize(transaction);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        await EnsurePartiesAsync(transaction, cancellationToken);
        await ApplyRealBalancesAsync(transaction, requireActiveAccounts: true, cancellationToken);

        await _unitOfWork.Transactions.AddAsync(transaction, cancellationToken);

        var holding = await _ledger.GetOrCreateUnallocatedHoldingAsync(cancellationToken);

        await _ledger.PostAsync(
            VirtualTransactionType.InboundToUnallocated,
            sourceAccountId: null,
            destinationAccountId: holding.Id,
            transaction.Amount,
            transaction.Id,
            scheduledTaskId: null,
            transaction.Description,
            reversedVirtualTransactionId: null,
            cancellationToken);

        await dbTransaction.CommitAsync(cancellationToken);

        return transaction;
    }

    public async Task<Transaction> RecordOutboundAsync(
        Transaction transaction,
        Guid sourceVirtualAccountId,
        Guid? scheduledTaskId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        transaction.Direction = TransactionDirection.Outbound;

        if (transaction.SourceRealAccountId is null)
            throw new ArgumentException("حساب واقعی مبدأ برای تراکنش خروجی الزامی است.", nameof(transaction));

        if (transaction.DestinationRealAccountId is not null)
            throw new ArgumentException("تراکنش خروجی نباید حساب واقعی مقصد داشته باشد.", nameof(transaction));

        Normalize(transaction);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        await EnsurePartiesAsync(transaction, cancellationToken);
        await ApplyRealBalancesAsync(transaction, requireActiveAccounts: true, cancellationToken);

        await _unitOfWork.Transactions.AddAsync(transaction, cancellationToken);

        await _ledger.PostAsync(
            VirtualTransactionType.OutboundFromVirtual,
            sourceAccountId: sourceVirtualAccountId,
            destinationAccountId: null,
            transaction.Amount,
            transaction.Id,
            scheduledTaskId,
            transaction.Description,
            reversedVirtualTransactionId: null,
            cancellationToken);

        await dbTransaction.CommitAsync(cancellationToken);

        return transaction;
    }

    public async Task<Transaction> RecordInternalTransferAsync(
        Transaction transaction,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        transaction.Direction = TransactionDirection.InternalRealTransfer;

        if (transaction.SourceRealAccountId is null || transaction.DestinationRealAccountId is null)
            throw new ArgumentException("انتقال داخلی به حساب واقعی مبدأ و مقصد نیاز دارد.", nameof(transaction));

        if (transaction.SourceRealAccountId == transaction.DestinationRealAccountId)
            throw new ArgumentException("حساب مبدأ و مقصد انتقال داخلی نمی‌توانند یکی باشند.", nameof(transaction));

        Normalize(transaction);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        await EnsurePartiesAsync(transaction, cancellationToken);
        await ApplyRealBalancesAsync(transaction, requireActiveAccounts: true, cancellationToken);

        await _unitOfWork.Transactions.AddAsync(transaction, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return transaction;
    }

    // ------------------------------------------------------------------
    // Reverse
    // ------------------------------------------------------------------

    public async Task<Transaction> ReverseAsync(
        Guid transactionId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var original = await _unitOfWork.Transactions.GetByIdAsync(transactionId, cancellationToken)
            ?? throw new KeyNotFoundException($"تراکنش با شناسه {transactionId} یافت نشد.");

        if (original.Status != TransactionStatus.Posted)
            throw new InvalidOperationException("این تراکنش قبلاً برگشت خورده است.");

        if (original.ReversedTransactionId.HasValue)
            throw new InvalidOperationException("تراکنش برگشتی را نمی‌توان دوباره برگشت زد.");

        // Mirror transaction: opposite direction, parties and real accounts swapped.
        var reversal = new Transaction
        {
            Amount = original.Amount,
            Direction = original.Direction switch
            {
                TransactionDirection.Inbound => TransactionDirection.Outbound,
                TransactionDirection.Outbound => TransactionDirection.Inbound,
                _ => TransactionDirection.InternalRealTransfer
            },
            SourcePartyId = original.DestinationPartyId,
            DestinationPartyId = original.SourcePartyId,
            SourceRealAccountId = original.DestinationRealAccountId,
            DestinationRealAccountId = original.SourceRealAccountId,
            PaymentMethod = original.PaymentMethod,
            OccurredAtUtc = DateTime.UtcNow,
            Status = TransactionStatus.Posted,
            ReversedTransactionId = original.Id,
            Description = string.IsNullOrWhiteSpace(reason) ? $"برگشت تراکنش {original.Id}" : reason.Trim()
        };

        await _unitOfWork.Transactions.AddAsync(reversal, cancellationToken);

        // Virtual side first, newest movements first, so that allocations are undone before the inbound placement.
        // A failure here (e.g., the money was already spent from the target account) aborts the whole reversal.
        var movements = await _unitOfWork.VirtualTransactions.Query()
            .Where(v => v.RelatedTransactionId == original.Id
                        && v.Status == TransactionStatus.Posted
                        && v.TransactionType != VirtualTransactionType.Reversal)
            .OrderByDescending(v => v.OccurredAtUtc)
            .ThenByDescending(v => v.TransactionType)
            .ToListAsync(cancellationToken);

        foreach (var movement in movements)
        {
            await _ledger.ReverseAsync(
                movement,
                relatedTransactionId: reversal.Id,
                description: $"برگشت تراکنش {original.Id}",
                cancellationToken);
        }

        await ApplyRealBalancesAsync(reversal, requireActiveAccounts: false, cancellationToken);

        original.Status = TransactionStatus.Reversed;
        _unitOfWork.Transactions.Update(original);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return reversal;
    }

    // ------------------------------------------------------------------
    // Query
    // ------------------------------------------------------------------

    public async Task<Transaction?> GetByIdAsync(Guid transactionId, CancellationToken cancellationToken = default)
    {
        return await WithDetails(_unitOfWork.Transactions.Query())
            .FirstOrDefaultAsync(t => t.Id == transactionId, cancellationToken);
    }

    public async Task<IReadOnlyList<Transaction>> SearchAsync(
        Guid? partyId = null,
        Guid? realAccountId = null,
        TransactionDirection? direction = null,
        TransactionStatus? status = null,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        var q = WithDetails(_unitOfWork.Transactions.Query().AsNoTracking());

        if (partyId.HasValue)
            q = q.Where(t => t.SourcePartyId == partyId.Value || t.DestinationPartyId == partyId.Value);

        if (realAccountId.HasValue)
            q = q.Where(t => t.SourceRealAccountId == realAccountId.Value
                             || t.DestinationRealAccountId == realAccountId.Value);

        if (direction.HasValue)
            q = q.Where(t => t.Direction == direction.Value);

        if (status.HasValue)
            q = q.Where(t => t.Status == status.Value);

        if (fromUtc.HasValue)
            q = q.Where(t => t.OccurredAtUtc >= fromUtc.Value);

        if (toUtc.HasValue)
            q = q.Where(t => t.OccurredAtUtc <= toUtc.Value);

        return await q
            .OrderByDescending(t => t.OccurredAtUtc)
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, 1000))
            .ToListAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static IQueryable<Transaction> WithDetails(IQueryable<Transaction> query) =>
        query
            .Include(t => t.SourceParty).ThenInclude(p => p.Individual)
            .Include(t => t.SourceParty).ThenInclude(p => p.Organization)
            .Include(t => t.DestinationParty).ThenInclude(p => p.Individual)
            .Include(t => t.DestinationParty).ThenInclude(p => p.Organization)
            .Include(t => t.SourceRealAccount)
            .Include(t => t.DestinationRealAccount);

    /// <summary>
    /// Validates and normalizes fields shared by every transaction kind.
    /// Status and identity are always controlled by the service, never by the caller.
    /// </summary>
    private static void Normalize(Transaction transaction)
    {
        if (transaction.Amount <= 0m)
            throw new ArgumentException("مبلغ تراکنش باید بزرگ‌تر از صفر باشد.", nameof(transaction));

        if (!Enum.IsDefined(transaction.PaymentMethod))
            throw new ArgumentException("روش پرداخت نامعتبر است.", nameof(transaction));

        if (transaction.ReversedTransactionId.HasValue)
            throw new ArgumentException("تراکنش برگشتی فقط از طریق ReverseAsync ساخته می‌شود.", nameof(transaction));

        if (transaction.Id == Guid.Empty)
            transaction.Id = Guid.NewGuid();

        transaction.Status = TransactionStatus.Posted;
        transaction.TrackingCode = Clean(transaction.TrackingCode);
        transaction.Description = Clean(transaction.Description);
        transaction.OccurredAtUtc = EnsureUtc(transaction.OccurredAtUtc);
    }

    /// <summary>
    /// Both parties must exist and be active. Inbound/outbound need two different parties;
    /// an internal transfer happens inside one owner party, so both sides must be the same.
    /// </summary>
    private async Task EnsurePartiesAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        var isInternal = transaction.Direction == TransactionDirection.InternalRealTransfer;

        if (isInternal && transaction.SourcePartyId != transaction.DestinationPartyId)
            throw new ArgumentException("در انتقال داخلی، طرف حساب مبدأ و مقصد باید یکی باشد.");

        if (!isInternal && transaction.SourcePartyId == transaction.DestinationPartyId)
            throw new ArgumentException("طرف حساب مبدأ و مقصد نمی‌توانند یکی باشند.");

        await EnsurePartyIsActiveAsync(transaction.SourcePartyId, cancellationToken);

        if (transaction.DestinationPartyId != transaction.SourcePartyId)
            await EnsurePartyIsActiveAsync(transaction.DestinationPartyId, cancellationToken);
    }

    private async Task EnsurePartyIsActiveAsync(Guid partyId, CancellationToken cancellationToken)
    {
        var party = await _unitOfWork.AccountParties.GetByIdAsync(partyId, cancellationToken)
            ?? throw new KeyNotFoundException($"طرف حساب با شناسه {partyId} یافت نشد.");

        if (!party.IsActive)
            throw new InvalidOperationException("طرف حساب غیرفعال است.");
    }

    /// <summary>
    /// Debits the source real account (never below zero) and credits the destination real account.
    /// </summary>
    private async Task ApplyRealBalancesAsync(
        Transaction transaction,
        bool requireActiveAccounts,
        CancellationToken cancellationToken)
    {
        if (transaction.SourceRealAccountId.HasValue)
        {
            var source = await LoadRealAccountAsync(transaction.SourceRealAccountId.Value, requireActiveAccounts, cancellationToken);

            if (source.CurrentBalance < transaction.Amount)
                throw new InvalidOperationException(
                    $"موجودی حساب واقعی «{source.Title}» ({source.CurrentBalance:N0}) برای این مبلغ کافی نیست.");

            source.CurrentBalance -= transaction.Amount;
            _unitOfWork.RealAccounts.Update(source);
        }

        if (transaction.DestinationRealAccountId.HasValue)
        {
            var destination = await LoadRealAccountAsync(transaction.DestinationRealAccountId.Value, requireActiveAccounts, cancellationToken);

            destination.CurrentBalance += transaction.Amount;
            _unitOfWork.RealAccounts.Update(destination);
        }
    }

    private async Task<RealAccount> LoadRealAccountAsync(Guid accountId, bool requireActive, CancellationToken cancellationToken)
    {
        var account = await _unitOfWork.RealAccounts.GetByIdAsync(accountId, cancellationToken)
            ?? throw new KeyNotFoundException($"حساب واقعی با شناسه {accountId} یافت نشد.");

        if (requireActive && !account.IsActive)
            throw new InvalidOperationException($"حساب واقعی «{account.Title}» غیرفعال است.");

        return account;
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}