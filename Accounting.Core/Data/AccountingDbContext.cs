using Accounting.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace Accounting.Core.Data;

/// <summary>
/// Entity Framework Core DbContext configured for SQLite with decimal-to-TEXT conversions,
/// referential integrity rules, and check constraints.
/// </summary>
public class AccountingDbContext : DbContext
{
    public AccountingDbContext(DbContextOptions<AccountingDbContext> options)
        : base(options)
    {
    }

    public DbSet<AccountParty> AccountParties => Set<AccountParty>();
    public DbSet<IndividualProfile> IndividualProfiles => Set<IndividualProfile>();
    public DbSet<OrganizationProfile> OrganizationProfiles => Set<OrganizationProfile>();
    public DbSet<RealAccount> RealAccounts => Set<RealAccount>();
    public DbSet<VirtualAccount> VirtualAccounts => Set<VirtualAccount>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<ScheduledTask> ScheduledTasks => Set<ScheduledTask>();
    //public DbSet<TransactionAllocation> TransactionAllocations => Set<TransactionAllocation>();
	public DbSet<VirtualTransaction> VirtualTransactions => Set<VirtualTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 1. AccountParty configuration
        modelBuilder.Entity<AccountParty>(entity =>
        {
            entity.HasOne(p => p.Individual)
                  .WithMany(i => i.AccountParties)
                  .HasForeignKey(p => p.IndividualId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.Organization)
                  .WithMany(o => o.AccountParties)
                  .HasForeignKey(p => p.OrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_AccountParty_ExactOneProfile",
                "([PartyType] = 1 AND [IndividualId] IS NOT NULL AND [OrganizationId] IS NULL) OR " +
                "([PartyType] = 2 AND [OrganizationId] IS NOT NULL AND [IndividualId] IS NULL)"));

            entity.HasIndex(p => p.IndividualId);
            entity.HasIndex(p => p.OrganizationId);
        });

        modelBuilder.Entity<IndividualProfile>(entity =>
        {
            entity.HasIndex(i => i.NationalId)
                  .IsUnique()
                  .HasFilter("[NationalId] IS NOT NULL");
        });

        modelBuilder.Entity<OrganizationProfile>(entity =>
        {
            entity.HasIndex(o => o.TaxId)
                  .IsUnique()
                  .HasFilter("[TaxId] IS NOT NULL");
        });

        // 2. RealAccount & VirtualAccount configuration
        modelBuilder.Entity<RealAccount>(entity =>
        {
            entity.Property(r => r.CurrentBalance)
                  .HasConversion<string>()
                  .HasColumnType("TEXT");
        });

        modelBuilder.Entity<RealAccount>()
        .HasIndex(a => a.AccountOrCardNumber)
        .IsUnique()
        .HasFilter("[AccountOrCardNumber] IS NOT NULL");

        modelBuilder.Entity<VirtualAccount>(entity =>
        {
            entity.Property(v => v.Balance)
                  .HasConversion<string>()
                  .HasColumnType("TEXT");

            entity.HasOne(v => v.OwnerParty)
                  .WithMany(p => p.VirtualAccounts)
                  .HasForeignKey(v => v.OwnerPartyId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(v => v.OwnerPartyId);
            entity.HasIndex(v => v.AccountType);
        });

        // 3. Transaction configuration
        modelBuilder.Entity<Transaction>(entity =>
        {
            entity.Property(tr => tr.Amount)
                  .HasConversion<string>()
                  .HasColumnType("TEXT");

            entity.HasOne(tr => tr.SourceParty)
                  .WithMany(p => p.OutgoingTransactions)
                  .HasForeignKey(tr => tr.SourcePartyId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(tr => tr.DestinationParty)
                  .WithMany(p => p.IncomingTransactions)
                  .HasForeignKey(tr => tr.DestinationPartyId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(tr => tr.SourceRealAccount)
                  .WithMany()
                  .HasForeignKey(tr => tr.SourceRealAccountId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(tr => tr.DestinationRealAccount)
                  .WithMany()
                  .HasForeignKey(tr => tr.DestinationRealAccountId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(tr => tr.ReversedTransaction)
                  .WithMany()
                  .HasForeignKey(tr => tr.ReversedTransactionId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Transaction_DifferentParties",
                    "[SourcePartyId] <> [DestinationPartyId]");

                t.HasCheckConstraint(
                    "CK_Transaction_RealAccountPresence",
                    "([Direction] = 1 AND [DestinationRealAccountId] IS NOT NULL) OR " +
                    "([Direction] = 2 AND [SourceRealAccountId] IS NOT NULL) OR " +
                    "([Direction] = 3 AND [SourceRealAccountId] IS NOT NULL AND [DestinationRealAccountId] IS NOT NULL)");
            });

            entity.HasIndex(tr => tr.OccurredAtUtc);
            entity.HasIndex(tr => tr.SourcePartyId);
            entity.HasIndex(tr => tr.DestinationPartyId);
            entity.HasIndex(tr => tr.Status);
        });

        // 4. ScheduledTask (hierarchical parent/child tasks)
        modelBuilder.Entity<ScheduledTask>(entity =>
        {
            entity.Property(t => t.ExpectedAmount)
                  .HasConversion<string>()
                  .HasColumnType("TEXT");

            entity.HasOne(t => t.ParentTask)
                  .WithMany(p => p.ChildTasks)
                  .HasForeignKey(t => t.ParentTaskId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.AssigneeParty)
                  .WithMany(p => p.AssignedTasks)
                  .HasForeignKey(t => t.AssigneePartyId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(t => new { t.Status, t.ScheduledAtUtc });
            entity.HasIndex(t => t.ParentTaskId);
            entity.HasIndex(t => t.AssigneePartyId);
        });

        // 5. TransactionAllocation (junction between Transaction, VirtualAccount, and ScheduledTask)
        //modelBuilder.Entity<TransactionAllocation>(entity =>
        //{
        //    entity.Property(a => a.AllocatedAmount)
        //          .HasConversion<string>()
        //          .HasColumnType("TEXT");

        //    entity.HasOne(a => a.Transaction)
        //          .WithMany(tr => tr.Allocations)
        //          .HasForeignKey(a => a.TransactionId)
        //          .OnDelete(DeleteBehavior.Restrict);

        //    entity.HasOne(a => a.VirtualAccount)
        //          .WithMany(v => v.Allocations)
        //          .HasForeignKey(a => a.VirtualAccountId)
        //          .OnDelete(DeleteBehavior.Restrict);

        //    entity.HasOne(a => a.ScheduledTask)
        //          .WithMany(t => t.TransactionAllocations)
        //          .HasForeignKey(a => a.ScheduledTaskId)
        //          .OnDelete(DeleteBehavior.Restrict);

        //    entity.HasIndex(a => a.TransactionId);
        //    entity.HasIndex(a => a.VirtualAccountId);
        //    entity.HasIndex(a => a.ScheduledTaskId);
        //});
		
		modelBuilder.Entity<VirtualTransaction>(entity =>
		{
			entity.Property(vt => vt.Amount)
				.HasConversion<string>()
				.HasColumnType("TEXT");
		
			entity.HasOne(vt => vt.SourceVirtualAccount)
				.WithMany(v => v.OutgoingVirtualTransactions)
				.HasForeignKey(vt => vt.SourceVirtualAccountId)
				.OnDelete(DeleteBehavior.Restrict);
		
			entity.HasOne(vt => vt.DestinationVirtualAccount)
				.WithMany(v => v.IncomingVirtualTransactions)
				.HasForeignKey(vt => vt.DestinationVirtualAccountId)
				.OnDelete(DeleteBehavior.Restrict);
		
			entity.HasOne(vt => vt.RelatedTransaction)
				.WithMany()
				.HasForeignKey(vt => vt.RelatedTransactionId)
				.OnDelete(DeleteBehavior.Restrict);
		
			entity.HasOne(vt => vt.ScheduledTask)
				.WithMany()
				.HasForeignKey(vt => vt.ScheduledTaskId)
				.OnDelete(DeleteBehavior.Restrict);
		
			entity.HasOne(vt => vt.ReversedVirtualTransaction)
				.WithMany()
				.HasForeignKey(vt => vt.ReversedVirtualTransactionId)
				.OnDelete(DeleteBehavior.Restrict);
		
			entity.ToTable(t => t.HasCheckConstraint(
				"CK_VirtualTransaction_DifferentAccounts",
				"[SourceVirtualAccountId] <> [DestinationVirtualAccountId]"));
		
			entity.HasIndex(vt => vt.OccurredAtUtc);
			entity.HasIndex(vt => vt.SourceVirtualAccountId);
			entity.HasIndex(vt => vt.DestinationVirtualAccountId);
			entity.HasIndex(vt => vt.RelatedTransactionId);
			entity.HasIndex(vt => vt.ScheduledTaskId);
		});
		
		//modelBuilder.Entity<TransactionAllocation>(entity =>
		//{
		//	entity.HasOne(a => a.VirtualTransaction)
		//		.WithMany(vt => vt.Allocations)
		//		.HasForeignKey(a => a.VirtualTransactionId)
		//		.OnDelete(DeleteBehavior.Restrict);
		
		//	entity.HasIndex(a => a.VirtualTransactionId);
		//});
    }
}