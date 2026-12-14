using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Accounting.Core.Models;

/// <summary>
/// Represents a real-world bank account, card, or physical cash box owned and controlled by the system owner
/// (e.g., the Qard al-Hasan fund's bank account). Acts as the physical entry and exit point of money.
/// </summary>
[Table("RealAccounts")]
public class RealAccount
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Descriptive name of the real account (e.g., "Melli Bank Main Card", "Physical Cash Box").
    /// </summary>
    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Optional bank name or institution holding this real account.
    /// </summary>
    [MaxLength(100)]
    public string? BankName { get; set; }

    /// <summary>
    /// Optional account number, card number, or IBAN for reconciliation.
    /// </summary>
    [MaxLength(64)]
    public string? AccountOrCardNumber { get; set; }

    /// <summary>
    /// Current real balance tracked in the system. Automatically increases on inbound transactions
    /// and decreases on outbound transactions.
    /// </summary>
    [Required]
    [Column(TypeName = "TEXT")]
    public decimal CurrentBalance { get; set; } = 0m;

    public bool IsActive { get; set; } = true;

    [Required]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Represents a logical/ledger sub-account inside the system used to partition and track
/// who owns or what purpose is assigned to the money sitting in <see cref="RealAccount"/>s
/// (e.g., a member's personal savings account, loan installments pool, membership pool, or overpayment refund pool).
/// </summary>
[Table("VirtualAccounts")]
public class VirtualAccount
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Human-readable title of the virtual account (e.g., "Ali Rezaei - Savings", "Loan Installments Pool").
    /// </summary>
    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Functional classification of this virtual account.
    /// </summary>
    [Required]
    public VirtualAccountType AccountType { get; set; }

    /// <summary>
    /// Optional foreign key to the <see cref="AccountParty"/> owning this virtual account.
    /// Populated for member-specific balances or party credits; null for fund-wide pool accounts.
    /// </summary>
    public Guid? OwnerPartyId { get; set; }

    [ForeignKey(nameof(OwnerPartyId))]
    public AccountParty? OwnerParty { get; set; }

    /// <summary>
    /// Current ledger balance of this virtual account.
    /// </summary>
    [Required]
    [Column(TypeName = "TEXT")]
    public decimal Balance { get; set; } = 0m;

    public bool IsActive { get; set; } = true;

    [Required]
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Transaction allocation lines that credited or debited this virtual account.
    /// </summary>
    //public ICollection<TransactionAllocation> Allocations { get; set; } = new List<TransactionAllocation>();
	
	[InverseProperty(nameof(VirtualTransaction.SourceVirtualAccount))]
	public ICollection<VirtualTransaction> OutgoingVirtualTransactions { get; set; } = new List<VirtualTransaction>();

	[InverseProperty(nameof(VirtualTransaction.DestinationVirtualAccount))]
	public ICollection<VirtualTransaction> IncomingVirtualTransactions { get; set; } = new List<VirtualTransaction>();
}