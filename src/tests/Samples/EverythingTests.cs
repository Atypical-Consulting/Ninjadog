// Written by hand. build.cs copies it into the project generated from everything.json: it checks what the generated
// tests do not, and that a file which Ninjadog did not write survives a build.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Everything.Api.IntegrationTests;

public class EverythingTests : IntegrationTestBase
{
    [Fact]
    public async Task Lists_are_paged_sorted_and_counted()
    {
        foreach (var value in new[] { 9.5m, 100m, 20m })
        {
            await PostAsync("/v1/things", new { mOpt = value }, HttpStatusCode.Created);
        }

        var first = await GetAsync("/v1/things?sortBy=mOpt&sortDir=desc&pageSize=2");
        var second = await GetAsync("/v1/things?sortBy=mOpt&sortDir=desc&pageSize=2&page=2");

        Assert.Equal([100m, 20m], Values(first));
        Assert.Equal([9.5m], Values(second));
        Assert.Equal(3, first.GetProperty("totalCount").GetInt32());

        static IEnumerable<decimal> Values(JsonElement list)
            => list.GetProperty("things").EnumerateArray().Select(thing => thing.GetProperty("mOpt").GetDecimal());
    }

    [Fact]
    public async Task Filters_find_the_value_and_nothing_else()
    {
        const string text = "'; DROP TABLE Things; --";
        await PostAsync("/v1/things", new { sOpt = text, doOpt = "2030-01-02", eOpt = 1 }, HttpStatusCode.Created);
        await PostAsync("/v1/things", new { sOpt = "other", eOpt = 0 }, HttpStatusCode.Created);

        foreach (var filter in new[] { $"sOpt={Uri.EscapeDataString(text)}", "doOpt=2030-01-02", "eOpt=high" })
        {
            Assert.Equal(1, (await GetAsync($"/v1/things?{filter}")).GetProperty("totalCount").GetInt32());
        }

        Assert.Equal(2, (await GetAsync("/v1/things?sortBy=id;DROP TABLE Things")).GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/v1/things?iOpt=x")).StatusCode);
    }

    [Fact]
    public async Task Relations_and_seed_data_work()
    {
        var books = await GetAsync("/v1/authors/10/books");
        Assert.Equal("A, \"B\"", Assert.Single(books.GetProperty("books").EnumerateArray()).GetProperty("title").GetString());
        Assert.Equal(1, books.GetProperty("totalCount").GetInt32());

        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/v1/authors/777/books")).StatusCode);
        await PostAsync("/v1/books", new { title = "Orphan", authorId = 777 }, HttpStatusCode.Conflict);
        await PostAsync("/v1/countries", new { code = "BE", name = "Twice" }, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Writing_needs_a_token_from_login()
    {
        var account = new { email = "ada@example.com", password = "long-enough", confirmPassword = "long-enough" };
        Client.DefaultRequestHeaders.Authorization = null;

        await PostAsync("/v1/authors", new { name = "Ada" }, HttpStatusCode.Unauthorized);
        await PostAsync("/v1/api/auth/register", account, HttpStatusCode.Created);
        await PostAsync("/v1/api/auth/register", account, HttpStatusCode.BadRequest);
        await PostAsync("/v1/api/auth/login", new { account.email, password = "wrong-password" }, HttpStatusCode.Unauthorized);
        var login = await PostAsync("/v1/api/auth/login", new { account.email, account.password }, HttpStatusCode.OK);

        Client.DefaultRequestHeaders.Authorization = new("Bearer", login.GetProperty("token").GetString());
        await PostAsync("/v1/authors", new { name = "Ada" }, HttpStatusCode.Created);
    }

    private async Task<JsonElement> GetAsync(string url)
    {
        return await Client.GetFromJsonAsync<JsonElement>(url);
    }

    private async Task<JsonElement> PostAsync(string url, object body, HttpStatusCode expected)
    {
        var response = await Client.PostAsJsonAsync(url, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"POST {url}: {(int)response.StatusCode} {text}");
        return text.StartsWith('{') ? JsonDocument.Parse(text).RootElement : default;
    }
}
