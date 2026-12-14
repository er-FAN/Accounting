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
/// Application service for movements inside the virtual ledger: allocating unallocated inbound money,
/// transferring between virtual accounts, and reversing such movements.
/// </summary>
/// <remarks>
/// Movements tied to a real transaction (<see cref="VirtualTransactionType.InboundToUnallocated"/> and
/// <see cref="VirtualTransactionType.OutboundFromVirtual"/>) are created and reversed by
/// <see cref="ITransactionService"/>, never here.
/// </remarks>
public interface IVirtualTransactionService
{
    /// <summary>
    /// Returns how much of a posted inbound transaction is still sitting, unallocated, in the holding account.
    /// </summary>
    Task<decimal> GetUnallocatedAmountAsync(Guid transactionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves part of an inbound transaction's unallocated amount to a target virtual account,
    /// optionally settling (fully or partially) a scheduled task.
    /// </summary>
    Task<VirtualTransaction> AllocateAsync(
        Guid transactionId,
        Guid destinationVirtualAccountId,
        decimal amount,
        Guid? scheduledTaskId = null,
        string? description = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transfers money between two virtual accounts (e.g., member savings to the loan-installment pool).
    /// </summary>
    Task<VirtualTransaction> TransferAsync(
        Guid sourceVirtualAccountId,
        Guid destinationVirtualAccountId,
        decimal amount,
        Guid? scheduledTaskId = null,
        string? description = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Reverses an allocation or a virtual transfer. The original stays in history with status Reversed.
    /// </summary>
    Task<VirtualTransaction> ReverseAsync(
        Guid virtualTransactionId,
        string? reason = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VirtualTransaction>> GetByTransactionAsync(
        Guid transactionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VirtualTransaction>> GetByAccountAsync(
        Guid virtualAccountId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default);
}

public class VirtualTransactionService : IVirtualTransactionService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly VirtualLedger _ledger;

    public VirtualTransactionService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
        _ledger = new VirtualLedger(unitOfWork);
    }

    // ------------------------------------------------------------------
    // Allocation
    // ------------------------------------------------------------------

    public async Task<decimal> GetUnallocatedAmountAsync(Guid transactionId, CancellationToken cancellationToken = default)
    {
        var transaction = await _unitOfWork.Transactions.GetByIdAsync(transactionId, cancellationToken)
            ?? throw new KeyNotFoundException($"تراکنش با شناسه {transactionId} یافت نشد.");

        return await CalculateUnallocatedAsync(transaction, cancellationToken);
    }

    public async Task<VirtualTransaction> AllocateAsync(
        Guid transactionId,
        Guid destinationVirtualAccountId,
        decimal amount,
        Guid? scheduledTaskId = null,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var transaction = await _unitOfWork.Transactions.GetByIdAsync(transactionId, cancellationToken)
            ?? throw new KeyNotFoundException($"تراکنش با شناسه {transactionId} یافت نشد.");

        if (transaction.Direction != TransactionDirection.Inbound)
            throw new InvalidOperationException("فقط تراکنش‌های ورودی قابل تخصیص هستند.");

        if (transaction.Status != TransactionStatus.Posted)
            throw new InvalidOperationException("تراکنش برگشت‌خورده قابل تخصیص نیست.");

        var unallocated = await CalculateUnallocatedAsync(transaction, cancellationToken);

        if (amount > unallocated)
            throw new InvalidOperationException($"مبلغ تخصیص‌نیافته‌ی این تراکنش {unallocated:N0} است.");

        var holding = await _ledger.GetOrCreateUnallocatedHoldingAsync(cancellationToken);

        var movement = await _ledger.PostAsync(
            VirtualTransactionType.AllocationFromUnallocated,
            holding.Id,
            destinationVirtualAccountId,
            amount,
            transaction.Id,
            scheduledTaskId,
            description,
            reversedVirtualTransactionId: null,
            cancellationToken);

        await dbTransaction.CommitAsync(cancellationToken);

        return movement;
    }

    // ------------------------------------------------------------------
    // Transfer
    // ------------------------------------------------------------------

    public async Task<VirtualTransaction> TransferAsync(
        Guid sourceVirtualAccountId,
        Guid destinationVirtualAccountId,
        decimal amount,
        Guid? scheduledTaskId = null,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var movement = await _ledger.PostAsync(
            VirtualTransactionType.VirtualTransfer,
            sourceVirtualAccountId,
            destinationVirtualAccountId,
            amount,
            relatedTransactionId: null,
            scheduledTaskId,
            description,
            reversedVirtualTransactionId: null,
            cancellationToken);

        await dbTransaction.CommitAsync(cancellationToken);

        return movement;
    }

    // ------------------------------------------------------------------
    // Reversal
    // ------------------------------------------------------------------

    public async Task<VirtualTransaction> ReverseAsync(
        Guid virtualTransactionId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var original = await _unitOfWork.VirtualTransactions.GetByIdAsync(virtualTransactionId, cancellationToken)
            ?? throw new KeyNotFoundException($"حرکت مجازی با شناسه {virtualTransactionId} یافت نشد.");

        if (original.TransactionType is VirtualTransactionType.InboundToUnallocated
                                      or VirtualTransactionType.OutboundFromVirtual)
        {
            throw new InvalidOperationException(
                "این حرکت وابسته به یک تراکنش واقعی است؛ خود تراکنش واقعی را برگشت بزنید.");
        }

        var description = string.IsNullOrWhiteSpace(reason)
            ? $"برگشت حرکت مجازی {original.Id}"
            : reason.Trim();

        var reversal = await _ledger.ReverseAsync(original, relatedTransactionId: null, description, cancellationToken);

        await dbTransaction.CommitAsync(cancellationToken);

        return reversal;
    }

    // ------------------------------------------------------------------
    // Query
    // ------------------------------------------------------------------

    public async Task<IReadOnlyList<VirtualTransaction>> GetByTransactionAsync(
        Guid transactionId,
        CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.VirtualTransactions.Query()
            .AsNoTracking()
            .Include(v => v.SourceVirtualAccount)
            .Include(v => v.DestinationVirtualAccount)
            .Where(v => v.RelatedTransactionId == transactionId)
            .OrderBy(v => v.OccurredAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<VirtualTransaction>> GetByAccountAsync(
        Guid virtualAccountId,
        DateTime? fromUtc = null,
        DateTime? toUtc = null,
        CancellationToken cancellationToken = default)
    {
        var q = _unitOfWork.VirtualTransactions.Query()
            .AsNoTracking()
            .Include(v => v.SourceVirtualAccount)
            .Include(v => v.DestinationVirtualAccount)
            .Where(v => v.SourceVirtualAccountId == virtualAccountId
                        || v.DestinationVirtualAccountId == virtualAccountId);

        if (fromUtc.HasValue)
            q = q.Where(v => v.OccurredAtUtc >= fromUtc.Value);

        if (toUtc.HasValue)
            q = q.Where(v => v.OccurredAtUtc <= toUtc.Value);

        return await q.OrderByDescending(v => v.OccurredAtUtc).ToListAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Unallocated amount = transaction amount minus the posted allocations drawn from it.
    /// Reversed allocations are excluded by status, so reversing one frees its amount again.
    /// </summary>
    private async Task<decimal> CalculateUnallocatedAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        if (transaction.Direction != TransactionDirection.Inbound || transaction.Status != TransactionStatus.Posted)
            return 0m;

        var allocated = await _unitOfWork.VirtualTransactions.Query()
            .Where(v => v.RelatedTransactionId == transaction.Id
                        && v.Status == TransactionStatus.Posted
                        && v.TransactionType == VirtualTransactionType.AllocationFromUnallocated)
            .Select(v => v.Amount)
            .ToListAsync(cancellationToken);

        return transaction.Amount - allocated.Sum();
    }
}