namespace Ninjadog.Templates.CrudWebAPI.Template.Auth;

/// <summary>
/// Generates the login endpoint (POST /api/auth/login).
/// </summary>
public class LoginEndpointTemplate : AuthTemplateBase
{
    /// <inheritdoc />
    public override string Name => "LoginEndpoint";

    /// <inheritdoc />
    protected override bool ShouldGenerate(NinjadogAuthConfiguration? auth)
    {
        return auth is not null && auth.GenerateLoginEndpoint;
    }

    /// <inheritdoc />
    protected override NinjadogContentFile GenerateAuthContent(
        NinjadogSettings settings, NinjadogAuthConfiguration auth)
    {
        var rootNamespace = settings.Config.RootNamespace;
        var apiVersion = settings.Config.Versioning is { IsUrlPath: true } versioning
            ? versioning.DefaultVersion
            : (int?)null;
        const string fileName = "LoginEndpoint.cs";

        var content =
            $$"""

              using FastEndpoints;

              {{WriteFileScopedNamespace($"{rootNamespace}.Auth")}}

              public class LoginEndpoint(IUserRepository userRepository, ITokenService tokenService)
                  : Endpoint<LoginRequest, LoginResponse>
              {
                  public override void Configure()
                  {
                      Post("/api/auth/login");
                      AllowAnonymous();
                      Options(b => b.RequireRateLimiting("auth"));{{GenerateVersionCall(apiVersion)}}
                  }

                  public override async Task HandleAsync(LoginRequest req, CancellationToken ct)
                  {
                      var user = await userRepository.GetByEmailAsync(req.Email);

                      if (user is null || !BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash))
                      {
                          await Send.UnauthorizedAsync(ct);
                          return;
                      }

                      var roles = user.Roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                      var (token, expiresAt) = tokenService.GenerateToken(user.Id, user.Email, roles);

                      await Send.OkAsync(new LoginResponse(token, expiresAt), ct);
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
