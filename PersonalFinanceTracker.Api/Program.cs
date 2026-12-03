using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using PersonalFinanceTracker.Api.Exceptions;
using PersonalFinanceTracker.Api.Services;
using PersonalFinanceTracker.BusinessLogic;
using PersonalFinanceTracker.BusinessLogic.Configuration;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.BusinessLogic.Services;
using System.Text;
using System.Text.Json.Serialization;
using PersonalFinanceTracker.Api.Jobs;
using Quartz;
using Amazon.S3;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PersonalFinanceTracker.Api.HealthChecks;
using System.Text.Json;
using Serilog;
using Serilog.Context;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog(
    (context, services, configuration) =>
    {
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .Enrich.WithProperty(
                "Application",
                "PersonalFinanceTracker")
            .Enrich.WithProperty(
                "Environment",
                context.HostingEnvironment.EnvironmentName);
    });

// Controllers + JSON
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters
            .Add(new JsonStringEnumConverter());
    });

// OpenAPI document
builder.Services.AddOpenApi();

// Swagger UI
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc(
        "v1",
        new OpenApiInfo
        {
            Title = "Personal Finance Tracker API",
            Version = "v1"
        });

    options.AddSecurityDefinition(
        "Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT access token."
        });
    options.AddSecurityRequirement(document =>
    new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference(
            "Bearer",
            document)] = []
    });
});

// ProblemDetails + global exception handler
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Business Logic + Data Access + Identity
builder.Services.AddBusinessLogic(builder.Configuration);

builder.Services.AddScoped<
    IExchangeRateService,
    ExchangeRateService>();

builder.Services.AddScoped<
    IRecurringOperationProcessor,
    RecurringOperationProcessor>();

builder.Services.AddScoped<
    IAccountSummaryService,
    AccountSummaryService>();

builder.Services.AddScoped<
    IRecurringOperationService,
    RecurringOperationService>();

builder.Services
    .AddOptions<ExchangeRatesOptions>()
    .Bind(
        builder.Configuration
            .GetSection(
                ExchangeRatesOptions.SectionName))
    .Validate(
        options =>
            Uri.TryCreate(
                options.BaseUrl,
                UriKind.Absolute,
                out _),
        "ExchangeRates:BaseUrl must be a valid absolute URL.")
    .Validate(
        options =>
            options.TimeoutSeconds > 0,
        "ExchangeRates:TimeoutSeconds must be greater than zero.")
    .ValidateOnStart();

builder.Services
    .AddHttpClient<IExchangeRateClient,
        BankOfRussiaExchangeRateClient>(
        (serviceProvider, client) =>
        {
            var options =
                serviceProvider
                    .GetRequiredService<
                        IOptions<ExchangeRatesOptions>>()
                    .Value;

            client.BaseAddress =
                new Uri(options.BaseUrl);

            client.Timeout =
                TimeSpan.FromSeconds(
                    options.TimeoutSeconds);
        })
    .AddStandardResilienceHandler();
// Current authenticated user
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ICurrentUser, CurrentUser>();

// JWT
var jwtKey =
    builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException(
        "JWT key is not configured.");

var jwtIssuer =
    builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException(
        "JWT issuer is not configured.");

var jwtAudience =
    builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException(
        "JWT audience is not configured.");

builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtIssuer,
                ValidAudience = jwtAudience,

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtKey)),

                ClockSkew = TimeSpan.Zero
            };

        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();

                context.Response.StatusCode =
                    StatusCodes.Status401Unauthorized;

                var problemService =
                    context.HttpContext
                        .RequestServices
                        .GetRequiredService<IProblemDetailsService>();

                await problemService.TryWriteAsync(
                    new ProblemDetailsContext
                    {
                        HttpContext = context.HttpContext,

                        ProblemDetails =
                            new ProblemDetails
                            {
                                Status = 401,
                                Title = "Unauthorized",
                                Detail =
                                    "A valid access token is required.",
                                Instance =
                                    context.HttpContext.Request.Path
                            }
                    });
            },

            OnForbidden = async context =>
            {
                context.Response.StatusCode =
                    StatusCodes.Status403Forbidden;

                var problemService =
                    context.HttpContext
                        .RequestServices
                        .GetRequiredService<IProblemDetailsService>();

                await problemService.TryWriteAsync(
                    new ProblemDetailsContext
                    {
                        HttpContext = context.HttpContext,

                        ProblemDetails =
                            new ProblemDetails
                            {
                                Status = 403,
                                Title = "Forbidden",
                                Detail =
                                    "You do not have permission to access this resource.",
                                Instance =
                                    context.HttpContext.Request.Path
                            }
                    });
            }
        };
    });

builder.Services.AddAuthorization();

