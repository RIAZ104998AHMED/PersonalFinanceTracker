using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.BusinessLogic.Jobs;
using PersonalFinanceTracker.BusinessLogic.Services;
using PersonalFinanceTracker.DataAccess;
using Quartz;

var builder =
    Host.CreateApplicationBuilder(args);

var quartzConnectionString =
    builder.Configuration.GetConnectionString(
        "DefaultConnection")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection is required.");

builder.Services.AddDataAccess(
    builder.Configuration);

builder.Services.AddHttpClient<
    IExchangeRateClient,
    BankOfRussiaExchangeRateClient>(
        client =>
        {
            var baseUrl =
                builder.Configuration[
                    "ExchangeRates:BaseUrl"]
                ?? throw new InvalidOperationException(
                    "ExchangeRates:BaseUrl is required.");

            client.BaseAddress =
                new Uri(baseUrl);

            var timeoutSeconds =
                builder.Configuration.GetValue<int>(
                    "ExchangeRates:TimeoutSeconds",
                    10);

            client.Timeout =
                TimeSpan.FromSeconds(
                    timeoutSeconds);
        });

builder.Services.AddScoped<
    IExchangeRateService,
    ExchangeRateService>();

builder.Services.AddScoped<
    IRecurringOperationProcessor,
    RecurringOperationProcessor>();

builder.Services.AddQuartz(q =>
{
    q.UsePersistentStore(store =>
    {
        store.UsePostgres(
    quartzConnectionString);

        store.UseSystemTextJsonSerializer();

        store.ConfigureStore(options =>
        {
            options.TablePrefix = "QRTZ_";
            options.StoreJobDataAsStrings = true;
        });

        store.UseClustering();
    });

    var recurringJobKey =
        new JobKey(
            RecurringOperationsJob.JobName);

    q.AddJob<RecurringOperationsJob>(
        options =>
            options.WithIdentity(
                recurringJobKey));

    q.AddTrigger(options =>
        options
            .ForJob(recurringJobKey)
            .WithIdentity(
                "recurring-operations-trigger")
            .WithCronSchedule(
                builder.Configuration[
                    "Jobs:RecurringOperationsCron"]
                ?? "0 5 0 * * ?",
                cron =>
                {
                    cron.InTimeZone(
                        TimeZoneInfo.Utc);

                    cron.WithMisfireInstruction(
                        CronTriggerMisfireInstruction
                            .FireAndProceed);
                }));

    var exchangeRatesJobKey =
        new JobKey(
            ExchangeRatesJob.JobName);

    q.AddJob<ExchangeRatesJob>(
        options =>
            options.WithIdentity(
                exchangeRatesJobKey));

    q.AddTrigger(options =>
        options
            .ForJob(exchangeRatesJobKey)
            .WithIdentity(
                "exchange-rates-trigger")
            .WithCronSchedule(
                builder.Configuration[
                    "Jobs:ExchangeRatesCron"]
                ?? "0 10 0 * * ?",
                cron =>
                {
                    cron.InTimeZone(
                        TimeZoneInfo.Utc);

                    cron.WithMisfireInstruction(
                        CronTriggerMisfireInstruction
                            .FireAndProceed);
                }));
});

builder.Services.Configure<QuartzOptions>(
    options =>
    {
        options.Scheduling.IgnoreDuplicates = true;
    });

builder.Services.AddQuartzHostedService(
    options =>
    {
        options.WaitForJobsToComplete = true;
    });

var host = builder.Build();

host.Run();