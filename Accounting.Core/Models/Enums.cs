using System;

namespace Accounting.Core.Models;

/// <summary>
/// Legal classification of an accounting counterparty.
/// </summary>
public enum PartyType
{
    /// <summary>
    /// Natural person (individual member, borrower, customer, etc.).
    /// </summary>
    Individual = 1,

    /// <summary>
    /// Legal entity (company, organization, bank, institution, etc.).
    /// </summary>
    Organization = 2
}

/// <summary>
/// Categorizes the purpose of a virtual/ledger account inside the system.
/// </summary>
public enum VirtualAccountType
{
    /// <summary>
    /// Holding virtual account for inbound funds that have entered a RealAccount
    /// but have not yet been allocated to a target virtual account or task.
    /// </summary>
    UnallocatedHolding = 0,

    MemberPersonalBalance = 1,
    FundGeneralPool = 2,
    MembershipFees = 3,
    LoanInstallments = 4,
    OverpaymentRefundHolding = 5,
    PrepaymentCredit = 6,
    Other = 99
}

public enum VirtualTransactionType
{
    /// <summary>
    /// Initial placement of an inbound real transaction's amount into an Unallocated holding virtual account.
    /// </summary>
    InboundToUnallocated = 1,

    /// <summary>
    /// Allocation or transfer from an Unallocated holding account to a target virtual account (e.g., installments, member, refund pool).
    /// </summary>
    AllocationFromUnallocated = 2,

    /// <summary>
    /// Transfer between two virtual accounts (e.g., member savings to loan installment or fund pool).
    /// </summary>
    VirtualTransfer = 3,

    /// <summary>
    /// Outflow/deduction from a virtual account accompanying an outbound real transaction (e.g., overpayment refund payout).
    /// </summary>
    OutboundFromVirtual = 4,

    /// <summary>
    /// Reversal/correction of a previous virtual transaction.
    /// </summary>
    Reversal = 5
}

/// <summary>
/// Direction of a real-world money movement relative to the system owner's real accounts.
/// </summary>
public enum TransactionDirection
{
    /// <summary>
    /// Money entering a real account owned by the system (e.g., member deposit, installment payment).
    /// </summary>
    Inbound = 1,

    /// <summary>
    /// Money leaving a real account owned by the system (e.g., loan disbursement, overpayment refund, withdrawal).
    /// </summary>
    Outbound = 2,

    /// <summary>
    /// Internal transfer between two real accounts owned by the system.
    /// </summary>
    InternalRealTransfer = 3
}

/// <summary>
/// Lifecycle status of a financial transaction, supporting reversals without deleting audit history.
/// </summary>
public enum TransactionStatus
{
    /// <summary>
    /// Valid, posted transaction affecting real and virtual balances.
    /// </summary>
    Posted = 1,

    /// <summary>
    /// Voided/reversed transaction whose financial effect has been negated by a reversal transaction.
    /// </summary>
    Reversed = 2
}

/// <summary>
/// Display-only payment/transfer method label for receipts and reports.
/// </summary>
public enum PaymentMethodDisplay
{
    Cash = 1,
    CardToCard = 2,
    BankTransfer = 3,
    PayaOrSatna = 4,
    Check = 5,
    OnlineGateway = 6,
    Other = 99
}

/// <summary>
/// Categorizes scheduled or operational tasks in the accounting system.
/// </summary>
public enum ScheduledTaskType
{
    /// <summary>
    /// Parent loan obligation containing child installment tasks.
    /// </summary>
    LoanParent = 1,

    /// <summary>
    /// Single installment payment belonging to a parent loan task.
    /// </summary>
    LoanInstallment = 2,

    /// <summary>
    /// Periodic membership fee payment task.
    /// </summary>
    MembershipFee = 3,

    /// <summary>
    /// Task created to refund an overpaid/mistaken excess amount back to a party.
    /// </summary>
    OverpaymentRefund = 4,

    /// <summary>
    /// General accounting, review, or follow-up task.
    /// </summary>
    GeneralTask = 5
}

/// <summary>
/// Execution lifecycle status of a scheduled task.
/// </summary>
public enum TaskExecutionStatus
{
    /// <summary>
    /// Waiting to be started or paid.
    /// </summary>
    Pending = 1,

    /// <summary>
    /// Partially paid or currently in progress.
    /// </summary>
    InProgress = 2,

    /// <summary>
    /// Fully paid or completed.
    /// </summary>
    Completed = 3,

    /// <summary>
    /// Overdue past its scheduled date without completion.
    /// </summary>
    Overdue = 4,

    /// <summary>
    /// Cancelled and no longer expected to execute.
    /// </summary>
    Cancelled = 5
}

/// <summary>
/// Indicates how a scheduled task was created.
/// </summary>
public enum TaskCreationSource
{
    /// <summary>
    /// Generated upfront in bulk (e.g., all installments created when a loan is approved).
    /// </summary>
    UpfrontBatch = 1,

    /// <summary>
    /// Generated automatically by a scheduler on a recurring date (e.g., monthly membership).
    /// </summary>
    AutoScheduled = 2,

    /// <summary>
    /// Manually created by an administrator or operator.
    /// </summary>
    ManualByAdmin = 3,

    /// <summary>
    /// Automatically spawned by the system to handle an overpayment excess.
    /// </summary>
    AutoOverpaymentRule = 4
}