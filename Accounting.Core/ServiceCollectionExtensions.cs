using Accounting.Core.Data;
using Accounting.Core.Repositories;
using Accounting.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Accounting.Core;

/// <summary>
/// Single entry point that registers the whole accounting core (database, repositories and services).
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAccountingCore(this IServiceCollection services, string databasePath)
    {
        // Infrastructure
        services.AddDbContext<AccountingDbContext>(options =>
            options.UseSqlite($"Data Source={databasePath}"));

        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Services
        services.AddScoped<IPartyService, PartyService>();
        services.AddScoped<IRealAccountService, RealAccountService>();
        services.AddScoped<IVirtualAccountService, VirtualAccountService>();
        services.AddScoped<IVirtualTransactionService, VirtualTransactionService>();
        services.AddScoped<ITransactionService, TransactionService>();

        return services;
    }
}