//using System;
//using System.ComponentModel.DataAnnotations;
//using System.ComponentModel.DataAnnotations.Schema;

//namespace Accounting.Core.Models;

///// <summary>
///// Junction and breakdown entity linking a <see cref="Transaction"/> to its target <see cref="VirtualAccount"/>
///// and optionally to a <see cref="ScheduledTask"/>.
///// Supports:
///// 1) Splitting one transaction across multiple installments/tasks and virtual accounts.
///// 2) Partial payments where multiple transactions contribute to a single task.
///// 3) Routing excess/overpaid amounts to an overpayment virtual account and refund task.
///// </summary>
//[Table("TransactionAllocations")]
//public class TransactionAllocation
//{
//    [Key]
//    public Guid Id { get; set; } = Guid.NewGuid();

//    /// <summary>
//    /// Foreign key to the parent <see cref="Transaction"/> being allocated.
//    /// </summary>
//    [Required]
//    public Guid TransactionId { get; set; }

//    [Required]
//    [ForeignKey(nameof(TransactionId))]
//    public Transaction Transaction { get; set; } = null!;

//    /// <summary>
//    /// Foreign key to the <see cref="VirtualAccount"/> credited (on inbound) or debited (on outbound) by this portion.
//    /// </summary>
//    [Required]
//    public Guid VirtualAccountId { get; set; }

//    [Required]
//    [ForeignKey(nameof(VirtualAccountId))]
//    public VirtualAccount VirtualAccount { get; set; } = null!;

//    /// <summary>
//    /// Optional foreign key to the <see cref="ScheduledTask"/> settled or partially settled by this portion
//    /// (e.g., a specific loan installment, membership fee, or overpayment refund task).
//    /// Null when depositing directly into a member's personal savings virtual account with no predefined task.
//    /// </summary>
//    public Guid? ScheduledTaskId { get; set; }

//    [ForeignKey(nameof(ScheduledTaskId))]
//    public ScheduledTask? ScheduledTask { get; set; }

//    /// <summary>
//    /// Exact monetary amount allocated in this line item.
//    /// </summary>
//    [Required]
//    [Column(TypeName = "TEXT")]
//    public decimal AllocatedAmount { get; set; }

//    /// <summary>
//    /// Clear description of what this allocated portion was used for.
//    /// </summary>
//    [MaxLength(300)]
//    public string? PurposeNote { get; set; }

//    [Required]
//    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
	
//	public Guid? VirtualTransactionId { get; set; }

//	[ForeignKey(nameof(VirtualTransactionId))]
//	public VirtualTransaction? VirtualTransaction { get; set; }
//}