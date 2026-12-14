using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Accounting.Core.Models;
using Accounting.Core.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Core.Services;

/// <summary>
/// Internal posting engine of the virtual ledger. It applies a virtual movement to the balances,
/// persists the <see cref="VirtualTransaction"/>, and keeps <see cref="ScheduledTask"/> progress in sync.
/// </summary>
/// <remarks>
/// This class never opens a database transaction itself: callers must already be inside one,
/// because EF Core does not support nested transactions.
/// </remarks>
internal sealed class VirtualLedger
{
    /// <summary>
    /// Movement types that count as "settling" (paying) a scheduled task.
    /// Reversals are excluded on purpose: the reversed original is excluded by its status instead.
    /// </summary>
    private static readonly VirtualTransactionType[] TaskSettlingTypes =
    {
        VirtualTransactionType.AllocationFromUnallocated,
        VirtualTransactionType.VirtualTransfer,
        VirtualTransactionType.OutboundFromVirtual
    };

    private readonly IUnitOfWork _unitOfWork;

    public VirtualLedger(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    // ------------------------------------------------------------------
    // Pool account lookup
    // ------------------------------------------------------------------

    /// <summary>
    /// Returns the single unallocated-holding account, creating it when it does not exist yet.
    /// </summary>
    public async Task<VirtualAccount> GetOrCreateUnallocatedHoldingAsync(CancellationToken cancellationToken)
    {
        var accounts = await _unitOfWork.VirtualAccounts.Query()
            .Where(a => a.AccountType == VirtualAccountType.UnallocatedHolding)
            .ToListAsync(cancellationToken);

        if (accounts.Count > 1)
            throw new InvalidOperationException("بیش از یک حساب نگهدارنده‌ی تخصیص‌نیافته وجود دارد؛ داده‌ها را بررسی کنید.");

        if (accounts.Count == 1)
        {
            if (!accounts[0].IsActive)
                throw new InvalidOperationException("حساب نگهدارنده‌ی تخصیص‌نیافته غیرفعال است؛ ابتدا آن را فعال کنید.");

            return accounts[0];
        }

        var holding = new VirtualAccount
        {
            Title = VirtualAccountService.SingletonAccountTitles[VirtualAccountType.UnallocatedHolding],
            AccountType = VirtualAccountType.UnallocatedHolding,
            OwnerPartyId = null
        };

        await _unitOfWork.VirtualAccounts.AddAsync(holding, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return holding;
    }

    // ------------------------------------------------------------------
    // Posting
    // ------------------------------------------------------------------

    /// <summary>
    /// Posts one virtual movement: validates it, moves the balances, persists the ledger row
    /// and refreshes the linked task. Either side may be null (money entering or leaving the system).
    /// </summary>
    public async Task<VirtualTransaction> PostAsync(
        VirtualTransactionType type,
        Guid? sourceAccountId,
        Guid? destinationAccountId,
        decimal amount,
        Guid? relatedTransactionId,
        Guid? scheduledTaskId,
        string? description,
        Guid? reversedVirtualTransactionId,
        CancellationToken cancellationToken)
    {
        if (amount <= 0m)
            throw new ArgumentException("مبلغ باید بزرگ‌تر از صفر باشد.", nameof(amount));

        if (sourceAccountId is null && destinationAccountId is null)
            throw new ArgumentException("حداقل یکی از حساب‌های مبدأ یا مقصد باید مشخص باشد.");

        if (sourceAccountId.HasValue && sourceAccountId == destinationAccountId)
            throw new ArgumentException("حساب مبدأ و مقصد نمی‌توانند یکی باشند.");

        // A reversal must be able to restore balances even if an account was deactivated in the meantime.
        var isReversal = type == VirtualTransactionType.Reversal;

        VirtualAccount? source = null;
        VirtualAccount? destination = null;

        if (sourceAccountId.HasValue)
        {
            source = await LoadAccountAsync(sourceAccountId.Value, requireActive: !isReversal, cancellationToken);

            if (source.Balance < amount)
                throw new InvalidOperationException(
                    $"موجودی حساب مجازی «{source.Title}» ({source.Balance:N0}) برای این مبلغ کافی نیست.");
        }

        if (destinationAccountId.HasValue)
            destination = await LoadAccountAsync(destinationAccountId.Value, requireActive: !isReversal, cancellationToken);

        if (scheduledTaskId.HasValue && !isReversal)
            await EnsureTaskCanAcceptAsync(scheduledTaskId.Value, amount, cancellationToken);

        if (source is not null)
        {
            source.Balance -= amount;
            _unitOfWork.VirtualAccounts.Update(source);
        }

        if (destination is not null)
        {
            destination.Balance += amount;
            _unitOfWork.VirtualAccounts.Update(destination);
        }

        var movement = new VirtualTransaction
        {
            Amount = amount,
            TransactionType = type,
            SourceVirtualAccountId = sourceAccountId,
            DestinationVirtualAccountId = destinationAccountId,
            RelatedTransactionId = relatedTransactionId,
            ScheduledTaskId = scheduledTaskId,
            Status = TransactionStatus.Posted,
            ReversedVirtualTransactionId = reversedVirtualTransactionId,
            OccurredAtUtc = DateTime.UtcNow,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()
        };

        await _unitOfWork.VirtualTransactions.AddAsync(movement, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (scheduledTaskId.HasValue && !isReversal)
            await RefreshTaskStatusAsync(scheduledTaskId.Value, cancellationToken);

        return movement;
    }

    /// <summary>
    /// Reverses a posted movement by posting the opposite movement and marking the original as reversed.
    /// </summary>
    /// <param name="relatedTransactionId">
    /// Real transaction the reversal row should be linked to; defaults to the original's own link.
    /// </param>
    public async Task<VirtualTransaction> ReverseAsync(
        VirtualTransaction original,
        Guid? relatedTransactionId,
        string? description,
        CancellationToken cancellationToken)
    {
        if (original.Status != TransactionStatus.Posted)
            throw new InvalidOperationException("این حرکت مجازی قبلاً برگشت خورده است.");

        if (original.TransactionType == VirtualTransactionType.Reversal)
            throw new InvalidOperationException("حرکت برگشتی را نمی‌توان دوباره برگشت زد.");

        // Opposite direction: the original destination is debited, the original source is credited.
        var reversal = await PostAsync(
            VirtualTransactionType.Reversal,
            sourceAccountId: original.DestinationVirtualAccountId,
            destinationAccountId: original.SourceVirtualAccountId,
            amount: original.Amount,
            relatedTransactionId: relatedTransactionId ?? original.RelatedTransactionId,
            scheduledTaskId: original.ScheduledTaskId,
            description: description,
            reversedVirtualTransactionId: original.Id,
            cancellationToken: cancellationToken);

        original.Status = TransactionStatus.Reversed;
        _unitOfWork.VirtualTransactions.Update(original);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (original.ScheduledTaskId.HasValue)
            await RefreshTaskStatusAsync(original.ScheduledTaskId.Value, cancellationToken);

        return reversal;
    }

    // ------------------------------------------------------------------
    // Scheduled task progress
    // ------------------------------------------------------------------

    /// <summary>
    /// Recomputes a task's status from the movements that settle it.
    /// Tasks without an expected amount, and cancelled tasks, are left untouched.
    /// </summary>
    public async Task RefreshTaskStatusAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var task = await _unitOfWork.ScheduledTasks.GetByIdAsync(taskId, cancellationToken);

        if (task is null || task.ExpectedAmount is null || task.Status == TaskExecutionStatus.Cancelled)
            return;

        var settled = await GetSettledAmountAsync(taskId, cancellationToken);

        if (settled >= task.ExpectedAmount.Value)
        {
            task.Status = TaskExecutionStatus.Completed;
            task.CompletedAtUtc ??= DateTime.UtcNow;
        }
        else if (settled > 0m)
        {
            task.Status = TaskExecutionStatus.InProgress;
            task.CompletedAtUtc = null;
        }
        else
        {
            // An overdue task that is still completely unpaid stays overdue.
            if (task.Status != TaskExecutionStatus.Overdue)
                task.Status = TaskExecutionStatus.Pending;

            task.CompletedAtUtc = null;
        }

        _unitOfWork.ScheduledTasks.Update(task);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureTaskCanAcceptAsync(Guid taskId, decimal amount, CancellationToken cancellationToken)
    {
        var task = await _unitOfWork.ScheduledTasks.GetByIdAsync(taskId, cancellationToken)
            ?? throw new KeyNotFoundException($"وظیفه با شناسه {taskId} یافت نشد.");

        if (task.Status is TaskExecutionStatus.Cancelled or TaskExecutionStatus.Completed)
            throw new InvalidOperationException($"وظیفه‌ی «{task.Title}» لغو یا تکمیل شده و پرداخت جدید نمی‌پذیرد.");

        if (task.ExpectedAmount is null)
            return;

        var settled = await GetSettledAmountAsync(taskId, cancellationToken);
        var remaining = task.ExpectedAmount.Value - settled;

        // Excess money must be routed explicitly (e.g., to the overpayment pool) instead of overfilling a task.
        if (amount > remaining)
            throw new InvalidOperationException(
                $"مبلغ از باقی‌مانده‌ی وظیفه‌ی «{task.Title}» ({remaining:N0}) بیشتر است.");
    }

    /// <summary>
    /// Sums the settling movements in memory: SQLite stores decimals as TEXT,
    /// so SQL-side aggregation would be unreliable.
    /// </summary>
    private async Task<decimal> GetSettledAmountAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var amounts = await _unitOfWork.VirtualTransactions.Query()
            .Where(v => v.ScheduledTaskId == taskId
                        && v.Status == TransactionStatus.Posted
                        && TaskSettlingTypes.Contains(v.TransactionType))
            .Select(v => v.Amount)
            .ToListAsync(cancellationToken);

        return amounts.Sum();
    }

    private async Task<VirtualAccount> LoadAccountAsync(Guid accountId, bool requireActive, CancellationToken cancellationToken)
    {
        var account = await _unitOfWork.VirtualAccounts.GetByIdAsync(accountId, cancellationToken)
            ?? throw new KeyNotFoundException($"حساب مجازی با شناسه {accountId} یافت نشد.");

        if (requireActive && !account.IsActive)
            throw new InvalidOperationException($"حساب مجازی «{account.Title}» غیرفعال است.");

        return account;
    }
}