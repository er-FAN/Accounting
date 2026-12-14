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
/// Application service for managing virtual (ledger) accounts, the logical sub-accounts that
/// partition the money sitting in the system owner's <see cref="RealAccount"/>s.
/// </summary>
/// <remarks>
/// <see cref="VirtualAccount.Balance"/> is deliberately NOT editable through this service.
/// It must only change as a side effect of posting <see cref="VirtualTransaction"/>s, so that the
/// stored balance always matches the movement history.
/// </remarks>
public interface IVirtualAccountService
{
    /// <summary>
    /// Creates a new virtual account. The opening balance is always zero:
    /// money enters an account exclusively through virtual transactions.
    /// </summary>
    Task<VirtualAccount> CreateAsync(
        VirtualAccount account,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames an existing virtual account. Account type, owner and balance are immutable here,
    /// because changing them after movements exist would silently rewrite the meaning of history.
    /// </summary>

    /// <summary>
    /// Returns the one-and-only fund-wide account of the given pool type,
    /// creating it with a default title when it does not exist yet.
    /// Throws if the type is not a singleton pool type, if more than one account of the type exists,
    /// or if the existing account has been deactivated.
    /// </summary>
    Task<VirtualAccount> GetOrCreateSingletonAsync(
        VirtualAccountType accountType,
        CancellationToken cancellationToken = default);

    Task<VirtualAccount> UpdateAsync(
        Guid accountId,
        VirtualAccount account,
        CancellationToken cancellationToken = default);

    Task<VirtualAccount?> GetByIdAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VirtualAccount>> SearchAsync(
        string? query = null,
        VirtualAccountType? accountType = null,
        Guid? ownerPartyId = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Activates or deactivates an account. An account that still holds a non-zero balance
    /// cannot be deactivated, otherwise that money would be stranded.
    /// </summary>
    Task SetActiveStatusAsync(Guid accountId, bool isActive, CancellationToken cancellationToken = default);
}

public class VirtualAccountService : IVirtualAccountService
{
    private readonly IUnitOfWork _unitOfWork;

    /// <summary>
    /// Fund-wide pool account types: each exists at most once, has no owner party,
    /// and is created on demand with the default title below.
    /// </summary>
    internal static readonly IReadOnlyDictionary<VirtualAccountType, string> SingletonAccountTitles =
        new Dictionary<VirtualAccountType, string>
        {
            [VirtualAccountType.UnallocatedHolding] = "حساب نگهدارنده مبالغ تخصیص‌نیافته",
            [VirtualAccountType.FundGeneralPool] = "حساب عمومی صندوق",
            [VirtualAccountType.MembershipFees] = "حق عضویت",
            [VirtualAccountType.LoanInstallments] = "اقساط وام",
            [VirtualAccountType.OverpaymentRefundHolding] = "اضافه‌پرداختی‌های قابل بازگشت"
        };

    public VirtualAccountService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    // ------------------------------------------------------------------
    // Create
    // ------------------------------------------------------------------

    public async Task<VirtualAccount> CreateAsync(
        VirtualAccount account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (string.IsNullOrWhiteSpace(account.Title))
            throw new ArgumentException("عنوان حساب مجازی الزامی است.", nameof(account));

        if (!Enum.IsDefined(account.AccountType))
            throw new ArgumentException("نوع حساب مجازی نامعتبر است.", nameof(account));

        if (account.Balance != 0m)
            throw new ArgumentException(
                "موجودی حساب مجازی هنگام ساخت باید صفر باشد؛ موجودی فقط با تراکنش مجازی تغییر می‌کند.",
                nameof(account));

        ValidateOwnerRule(account.AccountType, account.OwnerPartyId);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        if (account.OwnerPartyId.HasValue)
        {
            var owner = await _unitOfWork.AccountParties.GetByIdAsync(account.OwnerPartyId.Value, cancellationToken)
                ?? throw new KeyNotFoundException($"طرف حساب با شناسه {account.OwnerPartyId} یافت نشد.");

            if (!owner.IsActive)
                throw new InvalidOperationException("طرف حساب مالک غیرفعال است.");
        }

        if (SingletonAccountTitles.ContainsKey(account.AccountType) &&
        await _unitOfWork.VirtualAccounts.Query()
            .AnyAsync(a => a.AccountType == account.AccountType, cancellationToken))
            {
                throw new InvalidOperationException("از این نوع حساب مجازی فقط یک حساب می‌تواند وجود داشته باشد.");
            }

        account.Title = account.Title.Trim();
        account.IsActive = true;
        account.CreatedAtUtc = DateTime.UtcNow;

        await _unitOfWork.VirtualAccounts.AddAsync(account, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return account;
    }

    // ------------------------------------------------------------------
    // Update
    // ------------------------------------------------------------------

    public async Task<VirtualAccount> UpdateAsync(
        Guid accountId,
        VirtualAccount account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (string.IsNullOrWhiteSpace(account.Title))
            throw new ArgumentException("عنوان حساب مجازی الزامی است.", nameof(account));

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var stored = await _unitOfWork.VirtualAccounts.GetByIdAsync(accountId, cancellationToken)
            ?? throw new KeyNotFoundException($"حساب مجازی با شناسه {accountId} یافت نشد.");

        // Only the title is editable; type, owner and balance are intentionally left untouched.
        stored.Title = account.Title.Trim();

        _unitOfWork.VirtualAccounts.Update(stored);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return stored;
    }

    // ------------------------------------------------------------------
    // Query
    // ------------------------------------------------------------------

    public async Task<VirtualAccount?> GetByIdAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.VirtualAccounts.Query()
            .Include(a => a.OwnerParty)
            .FirstOrDefaultAsync(a => a.Id == accountId, cancellationToken);
    }

    public async Task<IReadOnlyList<VirtualAccount>> SearchAsync(
        string? query = null,
        VirtualAccountType? accountType = null,
        Guid? ownerPartyId = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default)
    {
        var q = _unitOfWork.VirtualAccounts.Query()
            .AsNoTracking()
            .Include(a => a.OwnerParty)
            .AsQueryable();

        if (accountType.HasValue)
            q = q.Where(a => a.AccountType == accountType.Value);

        if (ownerPartyId.HasValue)
            q = q.Where(a => a.OwnerPartyId == ownerPartyId.Value);

        if (isActive.HasValue)
            q = q.Where(a => a.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(a => a.Title.Contains(term));
        }

        // Ordering is done on the title only: SQLite stores decimals as TEXT,
        // so ordering by balance in SQL would sort lexicographically, not numerically.
        return await q.OrderBy(a => a.Title).ToListAsync(cancellationToken);
    }

    public async Task<VirtualAccount> GetOrCreateSingletonAsync(
    VirtualAccountType accountType,
    CancellationToken cancellationToken = default)
    {
        if (!SingletonAccountTitles.TryGetValue(accountType, out var defaultTitle))
            throw new ArgumentException("این نوع حساب مجازی یکتا نیست.", nameof(accountType));

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var existing = await _unitOfWork.VirtualAccounts.Query()
            .Where(a => a.AccountType == accountType)
            .ToListAsync(cancellationToken);

        if (existing.Count > 1)
            throw new InvalidOperationException(
                $"بیش از یک حساب مجازی از نوع {accountType} وجود دارد؛ داده‌ها را بررسی کنید.");

        if (existing.Count == 1)
        {
            // A deliberately deactivated pool is never re-activated silently.
            if (!existing[0].IsActive)
                throw new InvalidOperationException(
                    $"حساب مجازی یکتای {accountType} غیرفعال است؛ ابتدا آن را فعال کنید.");

            return existing[0];
        }

        var account = new VirtualAccount
        {
            Title = defaultTitle,
            AccountType = accountType,
            OwnerPartyId = null
        };

        await _unitOfWork.VirtualAccounts.AddAsync(account, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return account;
    }


    // ------------------------------------------------------------------
    // Status
    // ------------------------------------------------------------------

    public async Task SetActiveStatusAsync(Guid accountId, bool isActive, CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var account = await _unitOfWork.VirtualAccounts.GetByIdAsync(accountId, cancellationToken)
            ?? throw new KeyNotFoundException($"حساب مجازی با شناسه {accountId} یافت نشد.");

        if (!isActive && account.Balance != 0m)
            throw new InvalidOperationException(
                "حساب مجازی دارای موجودی غیرصفر را نمی‌توان غیرفعال کرد؛ ابتدا موجودی را منتقل کنید.");

        account.IsActive = isActive;
        _unitOfWork.VirtualAccounts.Update(account);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Enforces which account types must, or must not, have an owner party.
    /// Per-member types need an owner; fund-wide pools must stay ownerless.
    /// All other types are unrestricted. Adjust this single method to change the rules.
    /// </summary>
    private static void ValidateOwnerRule(VirtualAccountType type, Guid? ownerPartyId)
    {
        // Fund-wide pools never have an owner.
        if (SingletonAccountTitles.ContainsKey(type))
        {
            if (ownerPartyId.HasValue)
                throw new ArgumentException("حساب‌های مشترک صندوق نباید مالک داشته باشند.");
            return;
        }

        // Per-member types always need an owner. "Other" is unrestricted.
        if (type is VirtualAccountType.MemberPersonalBalance or VirtualAccountType.PrepaymentCredit
            && !ownerPartyId.HasValue)
        {
            throw new ArgumentException("این نوع حساب مجازی باید مالک (طرف حساب) داشته باشد.");
        }
    }
}