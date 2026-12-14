using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Accounting.Core.Data;

/// <summary>
/// Design-time factory allowing EF Core CLI tools (dotnet ef) to instantiate AccountingDbContext
/// without requiring an application host or DI container.
/// </summary>
public class AccountingDbContextFactory : IDesignTimeDbContextFactory<AccountingDbContext>
{
    public AccountingDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AccountingDbContext>();
        optionsBuilder.UseSqlite("Data Source=accounting.db");

        return new AccountingDbContext(optionsBuilder.Options);
    }
}