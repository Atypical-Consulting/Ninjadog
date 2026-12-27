namespace Ninjadog.Templates.CrudWebAPI.Template.Auth;

/// <summary>
/// Generates AuthExtensions.cs with AddJwtAuthentication() and AddAuthorizationPolicies() extension methods.
/// </summary>
public class AuthExtensionsTemplate : AuthTemplateBase
{
    /// <inheritdoc />
    public override string Name => "AuthExtensions";

    /// <inheritdoc />
    protected override NinjadogContentFile GenerateAuthContent(
        NinjadogSettings settings, NinjadogAuthConfiguration auth)
    {
        var rootNamespace = settings.Config.RootNamespace;
        const string fileName = "AuthExtensions.cs";

        var content =
            $$"""

              using System.Security.Cryptography;
              using System.Text;
              using Microsoft.AspNetCore.Authentication.JwtBearer;
              using Microsoft.IdentityModel.Tokens;

              {{WriteFileScopedNamespace($"{rootNamespace}.Auth")}}

              public static class AuthExtensions
              {
                  public static IServiceCollection AddJwtAuthentication(
                      this IServiceCollection services,
                      ConfigurationManager config,
                      IHostEnvironment environment)
                  {
                      var jwtSecret = config["Jwt:Secret"];
                      if (string.IsNullOrEmpty(jwtSecret) && environment.IsDevelopment())
                      {
                          // A new key at every start: development tokens end with the process.
                          config["Jwt:Secret"] = jwtSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                      }

                      if (jwtSecret is null || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
                      {
                          throw new InvalidOperationException(
                              "Jwt:Secret is missing or shorter than 32 bytes. Set the Jwt__Secret environment variable to a random value.");
                      }

                      var jwtIssuer = config["Jwt:Issuer"] ?? {{CSharp.Literal(auth.Issuer)}};
                      var jwtAudience = config["Jwt:Audience"] ?? {{CSharp.Literal(auth.Audience)}};

                      services.AddAuthentication(options =>
                      {
                          options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                          options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                      })
                      .AddJwtBearer(options =>
                      {
                          options.TokenValidationParameters = new TokenValidationParameters
                          {
                              ValidateIssuer = true,
                              ValidateAudience = true,
                              ValidateLifetime = true,
                              ValidateIssuerSigningKey = true,
                              ValidIssuer = jwtIssuer,
                              ValidAudience = jwtAudience,
                              IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
                          };
                      });

                      return services;
                  }
              {{GenerateAuthorizationPolicies(auth.Roles)}}
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static string GenerateAuthorizationPolicies(string[]? roles)
    {
        if (roles is not { Length: > 0 })
        {
            return string.Empty;
        }

        var policies = roles
            .Select(CSharp.Literal)
            .Select(role => $"            .AddPolicy({role}, policy => policy.RequireRole({role}))");

        return $$"""

                     public static IServiceCollection AddAuthorizationPolicies(this IServiceCollection services)
                     {
                         services.AddAuthorizationBuilder()
                 {{string.Join("\n", policies)}};

                         return services;
                     }
                 """;
    }
}
