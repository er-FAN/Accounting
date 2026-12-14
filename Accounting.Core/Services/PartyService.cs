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
/// Application service for managing counterparties (individuals and organizations).
/// </summary>
public interface IPartyService
{
    /// <summary>
    /// Creates a new individual party from the supplied profile.
    /// The profile is normalized (trimmed, blanks become null) and then persisted as-is.
    /// </summary>
    Task<AccountParty> CreateIndividualAsync(
        IndividualProfile profile,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new organization party from the supplied profile.
    /// The profile is normalized (trimmed, blanks become null) and then persisted as-is.
    /// </summary>
    Task<AccountParty> CreateOrganizationAsync(
        OrganizationProfile profile,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the individual profile of an existing party with the values from <paramref name="profile"/>.
    /// Only the editable fields are copied; Id and CreatedAtUtc of the stored profile are preserved.
    /// </summary>
    Task<AccountParty> UpdateIndividualAsync(
        Guid partyId,
        IndividualProfile profile,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the organization profile of an existing party with the values from <paramref name="profile"/>.
    /// Only the editable fields are copied; Id and CreatedAtUtc of the stored profile are preserved.
    /// </summary>
    Task<AccountParty> UpdateOrganizationAsync(
        Guid partyId,
        OrganizationProfile profile,
        CancellationToken cancellationToken = default);

    Task<AccountParty?> GetByIdAsync(Guid partyId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AccountParty>> SearchAsync(
        string? query = null,
        PartyType? partyType = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default);

    Task SetActiveStatusAsync(Guid partyId, bool isActive, CancellationToken cancellationToken = default);
}

public class PartyService : IPartyService
{
    private readonly IUnitOfWork _unitOfWork;

    public PartyService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    // ------------------------------------------------------------------
    // Create
    // ------------------------------------------------------------------

    public async Task<AccountParty> CreateIndividualAsync(
        IndividualProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        NormalizeIndividual(profile);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        // The party links to the profile through both the navigation property and the FK,
        // so the relationship is consistent even before the first SaveChanges.
        var party = new AccountParty
        {
            PartyType = PartyType.Individual,
            IsActive = true,
            Individual = profile,
            IndividualId = profile.Id
        };

        await _unitOfWork.IndividualProfiles.AddAsync(profile, cancellationToken);
        await _unitOfWork.AccountParties.AddAsync(party, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return party;
    }

    public async Task<AccountParty> CreateOrganizationAsync(
        OrganizationProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        NormalizeOrganization(profile);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var party = new AccountParty
        {
            PartyType = PartyType.Organization,
            IsActive = true,
            Organization = profile,
            OrganizationId = profile.Id
        };

        await _unitOfWork.OrganizationProfiles.AddAsync(profile, cancellationToken);
        await _unitOfWork.AccountParties.AddAsync(party, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return party;
    }

    // ------------------------------------------------------------------
    // Update
    // ------------------------------------------------------------------

    public async Task<AccountParty> UpdateIndividualAsync(
        Guid partyId,
        IndividualProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        NormalizeIndividual(profile);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var party = await _unitOfWork.AccountParties.Query()
            .Include(p => p.Individual)
            .FirstOrDefaultAsync(p => p.Id == partyId, cancellationToken)
            ?? throw new KeyNotFoundException($"طرف حساب با شناسه {partyId} یافت نشد.");

        if (party.PartyType != PartyType.Individual || party.Individual == null)
            throw new InvalidOperationException("طرف حساب انتخاب‌شده از نوع حقیقی نیست.");

        // Copy only the editable fields onto the tracked entity.
        var stored = party.Individual;
        stored.FirstName = profile.FirstName;
        stored.LastName = profile.LastName;
        stored.NationalId = profile.NationalId;
        stored.PhoneNumber = profile.PhoneNumber;
        stored.Email = profile.Email;
        stored.Address = profile.Address;
        stored.ExternalBankCardOrIban = profile.ExternalBankCardOrIban;

        _unitOfWork.IndividualProfiles.Update(stored);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return party;
    }

    public async Task<AccountParty> UpdateOrganizationAsync(
        Guid partyId,
        OrganizationProfile profile,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        NormalizeOrganization(profile);

        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var party = await _unitOfWork.AccountParties.Query()
            .Include(p => p.Organization)
            .FirstOrDefaultAsync(p => p.Id == partyId, cancellationToken)
            ?? throw new KeyNotFoundException($"طرف حساب با شناسه {partyId} یافت نشد.");

        if (party.PartyType != PartyType.Organization || party.Organization == null)
            throw new InvalidOperationException("طرف حساب انتخاب‌شده از نوع سازمانی نیست.");

        var stored = party.Organization;
        stored.LegalName = profile.LegalName;
        stored.TradeName = profile.TradeName;
        stored.RegistrationNumber = profile.RegistrationNumber;
        stored.TaxId = profile.TaxId;
        stored.PhoneNumber = profile.PhoneNumber;
        stored.Email = profile.Email;
        stored.Address = profile.Address;
        stored.ExternalBankCardOrIban = profile.ExternalBankCardOrIban;

        _unitOfWork.OrganizationProfiles.Update(stored);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return party;
    }

    // ------------------------------------------------------------------
    // Query
    // ------------------------------------------------------------------

    public async Task<AccountParty?> GetByIdAsync(Guid partyId, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.AccountParties.Query()
            .Include(p => p.Individual)
            .Include(p => p.Organization)
            .FirstOrDefaultAsync(p => p.Id == partyId, cancellationToken);
    }

    public async Task<IReadOnlyList<AccountParty>> SearchAsync(
        string? query = null,
        PartyType? partyType = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default)
    {
        var q = _unitOfWork.AccountParties.Query()
            .Include(p => p.Individual)
            .Include(p => p.Organization)
            .AsQueryable();

        if (partyType.HasValue)
            q = q.Where(p => p.PartyType == partyType.Value);

        if (isActive.HasValue)
            q = q.Where(p => p.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();

            q = q.Where(p =>
                (p.Individual != null &&
                    ((p.Individual.FirstName + " " + p.Individual.LastName).Contains(term) ||
                     (p.Individual.NationalId != null && p.Individual.NationalId.Contains(term)) ||
                     (p.Individual.PhoneNumber != null && p.Individual.PhoneNumber.Contains(term)))) ||
                (p.Organization != null &&
                    (p.Organization.LegalName.Contains(term) ||
                     (p.Organization.TradeName != null && p.Organization.TradeName.Contains(term)) ||
                     (p.Organization.RegistrationNumber != null && p.Organization.RegistrationNumber.Contains(term)) ||
                     (p.Organization.TaxId != null && p.Organization.TaxId.Contains(term)) ||
                     (p.Organization.PhoneNumber != null && p.Organization.PhoneNumber.Contains(term)))));
        }

        // DisplayName is not a database column, so we sort by the underlying columns
        // (individual last name, or organization legal name) to keep the ordering translatable to SQL.
        return await q
            .OrderBy(p => p.Individual != null ? p.Individual.LastName : p.Organization!.LegalName)
            .ToListAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Status
    // ------------------------------------------------------------------

    public async Task SetActiveStatusAsync(Guid partyId, bool isActive, CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await _unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken);

        var party = await _unitOfWork.AccountParties.GetByIdAsync(partyId, cancellationToken)
            ?? throw new KeyNotFoundException($"طرف حساب با شناسه {partyId} یافت نشد.");

        party.IsActive = isActive;
        _unitOfWork.AccountParties.Update(party);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Validates the required fields and trims every text field of the profile in place.
    /// Optional fields that are blank are converted to null.
    /// </summary>
    private static void NormalizeIndividual(IndividualProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.FirstName))
            throw new ArgumentException("نام عضو الزامی است.", nameof(profile));

        if (string.IsNullOrWhiteSpace(profile.LastName))
            throw new ArgumentException("نام خانوادگی عضو الزامی است.", nameof(profile));

        profile.FirstName = profile.FirstName.Trim();
        profile.LastName = profile.LastName.Trim();
        profile.NationalId = Clean(profile.NationalId);
        profile.PhoneNumber = Clean(profile.PhoneNumber);
        profile.Email = Clean(profile.Email);
        profile.Address = Clean(profile.Address);
        profile.ExternalBankCardOrIban = Clean(profile.ExternalBankCardOrIban);
    }

    /// <summary>
    /// Validates the required fields and trims every text field of the profile in place.
    /// Optional fields that are blank are converted to null.
    /// </summary>
    private static void NormalizeOrganization(OrganizationProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.LegalName))
            throw new ArgumentException("نام سازمان الزامی است.", nameof(profile));

        profile.LegalName = profile.LegalName.Trim();
        profile.TradeName = Clean(profile.TradeName);
        profile.RegistrationNumber = Clean(profile.RegistrationNumber);
        profile.TaxId = Clean(profile.TaxId);
        profile.PhoneNumber = Clean(profile.PhoneNumber);
        profile.Email = Clean(profile.Email);
        profile.Address = Clean(profile.Address);
        profile.ExternalBankCardOrIban = Clean(profile.ExternalBankCardOrIban);
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}