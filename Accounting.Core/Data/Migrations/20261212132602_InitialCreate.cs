using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Accounting.Core.Data.Migrations;

/// <inheritdoc />
public partial class _20261212132602_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IndividualProfiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                FirstName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                NationalId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 150, nullable: true),
                Address = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                ExternalBankCardOrIban = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IndividualProfiles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrganizationProfiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                LegalName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                TradeName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                RegistrationNumber = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                TaxId = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 150, nullable: true),
                Address = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                ExternalBankCardOrIban = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationProfiles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "RealAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                BankName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                AccountOrCardNumber = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                CurrentBalance = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RealAccounts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AccountParties",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                PartyType = table.Column<int>(type: "INTEGER", nullable: false),
                IndividualId = table.Column<Guid>(type: "TEXT", nullable: true),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: true),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountParties", x => x.Id);
                table.CheckConstraint("CK_AccountParty_ExactOneProfile", "([PartyType] = 1 AND [IndividualId] IS NOT NULL AND [OrganizationId] IS NULL) OR ([PartyType] = 2 AND [OrganizationId] IS NOT NULL AND [IndividualId] IS NULL)");
                table.ForeignKey(
                    name: "FK_AccountParties_IndividualProfiles_IndividualId",
                    column: x => x.IndividualId,
                    principalTable: "IndividualProfiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_AccountParties_OrganizationProfiles_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "OrganizationProfiles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ScheduledTasks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                TaskType = table.Column<int>(type: "INTEGER", nullable: false),
                CreationSource = table.Column<int>(type: "INTEGER", nullable: false),
                ParentTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                AssigneePartyId = table.Column<Guid>(type: "TEXT", nullable: false),
                ScheduledAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                ExpectedAmount = table.Column<string>(type: "TEXT", nullable: true),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                CompletedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledTasks", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScheduledTasks_AccountParties_AssigneePartyId",
                    column: x => x.AssigneePartyId,
                    principalTable: "AccountParties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScheduledTasks_ScheduledTasks_ParentTaskId",
                    column: x => x.ParentTaskId,
                    principalTable: "ScheduledTasks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Transactions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Amount = table.Column<string>(type: "TEXT", nullable: false),
                Direction = table.Column<int>(type: "INTEGER", nullable: false),
                SourcePartyId = table.Column<Guid>(type: "TEXT", nullable: false),
                DestinationPartyId = table.Column<Guid>(type: "TEXT", nullable: false),
                DestinationRealAccountId = table.Column<Guid>(type: "TEXT", nullable: true),
                SourceRealAccountId = table.Column<Guid>(type: "TEXT", nullable: true),
                PaymentMethod = table.Column<int>(type: "INTEGER", nullable: false),
                TrackingCode = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                ReversedTransactionId = table.Column<Guid>(type: "TEXT", nullable: true),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Transactions", x => x.Id);
                table.CheckConstraint("CK_Transaction_DifferentParties", "[SourcePartyId] <> [DestinationPartyId]");
                table.CheckConstraint("CK_Transaction_RealAccountPresence", "([Direction] = 1 AND [DestinationRealAccountId] IS NOT NULL) OR ([Direction] = 2 AND [SourceRealAccountId] IS NOT NULL) OR ([Direction] = 3 AND [SourceRealAccountId] IS NOT NULL AND [DestinationRealAccountId] IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_Transactions_AccountParties_DestinationPartyId",
                    column: x => x.DestinationPartyId,
                    principalTable: "AccountParties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transactions_AccountParties_SourcePartyId",
                    column: x => x.SourcePartyId,
                    principalTable: "AccountParties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transactions_RealAccounts_DestinationRealAccountId",
                    column: x => x.DestinationRealAccountId,
                    principalTable: "RealAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transactions_RealAccounts_SourceRealAccountId",
                    column: x => x.SourceRealAccountId,
                    principalTable: "RealAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Transactions_Transactions_ReversedTransactionId",
                    column: x => x.ReversedTransactionId,
                    principalTable: "Transactions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "VirtualAccounts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                AccountType = table.Column<int>(type: "INTEGER", nullable: false),
                OwnerPartyId = table.Column<Guid>(type: "TEXT", nullable: true),
                Balance = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VirtualAccounts", x => x.Id);
                table.ForeignKey(
                    name: "FK_VirtualAccounts_AccountParties_OwnerPartyId",
                    column: x => x.OwnerPartyId,
                    principalTable: "AccountParties",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "VirtualTransactions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Amount = table.Column<string>(type: "TEXT", nullable: false),
                TransactionType = table.Column<int>(type: "INTEGER", nullable: false),
                SourceVirtualAccountId = table.Column<Guid>(type: "TEXT", nullable: false),
                DestinationVirtualAccountId = table.Column<Guid>(type: "TEXT", nullable: false),
                RelatedTransactionId = table.Column<Guid>(type: "TEXT", nullable: true),
                ScheduledTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                Status = table.Column<int>(type: "INTEGER", nullable: false),
                ReversedVirtualTransactionId = table.Column<Guid>(type: "TEXT", nullable: true),
                OccurredAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VirtualTransactions", x => x.Id);
                table.CheckConstraint("CK_VirtualTransaction_DifferentAccounts", "[SourceVirtualAccountId] <> [DestinationVirtualAccountId]");
                table.ForeignKey(
                    name: "FK_VirtualTransactions_ScheduledTasks_ScheduledTaskId",
                    column: x => x.ScheduledTaskId,
                    principalTable: "ScheduledTasks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_VirtualTransactions_Transactions_RelatedTransactionId",
                    column: x => x.RelatedTransactionId,
                    principalTable: "Transactions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_VirtualTransactions_VirtualAccounts_DestinationVirtualAccountId",
                    column: x => x.DestinationVirtualAccountId,
                    principalTable: "VirtualAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_VirtualTransactions_VirtualAccounts_SourceVirtualAccountId",
                    column: x => x.SourceVirtualAccountId,
                    principalTable: "VirtualAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_VirtualTransactions_VirtualTransactions_ReversedVirtualTransactionId",
                    column: x => x.ReversedVirtualTransactionId,
                    principalTable: "VirtualTransactions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TransactionAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                TransactionId = table.Column<Guid>(type: "TEXT", nullable: false),
                VirtualAccountId = table.Column<Guid>(type: "TEXT", nullable: false),
                ScheduledTaskId = table.Column<Guid>(type: "TEXT", nullable: true),
                AllocatedAmount = table.Column<string>(type: "TEXT", nullable: false),
                PurposeNote = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                VirtualTransactionId = table.Column<Guid>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TransactionAllocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_TransactionAllocations_ScheduledTasks_ScheduledTaskId",
                    column: x => x.ScheduledTaskId,
                    principalTable: "ScheduledTasks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TransactionAllocations_Transactions_TransactionId",
                    column: x => x.TransactionId,
                    principalTable: "Transactions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TransactionAllocations_VirtualAccounts_VirtualAccountId",
                    column: x => x.VirtualAccountId,
                    principalTable: "VirtualAccounts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TransactionAllocations_VirtualTransactions_VirtualTransactionId",
                    column: x => x.VirtualTransactionId,
                    principalTable: "VirtualTransactions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AccountParties_IndividualId",
            table: "AccountParties",
            column: "IndividualId");

        migrationBuilder.CreateIndex(
            name: "IX_AccountParties_OrganizationId",
            table: "AccountParties",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_IndividualProfiles_NationalId",
            table: "IndividualProfiles",
            column: "NationalId",
            unique: true,
            filter: "[NationalId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationProfiles_TaxId",
            table: "OrganizationProfiles",
            column: "TaxId",
            unique: true,
            filter: "[TaxId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledTasks_AssigneePartyId",
            table: "ScheduledTasks",
            column: "AssigneePartyId");

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledTasks_ParentTaskId",
            table: "ScheduledTasks",
            column: "ParentTaskId");

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledTasks_Status_ScheduledAtUtc",
            table: "ScheduledTasks",
            columns: new[] { "Status", "ScheduledAtUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_TransactionAllocations_ScheduledTaskId",
            table: "TransactionAllocations",
            column: "ScheduledTaskId");

        migrationBuilder.CreateIndex(
            name: "IX_TransactionAllocations_TransactionId",
            table: "TransactionAllocations",
            column: "TransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_TransactionAllocations_VirtualAccountId",
            table: "TransactionAllocations",
            column: "VirtualAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_TransactionAllocations_VirtualTransactionId",
            table: "TransactionAllocations",
            column: "VirtualTransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_DestinationPartyId",
            table: "Transactions",
            column: "DestinationPartyId");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_DestinationRealAccountId",
            table: "Transactions",
            column: "DestinationRealAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_OccurredAtUtc",
            table: "Transactions",
            column: "OccurredAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_ReversedTransactionId",
            table: "Transactions",
            column: "ReversedTransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_SourcePartyId",
            table: "Transactions",
            column: "SourcePartyId");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_SourceRealAccountId",
            table: "Transactions",
            column: "SourceRealAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_Status",
            table: "Transactions",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualAccounts_AccountType",
            table: "VirtualAccounts",
            column: "AccountType");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualAccounts_OwnerPartyId",
            table: "VirtualAccounts",
            column: "OwnerPartyId");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualTransactions_DestinationVirtualAccountId",
            table: "VirtualTransactions",
            column: "DestinationVirtualAccountId");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualTransactions_OccurredAtUtc",
            table: "VirtualTransactions",
            column: "OccurredAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualTransactions_RelatedTransactionId",
            table: "VirtualTransactions",
            column: "RelatedTransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualTransactions_ReversedVirtualTransactionId",
            table: "VirtualTransactions",
            column: "ReversedVirtualTransactionId");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualTransactions_ScheduledTaskId",
            table: "VirtualTransactions",
            column: "ScheduledTaskId");

        migrationBuilder.CreateIndex(
            name: "IX_VirtualTransactions_SourceVirtualAccountId",
            table: "VirtualTransactions",
            column: "SourceVirtualAccountId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TransactionAllocations");

        migrationBuilder.DropTable(
            name: "VirtualTransactions");

        migrationBuilder.DropTable(
            name: "ScheduledTasks");

        migrationBuilder.DropTable(
            name: "Transactions");

        migrationBuilder.DropTable(
            name: "VirtualAccounts");

        migrationBuilder.DropTable(
            name: "RealAccounts");

        migrationBuilder.DropTable(
            name: "AccountParties");

        migrationBuilder.DropTable(
            name: "IndividualProfiles");

        migrationBuilder.DropTable(
            name: "OrganizationProfiles");
    }
}
