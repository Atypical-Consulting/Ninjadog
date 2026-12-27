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

        var roles = string.Concat((auth?.Roles ?? []).Where(role => role != "Admin").Select(role => $", {CSharp.Literal(role)}"));
        var signInCall = auth is null ? string.Empty : $"\n        SignIn(\"test\", \"Admin\"{roles});";
        var signIn = auth is null
            ? string.Empty
            : """


                  /// <summary>
                  /// Sends the token of this user from now on. The tests start with an admin.
                  /// </summary>
                  protected void SignIn(string userId, params string[] roles)
                  {
                      var (token, _) = _factory.Services.GetRequiredService<ITokenService>()
                          .GenerateToken(userId, $"{userId}@example.com", roles);
                      Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                  }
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
                      Client = _factory.CreateClient();{{signInCall}}
                  }

                  protected HttpClient Client { get; }{{signIn}}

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
