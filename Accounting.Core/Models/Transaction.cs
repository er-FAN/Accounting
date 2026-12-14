using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Accounting.Core.Models;

/// <summary>
/// Represents a posted financial transaction recording money movement between a source party
/// and a destination party, impacting the system owner's <see cref="RealAccount"/>(s)
/// and subsequently partitioned across <see cref="VirtualAccount"/>s and <see cref="ScheduledTask"/>s.
/// </summary>
[Table("Transactions")]
public class Transaction
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Total monetary amount of this transaction (stored as TEXT in SQLite for exact decimal precision).
    /// </summary>
    [Required]
    [Column(TypeName = "TEXT")]
    public decimal Amount { get; set; }

    /// <summary>
    /// Direction of the transaction relative to the system owner's real accounts.
    /// </summary>
    [Required]
    public TransactionDirection Direction { get; set; }

    /// <summary>
    /// Source party (payer/sender) of the transaction.
    /// </summary>
    [Required]
    public Guid SourcePartyId { get; set; }

    [Required]
    [ForeignKey(nameof(SourcePartyId))]
    public AccountParty SourceParty { get; set; } = null!;

    /// <summary>
    /// Destination party (payee/receiver) of the transaction.
    /// </summary>
    [Required]
    public Guid DestinationPartyId { get; set; }

    [Required]
    [ForeignKey(nameof(DestinationPartyId))]
    public AccountParty DestinationParty { get; set; } = null!;

    /// <summary>
    /// Real account credited on inbound transactions (or receiving side of internal real transfers).
    /// </summary>
    public Guid? DestinationRealAccountId { get; set; }

    [ForeignKey(nameof(DestinationRealAccountId))]
    public RealAccount? DestinationRealAccount { get; set; }

    /// <summary>
    /// Real account debited on outbound transactions (or sending side of internal real transfers).
    /// </summary>
    public Guid? SourceRealAccountId { get; set; }

    [ForeignKey(nameof(SourceRealAccountId))]
    public RealAccount? SourceRealAccount { get; set; }

    /// <summary>
    /// Display-only payment method indicator (e.g., CardToCard, Cash, PayaOrSatna).
    /// </summary>
    public PaymentMethodDisplay PaymentMethod { get; set; } = PaymentMethodDisplay.CardToCard;

    /// <summary>
    /// Optional bank tracking or receipt reference code.
    /// </summary>
    [MaxLength(100)]
    public string? TrackingCode { get; set; }

    /// <summary>
    /// UTC date and time when the transaction occurred.
    /// </summary>
    [Required]
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Operational status (Posted or Reversed) to support non-destructive error correction.
    /// </summary>
    [Required]
    public TransactionStatus Status { get; set; } = TransactionStatus.Posted;

    /// <summary>
    /// If this transaction reverses an earlier erroneous transaction, references the original transaction ID.
    /// </summary>
    public Guid? ReversedTransactionId { get; set; }

    [ForeignKey(nameof(ReversedTransactionId))]
    public Transaction? ReversedTransaction { get; set; }

    /// <summary>
    /// Optional human-readable memo or audit note.
    /// </summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>
    /// Ledger movements (allocations, payouts, reversals) caused by or linked to this transaction.
    /// </summary>
    public ICollection<VirtualTransaction> VirtualTransactions { get; set; } = new List<VirtualTransaction>();

    /// <summary>
    /// Breakdown lines showing how this transaction's amount was distributed across
    /// virtual accounts and scheduled tasks. Any remaining difference (Amount - sum of allocations)
    /// represents the currently unallocated amount awaiting admin assignment.
    /// </summary>
    //public ICollection<TransactionAllocation> Allocations { get; set; } = new List<TransactionAllocation>();
}