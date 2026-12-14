using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Accounting.Core.Models;

/// <summary>
/// Represents a scheduled or hierarchical accounting task (e.g., a parent Loan task containing
/// child LoanInstallment tasks, a monthly MembershipFee task, or an OverpaymentRefund task).
/// </summary>
[Table("ScheduledTasks")]
public class ScheduledTask
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Descriptive title of the task (e.g., "Loan #104", "Installment 3 of 12", "Overpayment Refund").
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Functional category of this task.
    /// </summary>
    [Required]
    public ScheduledTaskType TaskType { get; set; }

    /// <summary>
    /// How this task was created (upfront batch, auto-scheduled, manual by admin, or auto-overpayment).
    /// </summary>
    [Required]
    public TaskCreationSource CreationSource { get; set; } = TaskCreationSource.ManualByAdmin;

    /// <summary>
    /// Optional self-referencing foreign key to a parent task (e.g., an installment pointing to its parent loan).
    /// Progress of a parent task can be derived from the completion status of its child tasks.
    /// </summary>
    public Guid? ParentTaskId { get; set; }

    [ForeignKey(nameof(ParentTaskId))]
    public ScheduledTask? ParentTask { get; set; }

    /// <summary>
    /// Child tasks belonging to this parent task (e.g., installments of a loan).
    /// </summary>
    [InverseProperty(nameof(ParentTask))]
    public ICollection<ScheduledTask> ChildTasks { get; set; } = new List<ScheduledTask>();

    /// <summary>
    /// Party (individual or organization) responsible for performing or fulfilling this task.
    /// </summary>
    [Required]
    public Guid AssigneePartyId { get; set; }

    [Required]
    [ForeignKey(nameof(AssigneePartyId))]
    public AccountParty AssigneeParty { get; set; } = null!;

    /// <summary>
    /// Target due date and time (UTC) when this task should be executed/paid.
    /// </summary>
    [Required]
    public DateTime ScheduledAtUtc { get; set; }

    /// <summary>
    /// Expected monetary amount for financial tasks (e.g., installment amount, membership fee, or refund amount).
    /// Null for purely non-monetary administrative tasks.
    /// </summary>
    [Column(TypeName = "TEXT")]
    public decimal? ExpectedAmount { get; set; }

    /// <summary>
    /// Current execution status of the task.
    /// </summary>
    [Required]
    public TaskExecutionStatus Status { get; set; } = TaskExecutionStatus.Pending;

    /// <summary>
    /// Optional UTC timestamp when the task was completed.
    /// </summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>
    /// Optional notes or operational remarks.
    /// </summary>
    [MaxLength(500)]
    public string? Notes { get; set; }

    /// <summary>
    /// Allocation lines linking payments/transactions to this task (supports partial payments across multiple transactions).
    /// </summary>
    //public ICollection<TransactionAllocation> TransactionAllocations { get; set; } = new List<TransactionAllocation>();

    public ICollection<VirtualTransaction> VirtualTransactions { get; set; } = new List<VirtualTransaction>();
}