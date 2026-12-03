using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PersonalFinanceTracker.BusinessLogic.DTOs;
using PersonalFinanceTracker.BusinessLogic.Interfaces;
using PersonalFinanceTracker.BusinessLogic.Services;
using PersonalFinanceTracker.DataAccess.Data;
using PersonalFinanceTracker.DataAccess.Entities;

namespace PersonalFinanceTracker.Tests.Project2;

public sealed class AccountSummaryTests
{
    private static FinanceTrackerDbContext CreateDbContext()
    {
        var options =
            new DbContextOptionsBuilder<FinanceTrackerDbContext>()
                .UseInMemoryDatabase(
                    $"AccountSummaryTests-{Guid.NewGuid()}")
                .Options;

        return new FinanceTrackerDbContext(options);
    }

    private static IConfiguration CreateConfiguration()
    {
        var values =
            new Dictionary<string, string?>
            {
                ["Currencies:Allowed:0"] = "RUB",
                ["Currencies:Allowed:1"] = "USD",
                ["Currencies:Allowed:2"] = "EUR",
                ["Currencies:Allowed:3"] = "CNY",
                ["Currencies:Allowed:4"] = "KZT",
                ["Currencies:Allowed:5"] = "GBP"
            };

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }

    // ---------------------------------------------------------
    // R18 TEST 1
    // Conversion must go through RUB:
    //
    // amount * sourceRate / targetRate
    //
    // 12,710 RUB -> USD
    // 12,710 * 1 / 81.25 = 156.43
    // ---------------------------------------------------------
    [Fact]
    public async Task R18_ShouldConvertThroughRuble()
    {
        await using var db = CreateDbContext();

        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = "Cash",
                Currency = "RUB",
                StartAmount = 12710m,
                IsArchived = false,
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var rates =
            new ExchangeRatesDto(
                new DateOnly(2026, 9, 30),
                "RUB",
                new[]
                {
                    new ExchangeRateDto(
                        "RUB",
                        1m),

                    new ExchangeRateDto(
                        "USD",
                        81.25m)
                });

        var exchangeRateService =
            new FakeExchangeRateService(rates);

        var service =
            new AccountSummaryService(
                db,
                exchangeRateService,
                CreateConfiguration());

        var result =
            await service.GetSummaryAsync(
                userId,
                "USD",
                new DateOnly(2026, 9, 30));

        Assert.Equal(
            "USD",
            result.Currency);

        Assert.Equal(
            new DateOnly(2026, 9, 30),
            result.Date);

        Assert.Single(result.Accounts);

        var account =
            result.Accounts.Single();

        Assert.Equal(
            "Cash",
            account.Name);

        Assert.Equal(
            "RUB",
            account.Currency);

        Assert.Equal(
            12710m,
            account.Balance);

        Assert.Equal(
            156.43m,
            account.ConvertedBalance);

        Assert.Equal(
            156.43m,
            result.Total);
    }


    // ---------------------------------------------------------
    // R18 TEST 2
    // Converted amounts must be rounded to two decimal
    // places using MidpointRounding.AwayFromZero.
    //
    // 1 RUB / 8 = 0.125
    //
    // AwayFromZero => 0.13
    // ---------------------------------------------------------
    [Fact]
    public async Task R18_ShouldRoundConvertedAmountAwayFromZero()
    {
        await using var db = CreateDbContext();

        var userId = Guid.NewGuid();

        db.Accounts.Add(
            new Account
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = "Rounding account",
                Currency = "RUB",
                StartAmount = 1m,
                IsArchived = false,
                CreatedAt = DateTime.UtcNow
            });

        await db.SaveChangesAsync();

        var rates =
            new ExchangeRatesDto(
                new DateOnly(2026, 9, 30),
                "RUB",
                new[]
                {
                    new ExchangeRateDto(
                        "RUB",
                        1m),

                    new ExchangeRateDto(
                        "USD",
                        8m)
                });

        var exchangeRateService =
            new FakeExchangeRateService(rates);

        var service =
            new AccountSummaryService(
                db,
                exchangeRateService,
                CreateConfiguration());

        var result =
            await service.GetSummaryAsync(
                userId,
                "USD",
                new DateOnly(2026, 9, 30));

        var account =
            Assert.Single(result.Accounts);

        // 1 * 1 / 8 = 0.125
        // MidpointRounding.AwayFromZero = 0.13
        Assert.Equal(
            0.13m,
            account.ConvertedBalance);

        Assert.Equal(
            0.13m,
            result.Total);
    }


    // ---------------------------------------------------------
    // R18 TEST 3
    // Consolidated balance must include only
    // NON-ARCHIVED accounts.
    // ---------------------------------------------------------
    [Fact]
    public async Task R18_ShouldExcludeArchivedAccounts()
    {
        await using var db = CreateDbContext();

        var userId = Guid.NewGuid();

        var activeAccountId =
            Guid.NewGuid();

        var archivedAccountId =
            Guid.NewGuid();

        db.Accounts.AddRange(
            new Account
            {
                Id = activeAccountId,
                UserId = userId,
                Name = "Active account",
                Currency = "RUB",
                StartAmount = 1000m,
                IsArchived = false,
                CreatedAt =
                    DateTime.UtcNow.AddMinutes(-2)
            },

            new Account
            {
                Id = archivedAccountId,
                UserId = userId,
                Name = "Archived account",
                Currency = "RUB",
                StartAmount = 5000m,

                IsArchived = true,

                CreatedAt =
                    DateTime.UtcNow.AddMinutes(-1)
            });

        await db.SaveChangesAsync();

        var rates =
            new ExchangeRatesDto(
                new DateOnly(2026, 9, 30),
                "RUB",
                new[]
                {
                    new ExchangeRateDto(
                        "RUB",
                        1m),

                    new ExchangeRateDto(
                        "USD",
                        10m)
                });

        var exchangeRateService =
            new FakeExchangeRateService(rates);

        var service =
            new AccountSummaryService(
                db,
                exchangeRateService,
                CreateConfiguration());

        var result =
            await service.GetSummaryAsync(
                userId,
                "USD",
                new DateOnly(2026, 9, 30));

        // Only Active account must appear.
        var account =
            Assert.Single(result.Accounts);

        Assert.Equal(
            activeAccountId,
            account.AccountId);

        Assert.Equal(
            "Active account",
            account.Name);

        // 1000 RUB / 10 = 100 USD.
        Assert.Equal(
            100m,
            account.ConvertedBalance);

        Assert.Equal(
            100m,
            result.Total);

        Assert.DoesNotContain(
            result.Accounts,
            x =>
                x.AccountId ==
                archivedAccountId);
    }


    // ---------------------------------------------------------
    // TEST DOUBLE
    //
    // No real Bank of Russia HTTP request is made.
    // This satisfies the Project 2 unit-test requirement
    // to use a test double for the external rate service.
    // ---------------------------------------------------------
    private sealed class FakeExchangeRateService
        : IExchangeRateService
    {
        private readonly ExchangeRatesDto _response;

        public FakeExchangeRateService(
            ExchangeRatesDto response)
        {
            _response = response;
        }

        public Task<ExchangeRatesDto> GetRatesAsync(
            DateOnly? date,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                _response);
        }
    }
}