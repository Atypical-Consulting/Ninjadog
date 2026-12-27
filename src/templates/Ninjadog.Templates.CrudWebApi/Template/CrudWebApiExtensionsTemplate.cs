using Ninjadog.Templates.CrudWebAPI.Template.Database;

namespace Ninjadog.Templates.CrudWebAPI.Template;

/// <summary>
/// This template generates the extensions class for the Template project.
/// </summary>
public class CrudWebApiExtensionsTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "CrudWebApiExtensions";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var config = ninjadogSettings.Config;
        var rootNamespace = config.RootNamespace;
        const string fileName = "CrudWebApiExtensions.cs";

        // OpenAPI and client generation need reflection, which Native AOT removes.
        var aot = config.Aot;

        // FastEndpoints.Generator names its namespace after the assembly.
        var modeUsings = aot
            ? $"using {string.Concat(config.Name.Select(c => char.IsLetterOrDigit(c) || c == '.' ? c : '_'))}.CrudWebAPI;\n"
            : """
              using FastEndpoints.ClientGen;
              using FastEndpoints.Swagger;

              """;

        var content =
            $$"""

              using Microsoft.AspNetCore.Diagnostics;
              using {{rootNamespace}}.Database;
              using {{rootNamespace}}.Repositories;
              using {{rootNamespace}}.Services;
              using FastEndpoints;
              {{modeUsings}}using FluentValidation;
              {{DatabaseProviderHelper.GetConnectionFactoryDetails(config.DatabaseProvider).UsingDirective}}
              using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

              {{WriteFileScopedNamespace(rootNamespace)}}

              public static class NinjadogExtensions
              {
                  public static IServiceCollection AddNinjadog(
                      this IServiceCollection services,
                      ConfigurationManager config)
                  {
              {{(aot ? GenerateAotServices() : GenerateServices(config))}}

              {{GenerateDependencies(ninjadogSettings)}}

                      return services;
                  }

                  public static WebApplication UseNinjadog(this WebApplication app)
                  {
                      app.UseGlobalExceptionHandler();
                      app.UseDefaultFiles();
                      app.UseStaticFiles();
              {{GenerateHeaderVersioning(config.Versioning)}}{{GenerateUseFastEndpoints(config)}}
              {{(aot ? string.Empty : GenerateUseOpenApi(rootNamespace))}}
                      return app;
                  }

              {{GenerateGlobalExceptionHandler(config)}}
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static string GenerateServices(NinjadogConfiguration config)
    {
        // FastEndpoints leaves versioned endpoints out of the document unless told otherwise.
        var maxVersion = config.Versioning is { IsUrlPath: true } versioning
            ? $"\n            o.MaxEndpointVersion = {versioning.DefaultVersion};"
            : string.Empty;

        return $$"""
                         services.AddFastEndpoints();
                         services.SwaggerDocument(o =>
                         {{{maxVersion}}
                             o.EnableJWTBearerAuth = {{(config.Auth is null ? "false" : "true")}};
                             o.DocumentSettings = s =>
                             {
                                 s.DocumentName = "v1";
                                 s.Title = {{CSharp.Literal(config.Name)}};
                                 s.Version = {{CSharp.Literal($"v{config.Version}")}};
                                 s.Description = {{CSharp.Literal(config.Description)}};
                             };
                         });
                 """;
    }

    private static string GenerateAotServices()
    {
        return """
                       services.AddFastEndpoints(DiscoveredTypes.All);
                       services.ConfigureHttpJsonOptions(o =>
                           o.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default));
               """;
    }

    private static string GenerateUseOpenApi(string rootNamespace)
    {
        var client = CSharp.Literal($"{rootNamespace}.Client");

        return $$"""
                         app.UseSwaggerGen();

                         app.MapCSharpClientEndpoint("/cs-client", "v1", s =>
                         {
                             s.ClassName = "ApiClient";
                             s.CSharpGeneratorSettings.Namespace = {{client}};
                         });

                         app.MapTypeScriptClientEndpoint("/ts-client", "v1", s =>
                         {
                             s.ClassName = "ApiClient";
                             s.TypeScriptGeneratorSettings.Namespace = {{client}};
                         });

                 """;
    }

    private static string GenerateDependencies(NinjadogSettings settings)
    {
        var factory = DatabaseProviderHelper.GetConnectionFactoryDetails(settings.Config.DatabaseProvider).ClassName;
        var entities = settings.Entities.FromKeys();

        var lines = new List<string>
        {
            "var connectionString = config[\"Database:ConnectionString\"]",
            "    ?? throw new InvalidOperationException(\"Database:ConnectionString is not configured.\");",
            string.Empty,
            $"services.AddSingleton<IDbConnectionFactory>(_ => new {factory}(connectionString));",
            "services.AddSingleton<DatabaseInitializer>();"
        };

        if (entities.Exists(e => e.SeedData is { Count: > 0 }))
        {
            lines.Add("services.AddSingleton<DatabaseSeeder>();");
        }

        if (settings.Config.Auth is not null)
        {
            // Qualified, because an entity named User or Token has the same interfaces.
            lines.Add("services.AddSingleton<Auth.ITokenService, Auth.TokenService>();");
            lines.Add("services.AddScoped<Auth.IUserRepository, Auth.UserRepository>();");
            lines.Add("services.AddSingleton<Auth.UserInitializer>();");
            lines.Add("services.AddHttpContextAccessor();");
            lines.Add("services.AddScoped<Auth.CurrentUser>();");
        }

        foreach (var st in entities.Select(e => e.StringTokens))
        {
            lines.Add($"services.AddScoped<{st.InterfaceModelRepository}, {st.ClassModelRepository}>();");
            lines.Add($"services.AddScoped<{st.InterfaceModelService}, {st.ClassModelService}>();");
        }

        return string.Join("\n", lines.Select(l => l.Length == 0 ? l : $"        {l}"));
    }

    private static string GenerateGlobalExceptionHandler(NinjadogConfiguration config)
    {
        var options = config.Aot ? "AppJsonSerializerContext.Default.ProblemDetails" : "options: null";
        var conflict = DatabaseProviderHelper.GetConflictPattern(config.DatabaseProvider);
        var invalidData = DatabaseProviderHelper.GetInvalidDataPattern(config.DatabaseProvider);
        var clientErrors = invalidData is null ? conflict : $"{conflict}\n                or {invalidData}";
        var invalidDataCase = invalidData is null ? string.Empty : $$"""

                                  {{invalidData}} => new ProblemDetails
                                  {
                                      Status = StatusCodes.Status400BadRequest,
                                      Title = "The request has a value that cannot be stored.",
                                      Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                                      Detail = "A number is out of range, a text is too long, or a character is not supported."
                                  },
              """;

        return
            $$"""
                  private static void UseGlobalExceptionHandler(this WebApplication app)
                  {
                      app.UseExceptionHandler(new ExceptionHandlerOptions
                      {
                          // The fault of the client: no stack trace in the log
                          SuppressDiagnosticsCallback = ctx => ctx.Exception is {{clientErrors}},
                          ExceptionHandler = async ctx =>
                          {
                              var problem = ctx.Features.Get<IExceptionHandlerFeature>()?.Error switch
                              {
                                  ValidationException ex => new ProblemDetails
                                  {
                                      Status = StatusCodes.Status400BadRequest,
                                      Title = "One or more validation errors occurred.",
                                      Type = "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                                      Detail = "See the errors property for details.",
                                      Extensions =
                                      {
                                          ["errors"] = ex.Errors
                                              .GroupBy(f => f.PropertyName)
                                              .ToDictionary(g => g.Key, g => g.Select(f => f.ErrorMessage).ToArray())
                                      }
                                  },
                                  {{conflict}} => new ProblemDetails
                                  {
                                      Status = StatusCodes.Status409Conflict,
                                      Title = "The request conflicts with existing data.",
                                      Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10",
                                      Detail = "The record already exists, or its relation to another record would break."
                                  },{{invalidDataCase}}
                                  _ => new ProblemDetails
                                  {
                                      Status = StatusCodes.Status500InternalServerError,
                                      Title = "An unexpected error occurred.",
                                      Type = "https://tools.ietf.org/html/rfc9110#section-15.6.1"
                                  }
                              };

                              ctx.Response.StatusCode = problem.Status!.Value;
                              await ctx.Response.WriteAsJsonAsync(
                                  problem, {{options}}, "application/problem+json", ctx.RequestAborted);
                          }
                      });
                  }
              """;
    }

    private static string GenerateHeaderVersioning(NinjadogVersioningConfiguration? versioning)
    {
        if (versioning is null or { IsUrlPath: true })
        {
            return string.Empty;
        }

        var header = CSharp.Literal(versioning.HeaderName);

        return $$"""
                         app.Use(async (ctx, next) =>
                         {
                             // This API has one version: accept it, or no version at all
                             var version = ctx.Request.Headers[{{header}}].ToString();
                             if (version is not ("" or "{{versioning.DefaultVersion}}"))
                             {
                                 ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                                 return;
                             }

                             await next(ctx);
                         });

                 """;
    }

    private static string GenerateUseFastEndpoints(NinjadogConfiguration config)
    {
        var lines = new List<string>();

        if (config.Versioning is { IsUrlPath: true } versioning)
        {
            lines.Add($"c.Versioning.Prefix = {CSharp.Literal(versioning.Prefix)};");
            lines.Add("c.Versioning.PrependToRoute = true;");
        }

        if (config.Aot)
        {
            var assembly = new string([.. $"{config.Name}CrudWebAPI".Where(char.IsAsciiLetterOrDigit)]);
            lines.Add("c.Serializer.Options.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);");
            lines.Add($"c.Binding.ReflectionCache.AddFrom{assembly}();");
        }

        return lines.Count == 0
            ? "        app.UseFastEndpoints();"
            : $$"""
                        app.UseFastEndpoints(c =>
                        {
                            {{string.Join("\n            ", lines)}}
                        });
                """;
    }
}
