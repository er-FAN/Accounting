using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Accounting.Core.Models;

/// <summary>
/// Represents a ledger movement between a source <see cref="VirtualAccount"/> and a destination
/// <see cref="VirtualAccount"/>, optionally linked to an underlying real <see cref="Transaction"/>
/// and/or <see cref="ScheduledTask"/>.
/// </summary>
[Table("VirtualTransactions")]
public class VirtualTransaction
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [Column(TypeName = "TEXT")]
    public decimal Amount { get; set; }

    [Required]
    public VirtualTransactionType TransactionType { get; set; }

    /// <summary>
    /// Source virtual account debited by this movement.
    /// Null when money enters the system from outside (<see cref="VirtualTransactionType.InboundToUnallocated"/>).
    /// </summary>
    public Guid? SourceVirtualAccountId { get; set; }

    [ForeignKey(nameof(SourceVirtualAccountId))]
    public VirtualAccount? SourceVirtualAccount { get; set; }

    /// <summary>
    /// Destination virtual account credited by this movement.
    /// Null when money leaves the system (<see cref="VirtualTransactionType.OutboundFromVirtual"/>).
    /// </summary>
    public Guid? DestinationVirtualAccountId { get; set; }

    [ForeignKey(nameof(DestinationVirtualAccountId))]
    public VirtualAccount? DestinationVirtualAccount { get; set; }

    /// <summary>
    /// Optional link to the real-world <see cref="Transaction"/> that originated or triggered this virtual movement.
    /// </summary>
    public Guid? RelatedTransactionId { get; set; }

    [ForeignKey(nameof(RelatedTransactionId))]
    public Transaction? RelatedTransaction { get; set; }

    /// <summary>
    /// Optional link to a <see cref="ScheduledTask"/> associated with this virtual allocation/movement.
    /// </summary>
    public Guid? ScheduledTaskId { get; set; }

    [ForeignKey(nameof(ScheduledTaskId))]
    public ScheduledTask? ScheduledTask { get; set; }

    [Required]
    public TransactionStatus Status { get; set; } = TransactionStatus.Posted;

    public Guid? ReversedVirtualTransactionId { get; set; }

    [ForeignKey(nameof(ReversedVirtualTransactionId))]
    public VirtualTransaction? ReversedVirtualTransaction { get; set; }

    [Required]
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    [MaxLength(500)]
    public string? Description { get; set; }



    //public ICollection<TransactionAllocation> Allocations { get; set; } = new List<TransactionAllocation>();
}