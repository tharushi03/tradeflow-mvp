
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace TradeFlow.Tests.Postgres;

/// <summary>
/// API integration tests for import upload and history (TMS-22).
/// </summary>
[Collection(PostgresTestGroup.Name)]
public sealed class ImportEndpointsTests(PostgresApiFactory factory)
    : PostgresApiTest(factory)
{
    private const string CsvHeader =
        "trade_id,trade_date,settlement_date,instrument,side,quantity,price,currency,counterparty,trader";

    private const string ValidCsv =
        CsvHeader + "\n" +
        "API-IMPORT-001,2026-11-20,2026-11-24,JKH.N0000,BUY,500,195.50,LKR,ABC Securities,Nimal\n";

    [PostgresFact]
    public async Task UploadReturnsImportSummary()
    {
        using var response = await UploadAsync("trades.csv", ValidCsv);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var json = document.RootElement;

        Assert.Equal("COMPLETED", json.GetProperty("status").GetString());
        Assert.Equal(1, json.GetProperty("total").GetInt32());
        Assert.Equal(1, json.GetProperty("accepted").GetInt32());
        Assert.Equal(0, json.GetProperty("rejected").GetInt32());
        Assert.True(json.GetProperty("import_run_id").GetInt64() > 0);
    }

    [PostgresFact]
    public async Task UploadRecordsTheUserFromXUserHeader()
    {
        using var response = await UploadAsync(
            "trades.csv",
            ValidCsv,
            "import-tester");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        await using var db = PostgresApiFactory.CreateDbContext();

        var run = await db.ImportRuns.SingleAsync();

        Assert.Equal("import-tester", run.ImportedBy);
        Assert.Equal("COMPLETED", run.Status);
        Assert.Equal("trades.csv", run.FileName);
    }

    [PostgresFact]
    public async Task GetImportsReturnsPreviousImportRuns()
    {
        using var upload = await UploadAsync("trades.csv", ValidCsv);

        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        using var client = Factory.CreateClient();
        using var response = await client.GetAsync("/imports");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var json = document.RootElement;

        Assert.Equal(1, json.GetProperty("total").GetInt32());

        var items = json.GetProperty("items");
        Assert.Single(items.EnumerateArray());

        var first = items[0];

        Assert.Equal("trades.csv", first.GetProperty("file_name").GetString());
        Assert.Equal("COMPLETED", first.GetProperty("status").GetString());
        Assert.Equal(1, first.GetProperty("accepted_count").GetInt32());
    }

    [PostgresFact]
    public async Task UploadWithoutFileReturnsBadRequest()
    {
        using var client = Factory.CreateClient();
        using var content = new MultipartFormDataContent();

        using var response = await client.PostAsync("/imports", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [PostgresFact]
    public async Task UploadUnsupportedFileReturnsUnprocessableEntity()
    {
        using var response = await UploadAsync("trades.xlsx", "some content");

        Assert.Equal(
            HttpStatusCode.UnprocessableEntity,
            response.StatusCode);
    }

    private async Task<HttpResponseMessage> UploadAsync(
        string fileName,
        string content,
        string user = "api-import-tester")
    {
        using var client = Factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/imports");
        request.Headers.Add("X-User", user);

        using var multipart = new MultipartFormDataContent();

        var fileContent = new ByteArrayContent(
            Encoding.UTF8.GetBytes(content));

        fileContent.Headers.ContentType =
            new MediaTypeHeaderValue("text/csv");

        multipart.Add(fileContent, "file", fileName);
        request.Content = multipart;

        return await client.SendAsync(request);
    }
}