var quartzConnectionString =
    builder.Configuration
        .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string is not configured.");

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
    CronTriggerMisfireInstruction.FireAndProceed);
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
                        CronTriggerMisfireInstruction.FireAndProceed);
                }));
});

builder.Services.Configure<QuartzOptions>(
    options =>
    {
        options.Scheduling.IgnoreDuplicates = true;
    });

builder.Services.AddQuartzHostedService(options =>
{
    options.WaitForJobsToComplete = true;
});

builder.Services
    .AddOptions<StorageOptions>()
    .Bind(
        builder.Configuration.GetSection(
            StorageOptions.SectionName))
    .Validate(
        options =>
            Uri.TryCreate(
                options.ServiceUrl,
                UriKind.Absolute,
                out _),
        "Storage:ServiceUrl must be a valid absolute URL.")
    .Validate(
        options =>
            !string.IsNullOrWhiteSpace(
                options.BucketName),
        "Storage:BucketName is required.")
    .Validate(
        options =>
            !string.IsNullOrWhiteSpace(
                options.AccessKey),
        "Storage:AccessKey is required.")
    .Validate(
        options =>
            !string.IsNullOrWhiteSpace(
                options.SecretKey),
        "Storage:SecretKey is required.")
    .Validate(
    options =>
        options.MaxFileSizeBytes > 0,
    "Storage:MaxFileSizeBytes must be greater than zero.")
.Validate(
    options =>
        options.MaxFilesPerOperation > 0,
    "Storage:MaxFilesPerOperation must be greater than zero.")
    .ValidateOnStart();

builder.Services.AddSingleton<IAmazonS3>(
    serviceProvider =>
    {
        var options =
            serviceProvider
                .GetRequiredService<
                    IOptions<StorageOptions>>()
                .Value;

        var config =
            new AmazonS3Config
            {
                ServiceURL =
                    options.ServiceUrl,

                ForcePathStyle =
                    options.ForcePathStyle
            };

        return new AmazonS3Client(
            options.AccessKey,
            options.SecretKey,
            config);
    });

builder.Services.AddScoped<
    IObjectStorage,
    S3ObjectStorage>();

builder.Services.AddScoped<
    IAttachmentService,
    AttachmentService>();

builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>(
        "database",
        failureStatus:
            HealthStatus.Unhealthy,
        tags:
            new[] { "ready" })
    .AddCheck<StorageHealthCheck>(
        "storage",
        failureStatus:
            HealthStatus.Unhealthy,
        tags:
            new[] { "ready" })
    .AddCheck<ExchangeRatesHealthCheck>(
        "exchange-rates",
        failureStatus:
            HealthStatus.Degraded,
        tags:
            new[] { "ready" });

var app = builder.Build();

app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";

    options.EnrichDiagnosticContext =
        (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set(
                "TraceId",
                Activity.Current?.TraceId.ToString()
                ?? httpContext.TraceIdentifier);

            var userId =
                httpContext.User.FindFirst("sub")?.Value
                ?? httpContext.User.FindFirst(
                    System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            if (!string.IsNullOrWhiteSpace(userId))
            {
                diagnosticContext.Set(
                    "UserId",
                    userId);
            }
        };
});

// Global exception handling
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    // Required by feedback
    app.MapOpenApi();

    // Swagger UI
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/swagger/v1/swagger.json",
            "Personal Finance Tracker API v1");
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.Use(async (context, next) =>
{
    var traceId =
        Activity.Current?.TraceId.ToString()
        ?? context.TraceIdentifier;

    var userId =
        context.User.FindFirst("sub")?.Value
        ?? context.User.FindFirst(
            System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

    using (LogContext.PushProperty(
        "TraceId",
        traceId))
    using (LogContext.PushProperty(
        "UserId",
        userId ?? "anonymous"))
    {
        await next();
    }
});
app.UseAuthorization();

app.MapControllers();

await app.Services.InitializeDatabaseAsync();
app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions
    {
        Predicate = _ => false
    });

app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions
    {
        Predicate =
            registration =>
                registration.Tags.Contains("ready"),

        ResultStatusCodes =
        {
            [HealthStatus.Healthy] =
                StatusCodes.Status200OK,

            [HealthStatus.Degraded] =
                StatusCodes.Status200OK,

            [HealthStatus.Unhealthy] =
                StatusCodes.Status503ServiceUnavailable
        },

        ResponseWriter =
            async (context, report) =>
            {
                context.Response.ContentType =
                    "application/json";

                var response =
                    new
                    {
                        status =
                            report.Status.ToString(),

                        entries =
                            report.Entries.ToDictionary(
                                entry =>
                                    entry.Key,

                                entry =>
                                    new
                                    {
                                        status =
                                            entry.Value.Status
                                                .ToString(),

                                        description =
                                            entry.Value.Description
                                    })
                    };

                await context.Response.WriteAsync(
                    JsonSerializer.Serialize(
                        response));
            }
    });
app.Run();