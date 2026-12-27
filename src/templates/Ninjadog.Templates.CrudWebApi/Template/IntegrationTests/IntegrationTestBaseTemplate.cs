namespace Ninjadog.Templates.CrudWebAPI.Template.IntegrationTests;

/// <summary>
/// This template generates the base class for integration tests,
/// providing the HttpClient and the JSON helpers.
/// </summary>
public sealed class IntegrationTestBaseTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "IntegrationTestBase";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var rootNamespace = ninjadogSettings.Config.RootNamespace;
        var auth = ninjadogSettings.Config.Auth;
        const string fileName = "IntegrationTestBase.cs";

        var usings = auth is null
            ? string.Empty
            : $"""
               using System.Net.Http.Headers;
               using Microsoft.Extensions.DependencyInjection;
               using {rootNamespace}.Auth;

               """;

        var roles = string.Join(", ", (auth?.Roles ?? []).Select(CSharp.Literal));
        var authorization = auth is null
            ? string.Empty
            : $$"""


                       var (token, _) = _factory.Services.GetRequiredService<ITokenService>()
                           .GenerateToken("test", "test@example.com", new string[] { {{roles}} });
                       Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
               """;

        var content =
            $$"""

              using System.Globalization;
              using System.Net.Http.Json;
              {{usings}}
              {{WriteFileScopedNamespace($"{rootNamespace}.IntegrationTests")}}

              /// <summary>
              /// Base class for integration tests. Every test has its own application and its own database.
              /// </summary>
              public abstract class IntegrationTestBase : IDisposable
              {
                  private readonly CustomWebApplicationFactory _factory = new();

                  protected IntegrationTestBase()
                  {
                      Client = _factory.CreateClient();{{authorization}}
                  }

                  protected HttpClient Client { get; }

                  protected static string UrlOf(string baseUrl, object key)
                  {
                      return $"{baseUrl}/{Uri.EscapeDataString(Convert.ToString(key, CultureInfo.InvariantCulture)!)}";
                  }

                  protected static async Task<T> ReadAsync<T>(HttpResponseMessage response)
                  {
                      return (await response.Content.ReadFromJsonAsync<T>())!;
                  }

                  protected async Task<T> CreateAsync<T>(string url, object request)
                  {
                      var response = await Client.PostAsJsonAsync(url, request);
                      response.EnsureSuccessStatusCode();
                      return await ReadAsync<T>(response);
                  }

                  public void Dispose()
                  {
                      Client.Dispose();
                      _factory.Dispose();
                      GC.SuppressFinalize(this);
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
