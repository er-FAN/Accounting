using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Accounting.Core.Models;

/// <summary>
/// Unified counterparty entity representing either a natural person (<see cref="IndividualProfile"/>)
/// or a legal organization (<see cref="OrganizationProfile"/>).
/// </summary>
[Table("AccountParties")]
public class AccountParty
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Discriminator specifying whether this party is an Individual or an Organization.
    /// </summary>
    [Required]
    public PartyType PartyType { get; set; }

    /// <summary>
    /// Foreign key to <see cref="IndividualProfile"/> when <see cref="PartyType"/> is <see cref="PartyType.Individual"/>.
    /// </summary>
    public Guid? IndividualId { get; set; }

    [ForeignKey(nameof(IndividualId))]
    public IndividualProfile? Individual { get; set; }

    /// <summary>
    /// Foreign key to <see cref="OrganizationProfile"/> when <see cref="PartyType"/> is <see cref="PartyType.Organization"/>.
    /// </summary>
    public Guid? OrganizationId { get; set; }

    [ForeignKey(nameof(OrganizationId))]
    public OrganizationProfile? Organization { get; set; }

    public bool IsActive { get; set; } = true;

    [Required]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Virtual/ledger accounts owned by or associated with this party.
    /// </summary>
    public ICollection<VirtualAccount> VirtualAccounts { get; set; } = new List<VirtualAccount>();

    /// <summary>
    /// Transactions where this party is the external or internal source.
    /// </summary>
    [InverseProperty(nameof(Transaction.SourceParty))]
    public ICollection<Transaction> OutgoingTransactions { get; set; } = new List<Transaction>();

    /// <summary>
    /// Transactions where this party is the external or internal destination.
    /// </summary>
    [InverseProperty(nameof(Transaction.DestinationParty))]
    public ICollection<Transaction> IncomingTransactions { get; set; } = new List<Transaction>();

    /// <summary>
    /// Scheduled tasks assigned to or owed by this party.
    /// </summary>
    public ICollection<ScheduledTask> AssignedTasks { get; set; } = new List<ScheduledTask>();
}

/// <summary>
/// Stores profile details for a natural person (شخص حقیقی).
/// </summary>
[Table("IndividualProfiles")]
public class IndividualProfile
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string LastName { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? NationalId { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [MaxLength(150)]
    public string? Email { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(64)]
    public string? ExternalBankCardOrIban { get; set; }

    [Required]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<AccountParty> AccountParties { get; set; } = new List<AccountParty>();
}

/// <summary>
/// Stores legal and contact details for an organization (شخص حقوقی).
/// </summary>
[Table("OrganizationProfiles")]
public class OrganizationProfile
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(200)]
    public string LegalName { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? TradeName { get; set; }

    [MaxLength(50)]
    public string? RegistrationNumber { get; set; }

    [MaxLength(50)]
    public string? TaxId { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [MaxLength(150)]
    public string? Email { get; set; }

    [MaxLength(300)]
    public string? Address { get; set; }

    [MaxLength(64)]
    public string? ExternalBankCardOrIban { get; set; }

    [Required]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<AccountParty> AccountParties { get; set; } = new List<AccountParty>();
}