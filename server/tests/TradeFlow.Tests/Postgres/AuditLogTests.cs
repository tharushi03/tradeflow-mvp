using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TradeFlow.Data.Entities;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// Audit logging tests for TMS-20.
/// Verifies who, what, when and before/after values.
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class AuditLogTests(PostgresApiFactory factory)
    : PostgresApiTest(factory)
{
    [PostgresFact]
    public async Task CreateRecordsAuditEntry()
    {
        var created = await PostAsync(
            "/trades", Trade(), user: "Deshani");

        Assert.Equal(HttpStatusCode.Created, created.Status);

        var audit = Assert.Single(await ReadAuditAsync());

        Assert.Equal("CREATE", audit.Action);
        Assert.Equal("Deshani", audit.ChangedBy);
        Assert.Equal(
            created.Json.GetProperty("id").GetInt64(),
            audit.TradeId);

        Assert.Null(audit.OldValues);
        Assert.NotNull(audit.NewValues);
        Assert.True(audit.ChangedAt > DateTimeOffset.MinValue);

        using var snapshot = JsonDocument.Parse(audit.NewValues!);

        Assert.Equal("T1001",
            snapshot.RootElement.GetProperty("trade_id").GetString());

        Assert.Equal("NEW",
            snapshot.RootElement.GetProperty("status").GetString());
    }

    [PostgresFact]
    public async Task MissingUserIsRecordedAsAnonymous()
    {
        await CreateAsync();

        var audit = Assert.Single(await ReadAuditAsync());

        Assert.Equal("anonymous", audit.ChangedBy);
    }

    [PostgresFact]
    public async Task AmendRecordsOldAndNewPrice()
    {
        await CreateAsync();

        var changed = Trade();
        changed["price"] = "200";

        var amended = await PutAsync(
            "/trades/T1001", changed, user: "Deshani");

        Assert.Equal(HttpStatusCode.OK, amended.Status);

        var records = await ReadAuditAsync();
        Assert.Equal(2, records.Count);

        var audit = Assert.Single(
    records, a => a.Action == "AMEND");

        Assert.Equal("Deshani", audit.ChangedBy);
        Assert.NotNull(audit.OldValues);
        Assert.NotNull(audit.NewValues);

        using var oldValues = JsonDocument.Parse(audit.OldValues!);
        using var newValues = JsonDocument.Parse(audit.NewValues!);

        Assert.Equal(195.50m,
    decimal.Parse(
        oldValues.RootElement.GetProperty("price").GetString()!,
        CultureInfo.InvariantCulture));

        Assert.Equal(200m,
    decimal.Parse(
        newValues.RootElement.GetProperty("price").GetString()!,
        CultureInfo.InvariantCulture));

        Assert.Equal("AMENDED",
            newValues.RootElement.GetProperty("status").GetString());
    }

    [PostgresFact]
    public async Task CancelRecordsOldAndNewStatus()
    {
        await CreateAsync();

        var cancelled = await PostAsync(
            "/trades/T1001/cancel", user: "Deshani");

        Assert.Equal(HttpStatusCode.OK, cancelled.Status);

        var records = await ReadAuditAsync();
        Assert.Equal(2, records.Count);

        var audit = Assert.Single(
           records, a => a.Action == "CANCEL");

        Assert.Equal("Deshani", audit.ChangedBy);
        Assert.NotNull(audit.OldValues);
        Assert.NotNull(audit.NewValues);

        using var oldValues = JsonDocument.Parse(audit.OldValues!);
        using var newValues = JsonDocument.Parse(audit.NewValues!);

        Assert.Equal("NEW",
            oldValues.RootElement.GetProperty("status").GetString());

        Assert.Equal("CANCELLED",
            newValues.RootElement.GetProperty("status").GetString());
    }

    [PostgresFact]
    public async Task CancelTwiceCreatesOnlyOneCancelAudit()
    {
        await CreateAsync();

        var first = await PostAsync(
            "/trades/T1001/cancel", user: "Deshani");

        var second = await PostAsync(
            "/trades/T1001/cancel", user: "Tharushi");

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(HttpStatusCode.OK, second.Status);

        var records = await ReadAuditAsync();

        Assert.Equal(2, records.Count);

        var audit = Assert.Single(
    records, a => a.Action == "CANCEL");

        Assert.Equal("Deshani", audit.ChangedBy);
    }

    [PostgresFact]
    public async Task InvalidCreateDoesNotRecordAudit()
    {
        var trade = Trade();
        trade["price"] = 0;

        var result = await PostAsync(
            "/trades", trade, user: "Deshani");

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity, result.Status);

        Assert.Empty(await ReadAuditAsync());
    }

    [PostgresFact]
    public async Task InvalidAmendDoesNotRecordAudit()
    {
        await CreateAsync();

        var trade = Trade();
        trade["price"] = 0;

        var result = await PutAsync(
            "/trades/T1001", trade, user: "Deshani");

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity, result.Status);

        var audit = Assert.Single(await ReadAuditAsync());

        Assert.Equal("CREATE", audit.Action);
    }

    [PostgresFact]
    public async Task DuplicateCreateDoesNotRecordAnotherAudit()
    {
        await CreateAsync();

        var result = await PostAsync(
            "/trades", Trade(), user: "Deshani");

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity, result.Status);

        var audit = Assert.Single(await ReadAuditAsync());

        Assert.Equal("CREATE", audit.Action);
    }

    [PostgresFact]
    public async Task LongUsernameIsLimitedTo64Characters()
    {
        var username = new string('A', 70);

        var result = await PostAsync(
            "/trades", Trade(), user: username);

        Assert.Equal(HttpStatusCode.Created, result.Status);

        var audit = Assert.Single(await ReadAuditAsync());

        Assert.Equal(new string('A', 64), audit.ChangedBy);
    }

    [PostgresFact]
    public async Task CompleteLifecycleRecordsAllThreeActions()
    {
        var created = await PostAsync(
            "/trades", Trade(), user: "Deshani");

        var changed = Trade();
        changed["price"] = "200";

        var amended = await PutAsync(
            "/trades/T1001", changed, user: "Tharushi");

        var cancelled = await PostAsync(
            "/trades/T1001/cancel", user: "Deshani");

        Assert.Equal(HttpStatusCode.Created, created.Status);
        Assert.Equal(HttpStatusCode.OK, amended.Status);
        Assert.Equal(HttpStatusCode.OK, cancelled.Status);

        var records = await ReadAuditAsync();

        Assert.Equal(3, records.Count);

        Assert.Equal(
            new[] { "CREATE", "AMEND", "CANCEL" },
            records.Select(a => a.Action).ToArray());

        Assert.Equal(
            new[] { "Deshani", "Tharushi", "Deshani" },
            records.Select(a => a.ChangedBy).ToArray());

        var tradeId = created.Json.GetProperty("id").GetInt64();

        Assert.All(records,
            audit => Assert.Equal(tradeId, audit.TradeId));
    }


    [PostgresFact]
    public async Task CreateRollsBackWhenAuditFails()
    {
        await WithAuditFailureAsync(async () =>
        {
            await AssertAuditFailureAsync(
                HttpMethod.Post,
                "/trades",
                Trade());

            Assert.Equal(0L, PostgresApiFactory.CountTrades());
            Assert.Empty(await ReadAuditAsync());
        });
    }

    [PostgresFact]
    public async Task AmendRollsBackWhenAuditFails()
    {
        await CreateAsync();

        var changed = Trade();
        changed["price"] = "200";

        await WithAuditFailureAsync(async () =>
        {
            await AssertAuditFailureAsync(
                HttpMethod.Put,
                "/trades/T1001",
                changed);

            await using var db =
                PostgresApiFactory.CreateDbContext();

            var trade = await db.Trades
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(195.50m, trade.Price);
            Assert.Equal("NEW", trade.Status);

            var audit = Assert.Single(await ReadAuditAsync());
            Assert.Equal("CREATE", audit.Action);
        });
    }

    [PostgresFact]
    public async Task CancelRollsBackWhenAuditFails()
    {
        await CreateAsync();

        await WithAuditFailureAsync(async () =>
        {
            await AssertAuditFailureAsync(
                HttpMethod.Post,
                "/trades/T1001/cancel");

            await using var db =
                PostgresApiFactory.CreateDbContext();

            var trade = await db.Trades
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal("NEW", trade.Status);

            var audit = Assert.Single(await ReadAuditAsync());
            Assert.Equal("CREATE", audit.Action);
        });
    }


    [PostgresFact]
    public async Task ConcurrentAmendmentsMaintainAuditHistory()
    {
        await CreateAsync();

        var firstTrade = Trade();
        firstTrade["price"] = "200";

        var secondTrade = Trade();
        secondTrade["price"] = "250";

        var firstTask = PutAsync(
            "/trades/T1001", firstTrade, user: "Deshani");

        var secondTask = PutAsync(
            "/trades/T1001", secondTrade, user: "Tharushi");

        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.All(results,
            result => Assert.Equal(HttpStatusCode.OK, result.Status));

        var records = await ReadAuditAsync();

        Assert.Equal(3, records.Count);
        Assert.Equal("CREATE", records[0].Action);
        Assert.Equal("AMEND", records[1].Action);
        Assert.Equal("AMEND", records[2].Action);

        var firstOldPrice = ReadPrice(records[1].OldValues!);
        var firstNewPrice = ReadPrice(records[1].NewValues!);
        var secondOldPrice = ReadPrice(records[2].OldValues!);
        var secondNewPrice = ReadPrice(records[2].NewValues!);

        Assert.Equal(195.50m, firstOldPrice);

        // The second amendment must start from the
        // price saved by the first amendment.
        Assert.Equal(firstNewPrice, secondOldPrice);

        Assert.Equal(
            new[] { 200m, 250m },
            new[] { firstNewPrice, secondNewPrice }
                .OrderBy(price => price)
                .ToArray());

        await using var db =
            PostgresApiFactory.CreateDbContext();

        var savedTrade = await db.Trades
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal(secondNewPrice, savedTrade.Price);
        Assert.Equal("AMENDED", savedTrade.Status);
    }

    [PostgresFact]
    public async Task ConcurrentCancellationsCreateOnlyOneAudit()
    {
        await CreateAsync();

        var firstTask = PostAsync(
            "/trades/T1001/cancel", user: "Deshani");

        var secondTask = PostAsync(
            "/trades/T1001/cancel", user: "Tharushi");

        var results = await Task.WhenAll(firstTask, secondTask);

        Assert.All(results,
            result => Assert.Equal(HttpStatusCode.OK, result.Status));

        var records = await ReadAuditAsync();

        Assert.Equal(2, records.Count);

        var audit = Assert.Single(
            records, a => a.Action == "CANCEL");

        Assert.Contains(
            audit.ChangedBy,
            new[] { "Deshani", "Tharushi" });

        await using var db =
            PostgresApiFactory.CreateDbContext();

        var savedTrade = await db.Trades
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal("CANCELLED", savedTrade.Status);
    }

    [PostgresFact]
    public async Task ConcurrentAmendAndCancelPreserveCancelledStatus()
    {
        await CreateAsync();

        var changed = Trade();
        changed["price"] = "250";

        var amendTask = PutAsync(
            "/trades/T1001", changed, user: "Deshani");

        var cancelTask = PostAsync(
            "/trades/T1001/cancel", user: "Tharushi");

        await Task.WhenAll(amendTask, cancelTask);

        var amended = await amendTask;
        var cancelled = await cancelTask;

        Assert.Equal(HttpStatusCode.OK, cancelled.Status);

        Assert.Contains(
            amended.Status,
            new[]
            {
                HttpStatusCode.OK,
                HttpStatusCode.Conflict
            });

        var records = await ReadAuditAsync();

        Assert.Equal("CREATE", records[0].Action);
        Assert.Equal("CANCEL", records[^1].Action);

        Assert.Single(
            records, a => a.Action == "CANCEL");

        if (amended.Status == HttpStatusCode.OK)
        {
            Assert.Equal(3, records.Count);
            Assert.Equal("AMEND", records[1].Action);

            Assert.Equal(
                ReadPrice(records[1].NewValues!),
                ReadPrice(records[2].OldValues!));
        }
        else
        {
            Assert.Equal(2, records.Count);
        }

        await using var db =
            PostgresApiFactory.CreateDbContext();

        var savedTrade = await db.Trades
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal("CANCELLED", savedTrade.Status);

        Assert.Equal(
            amended.Status == HttpStatusCode.OK
                ? 250m
                : 195.50m,
            savedTrade.Price);
    }

    private static decimal ReadPrice(string snapshot)
    {
        using var document = JsonDocument.Parse(snapshot);

        return decimal.Parse(
            document.RootElement
                .GetProperty("price")
                .GetString()!,
            CultureInfo.InvariantCulture);
    }



    private static async Task WithAuditFailureAsync(
        Func<Task> test)
    {
        await using var db =
            PostgresApiFactory.CreateDbContext();

        await db.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE audit_log
            ADD CONSTRAINT ck_test_audit_failure
            CHECK (changed_by <> 'force-audit-failure')
            """);

        try
        {
            await test();
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE audit_log
                DROP CONSTRAINT ck_test_audit_failure
                """);
        }
    }

    private async Task AssertAuditFailureAsync(
        HttpMethod method,
        string path,
        object? body = null)
    {
        using var client = Factory.CreateClient();

        using var request = new HttpRequestMessage(
            method, new Uri(path, UriKind.Relative));

        request.Headers.Add(
            "X-User", "force-audit-failure");

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.InternalServerError,
            response.StatusCode);

        var error = await response.Content.ReadAsStringAsync();

        Assert.Contains("23514", error);
        Assert.Contains("ck_test_audit_failure", error);
    }

    private static async Task<List<AuditLog>> ReadAuditAsync()
    {
        await using var db =
            PostgresApiFactory.CreateDbContext();

        return await db.AuditLog
            .AsNoTracking()
            .OrderBy(a => a.Id)
            .ToListAsync();
    }
}

