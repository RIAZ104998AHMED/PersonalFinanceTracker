using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.BusinessLogic.Services;
using PersonalFinanceTracker.DataAccess;

namespace PersonalFinanceTracker.BusinessLogic;

public static class DependencyInjection
{
    public static IServiceCollection AddBusinessLogic(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // DataAccess / DbContext
        services.AddDataAccess(configuration);

        // Project 1
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IOperationService, OperationService>();
        services.AddScoped<ITransferService, TransferService>();
        services.AddScoped<IStatisticsService, StatisticsService>();

        
        // Project 2
        services.AddHttpClient<
            IExchangeRateClient,
            BankOfRussiaExchangeRateClient>();

        services.AddScoped<
            IExchangeRateService,
            ExchangeRateService>();

        services.AddScoped<
            IAccountSummaryService,
            AccountSummaryService>();

        services.AddScoped<
            IRecurringOperationService,
            RecurringOperationService>();

        services.AddScoped<
            IRecurringOperationProcessor,
            RecurringOperationProcessor>();

        return services;
    }
}