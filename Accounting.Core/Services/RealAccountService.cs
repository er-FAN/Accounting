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
/// Application service for managing the system owner's real-world accounts
/// (bank accounts, cards, and physical cash boxes).
/// </summary>
/// <remarks>
/// <see cref="RealAccount.CurrentBalance"/> is deliberately NOT editable through this service.
/// It must only change as a side effect of posting transactions, so that the stored balance
/// always stays consistent with the transaction history.
/// </remarks>
public interface IRealAccountService
{
    /// <summary>
    /// Creates a new real account. <see cref="RealAccount.CurrentBalance"/> of the supplied model
    /// The opening balance must be zero.
    /// </summary>
    Task<RealAccount> CreateAsync(
        RealAccount account,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the descriptive fields (title, bank name, account/card number) of an existing account.
    /// Balance, activation state, Id and creation date of the stored entity are never touched.
    /// </summary>
    Task<RealAccount> UpdateAsync(
        Guid accountId,
        RealAccount account,
        CancellationToken cancellationToken = default);

    Task<RealAccount?> GetByIdAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RealAccount>> SearchAsync(
        string? query = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default);

    Task SetActiveStatusAsync(Guid accountId, bool isActive, CancellationToken cancellationToken = default);
}

public class RealAccountService : IRealAccountService
{
    private readonly IUnitOfWork _unitOfWork;

    public RealAccountService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    // ------------------------------------------------------------------
    // Create
    // ------------------------------------------------------------------

    public async Task<RealAccount> CreateAsync(
        RealAccount account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        Normalize(account);

        if (account.CurrentBalance != 0m)
            throw new ArgumentException(
                "موجودی حساب واقعی هنگام ساخت باید صفر باشد؛ موجودی فقط با ثبت تراکنش تغییر می‌کند.",
                nameof(account));

        // Serializable isolation (the default of BeginTransactionAsync) makes the
        // duplicate check and the insert behave as one atomic step.
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        await EnsureAccountNumberIsUniqueAsync(account.AccountOrCardNumber, excludedAccountId: null, cancellationToken);

        account.IsActive = true;
        account.CreatedAtUtc = DateTime.UtcNow;

        await _unitOfWork.RealAccounts.AddAsync(account, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return account;
    }

    // ------------------------------------------------------------------
    // Update
    // ------------------------------------------------------------------

    public async Task<RealAccount> UpdateAsync(
        Guid accountId,
        RealAccount account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        Normalize(account);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var stored = await _unitOfWork.RealAccounts.GetByIdAsync(accountId, cancellationToken)
            ?? throw new KeyNotFoundException($"حساب واقعی با شناسه {accountId} یافت نشد.");

        await EnsureAccountNumberIsUniqueAsync(account.AccountOrCardNumber, excludedAccountId: accountId, cancellationToken);

        // Copy only the editable descriptive fields onto the tracked entity.
        stored.Title = account.Title;
        stored.BankName = account.BankName;
        stored.AccountOrCardNumber = account.AccountOrCardNumber;

        _unitOfWork.RealAccounts.Update(stored);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return stored;
    }

    // ------------------------------------------------------------------
    // Query
    // ------------------------------------------------------------------

    public Task<RealAccount?> GetByIdAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        return _unitOfWork.RealAccounts.GetByIdAsync(accountId, cancellationToken);
    }

    public async Task<IReadOnlyList<RealAccount>> SearchAsync(
        string? query = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default)
    {
        var q = _unitOfWork.RealAccounts.Query().AsNoTracking();

        if (isActive.HasValue)
            q = q.Where(a => a.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();

            q = q.Where(a =>
                a.Title.Contains(term) ||
                (a.BankName != null && a.BankName.Contains(term)) ||
                (a.AccountOrCardNumber != null && a.AccountOrCardNumber.Contains(term)));
        }

        // Ordering is done on the title only: SQLite stores decimals as TEXT,
        // so ordering by balance in SQL would sort lexicographically, not numerically.
        return await q.OrderBy(a => a.Title).ToListAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Status
    // ------------------------------------------------------------------

    public async Task SetActiveStatusAsync(Guid accountId, bool isActive, CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var account = await _unitOfWork.RealAccounts.GetByIdAsync(accountId, cancellationToken)
            ?? throw new KeyNotFoundException($"حساب واقعی با شناسه {accountId} یافت نشد.");

        // Deactivation is allowed regardless of the current balance.
        account.IsActive = isActive;
        _unitOfWork.RealAccounts.Update(account);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Throws when another account (active or not) already uses the given account/card number.
    /// </summary>
    private async Task EnsureAccountNumberIsUniqueAsync(
        string? accountOrCardNumber,
        Guid? excludedAccountId,
        CancellationToken cancellationToken)
    {
        if (accountOrCardNumber is null)
            return;

        var exists = await _unitOfWork.RealAccounts.Query()
            .AnyAsync(a =>
                a.AccountOrCardNumber == accountOrCardNumber &&
                (excludedAccountId == null || a.Id != excludedAccountId),
                cancellationToken);

        if (exists)
            throw new InvalidOperationException("حساب دیگری با همین شماره حساب یا کارت قبلاً ثبت شده است.");
    }

    /// <summary>
    /// Validates required fields and normalizes text fields in place.
    /// The account/card number is stored in a canonical form (no spaces or hyphens, upper-case)
    /// so that "6037 9917-..." and "60379917..." are recognized as the same number.
    /// </summary>
    private static void Normalize(RealAccount account)
    {
        if (string.IsNullOrWhiteSpace(account.Title))
            throw new ArgumentException("عنوان حساب الزامی است.", nameof(account));

        account.Title = account.Title.Trim();
        account.BankName = Clean(account.BankName);
        account.AccountOrCardNumber = NormalizeAccountNumber(account.AccountOrCardNumber);
    }

    private static string? NormalizeAccountNumber(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var canonical = new string(value.Where(ch => !char.IsWhiteSpace(ch) && ch != '-').ToArray());
        return canonical.Length == 0 ? null : canonical.ToUpperInvariant();
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}