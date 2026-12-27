namespace Ninjadog.Templates.CrudWebAPI.Template;

/// <summary>
/// This template generates the Program.cs file for the Template project.
/// </summary>
public class ProgramTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "Program";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var rootNamespace = ninjadogSettings.Config.RootNamespace;
        var cors = ninjadogSettings.Config.Cors;
        var aot = ninjadogSettings.Config.Aot;
        var auth = ninjadogSettings.Config.Auth;
        var rateLimit = ninjadogSettings.Config.RateLimit;
        var limits = rateLimit is not null || auth is not null;
        var hasSeedData = ninjadogSettings.Entities.FromKeys().Any(e => e.SeedData is { Count: > 0 });
        const string fileName = "Program.cs";

        var builderCall = aot
            ? "WebApplication.CreateSlimBuilder(args)"
            : "WebApplication.CreateBuilder(args)";

        // Serilog reads its configuration with reflection, which Native AOT removes.
        var loggerConfiguration = aot
            ? """
              loggerConfig
                      .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
                      .Enrich.FromLogContext()
                      .WriteTo.Console(
                          outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId:l} {Message:lj}{NewLine}{Exception}",
                          formatProvider: System.Globalization.CultureInfo.InvariantCulture));
              """
            : "loggerConfig.ReadFrom.Configuration(context.Configuration));";

        var content =
            $$"""

              using {{rootNamespace}};
              using {{rootNamespace}}.Database;
              using {{rootNamespace}}.Middleware;
              {{(limits ? "using System.Threading.RateLimiting;\n" : string.Empty)}}{{GenerateAuthUsing(auth, rootNamespace)}}using Serilog;

              {{(cors is null ? string.Empty : "const string myAllowSpecificOrigins = \"_myAllowSpecificOrigins\";\n\n")}}var builder = {{builderCall}};
              var services = builder.Services;
              var config = builder.Configuration;

              builder.Host.UseSerilog((context, loggerConfig) =>
                  {{loggerConfiguration}}
              {{GenerateCorsServiceRegistration(cors)}}{{GenerateAuthServiceRegistration(auth)}}{{GenerateRateLimitServiceRegistration(rateLimit, auth is not null)}}
              services.AddNinjadog(config);

              var app = builder.Build();

              app.UseMiddleware<RequestCorrelationMiddleware>();
              app.UseSerilogRequestLogging();
              {{(cors is null ? string.Empty : "app.UseCors(myAllowSpecificOrigins);\n")}}{{(limits ? "app.UseRateLimiter();\n" : string.Empty)}}{{(auth is null ? string.Empty : "app.UseAuthentication();\napp.UseAuthorization();\n")}}app.UseNinjadog();

              await app.Services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
              {{(auth is null ? string.Empty : "await app.Services.GetRequiredService<UserInitializer>().InitializeAsync();\n")}}{{(hasSeedData ? "await app.Services.GetRequiredService<DatabaseSeeder>().SeedAsync();\n" : string.Empty)}}
              await app.RunAsync();
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static string GenerateCorsServiceRegistration(NinjadogCorsConfiguration? cors)
    {
        if (cors is null)
        {
            return string.Empty;
        }

        var methods = cors.Methods is { Length: > 0 } ? $"WithMethods({Literals(cors.Methods)})" : "AllowAnyMethod()";
        var headers = cors.Headers is { Length: > 0 } ? $"WithHeaders({Literals(cors.Headers)})" : "AllowAnyHeader()";

        return $$"""

                 services.AddCors(options =>
                     options.AddPolicy(myAllowSpecificOrigins, policy =>
                         policy.WithOrigins({{Literals(cors.Origins)}})
                             .{{methods}}
                             .{{headers}}));

                 """;

        static string Literals(IEnumerable<string> values) => string.Join(", ", values.Select(CSharp.Literal));
    }

    private static string GenerateAuthUsing(NinjadogAuthConfiguration? auth, string rootNamespace)
    {
        return auth is null
            ? string.Empty
            : $"using {rootNamespace}.Auth;\n";
    }

    private static string GenerateAuthServiceRegistration(NinjadogAuthConfiguration? auth)
    {
        if (auth is null)
        {
            return string.Empty;
        }

        return auth.Roles is { Length: > 0 }
            ? "\nservices.AddJwtAuthentication(config, builder.Environment);\nservices.AddAuthorizationPolicies();\n"
            : "\nservices.AddJwtAuthentication(config, builder.Environment);\nservices.AddAuthorization();\n";
    }

    private static string GenerateRateLimitServiceRegistration(NinjadogRateLimitConfiguration? rateLimit, bool hasAuth)
    {
        if (rateLimit is null && !hasAuth)
        {
            return string.Empty;
        }

        var global = rateLimit is null
            ? string.Empty
            : $$"""


                    // Every client address has its own limit
                    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                        RateLimitPartition.GetSlidingWindowLimiter(
                            context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
                            _ => new SlidingWindowRateLimiterOptions
                            {
                                PermitLimit = {{rateLimit.PermitLimit}},
                                Window = TimeSpan.FromSeconds({{rateLimit.WindowSeconds}}),
                                SegmentsPerWindow = {{rateLimit.SegmentsPerWindow}}
                            }));
                """;

        var auth = !hasAuth
            ? string.Empty
            : """


                    // Against guessed passwords: 10 attempts per minute and client address
                    options.AddPolicy("auth", context =>
                        RateLimitPartition.GetFixedWindowLimiter(
                            context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
                            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
                """;

        return $$"""

                 services.AddRateLimiter(options =>
                 {
                     options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;{{global}}{{auth}}
                 });

                 """;
    }
}
