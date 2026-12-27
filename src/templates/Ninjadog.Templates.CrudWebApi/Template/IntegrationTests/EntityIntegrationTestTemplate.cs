namespace Ninjadog.Templates.CrudWebAPI.Template.IntegrationTests;

/// <summary>
/// This template generates a per-entity integration test class that exercises
/// the CRUD endpoints (Create, GetAll, Get, Update, Delete) via HTTP.
/// </summary>
public sealed class EntityIntegrationTestTemplate : NinjadogTemplate
{
    private List<NinjadogEntityWithKey> _entities = [];
    private NinjadogVersioningConfiguration? _versioning;
    private bool _hasAuth;

    /// <inheritdoc />
    public override string Name => "EntityIntegrationTest";

    /// <inheritdoc />
    public override IEnumerable<NinjadogContentFile> GenerateMany(NinjadogSettings ninjadogSettings)
    {
        _entities = ninjadogSettings.Entities.FromKeys();
        _versioning = ninjadogSettings.Config.Versioning;
        _hasAuth = ninjadogSettings.Config.Auth is not null;
        return base.GenerateMany(ninjadogSettings);
    }

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOneByEntity(
        NinjadogEntityWithKey entity, string rootNamespace)
    {
        var st = entity.StringTokens;
        var entityKey = entity.Properties.GetEntityKey();
        var fileName = $"{st.Model}EndpointTests.cs";

        var parents = new List<(string Key, string Variable, string Code)>();
        var create = GenerateCreateRequest(entity, parents, []);

        // Without a valid sample there is no request to send, but the test still shows up as skipped.
        var fact = create is null || entity.Properties.FromKeys().Exists(p => SampleValues.Get(p, updated: true) is null)
            ? "[Fact(Skip = \"No sample value matches the validation rules: write the requests by hand.\")]"
            : "[Fact]";

        var content =
            $$"""

              using System.Net;
              using System.Net.Http.Json;
              using {{rootNamespace}}.Contracts.Requests;
              using {{rootNamespace}}.Contracts.Responses;
              using Xunit;

              {{WriteFileScopedNamespace($"{rootNamespace}.IntegrationTests")}}

              /// <summary>
              /// Integration tests for the {{st.Model}} CRUD endpoints.
              /// </summary>
              public class {{st.Model}}EndpointTests : IntegrationTestBase
              {
                  private const string BaseUrl = {{CSharp.Literal(EntityCode.GetUrl(st.ModelEndpoint, _versioning))}};

                  {{fact}}
                  public async Task Create{{st.Model}}_WithValidRequest_ReturnsCreated()
                  {
                      var request = await NewCreateRequestAsync();

                      var response = await Client.PostAsJsonAsync(BaseUrl, request);

                      Assert.Equal(HttpStatusCode.Created, response.StatusCode);
                      var created = await ReadAsync<{{st.ClassModelResponse}}>(response);
                      var stored = await Client.GetFromJsonAsync<{{st.ClassModelResponse}}>(response.Headers.Location);
                      Assert.Equal(created.{{entityKey.PascalKey}}, stored!.{{entityKey.PascalKey}});
              {{GenerateAssertions(entity)}}
                  }

                  {{fact}}
                  public async Task GetAll{{st.Models}}_AfterCreating_ReturnsCollection()
                  {
                      await CreateAsync<{{st.ClassModelResponse}}>(BaseUrl, await NewCreateRequestAsync());

                      var result = await Client.GetFromJsonAsync<{{st.ClassGetAllModelsResponse}}>(BaseUrl);

                      Assert.NotEmpty(result!.{{st.Models}});
                  }

                  {{fact}}
                  public async Task Update{{st.Model}}_WithValidRequest_ReturnsOk()
                  {
                      var created = await CreateAsync<{{st.ClassModelResponse}}>(BaseUrl, await NewCreateRequestAsync());
                      var url = UrlOf(BaseUrl, created.{{entityKey.PascalKey}});
                      var request = {{GenerateUpdateRequest(entity)}};

                      var response = await Client.PutAsJsonAsync(url, request);

                      Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                      var stored = await Client.GetFromJsonAsync<{{st.ClassModelResponse}}>(url);
                      Assert.Equal(created.{{entityKey.PascalKey}}, stored!.{{entityKey.PascalKey}});
              {{GenerateAssertions(entity)}}
                  }

                  {{fact}}
                  public async Task Delete{{st.Model}}_WithValidId_ReturnsNoContent()
                  {
                      var created = await CreateAsync<{{st.ClassModelResponse}}>(BaseUrl, await NewCreateRequestAsync());
                      var url = UrlOf(BaseUrl, created.{{entityKey.PascalKey}});

                      var response = await Client.DeleteAsync(url);

                      Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
                      Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync(url)).StatusCode);
                  }

                  [Fact]
                  public async Task Get{{st.Model}}_WithUnknownId_ReturnsNotFound()
                  {
                      var response = await Client.GetAsync(UrlOf(BaseUrl, {{GenerateUnknownKey(entityKey)}}));

                      Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                  }

                  [Fact]
                  public async Task Delete{{st.Model}}_WithUnknownId_ReturnsNotFound()
                  {
                      var response = await Client.DeleteAsync(UrlOf(BaseUrl, {{GenerateUnknownKey(entityKey)}}));

                      Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                  }

              {{GenerateAccessTests(entity, fact)}}    private async Task<{{st.ClassCreateModelRequest}}> NewCreateRequestAsync()
                  {
              {{string.Concat(parents.Select(x => x.Code))}}        {{(parents.Count == 0 ? "await Task.CompletedTask;\n        " : string.Empty)}}return {{create ?? $"await Task.FromException<{st.ClassCreateModelRequest}>(new NotImplementedException())"}};
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static string GenerateAssertions(NinjadogEntityWithKey entity)
    {
        var assertions = entity.Properties.FromKeys()
            .Where(p => !p.IsKey)
            .Select(p => $"        Assert.Equal(request.{p.PascalKey}, stored.{p.PascalKey});");

        return string.Join("\n", assertions);
    }

    private static string GenerateUnknownKey(NinjadogEntityPropertyWithKey key)
    {
        return CSharp.TypeName(key.Type) switch
        {
            "Guid" => "Guid.Empty",
            "int" => "int.MaxValue",
            "long" => "long.MaxValue",
            _ => "\"nonexistent\""
        };
    }

    private static string GenerateObject(string className, IEnumerable<string> assignments)
    {
        return $$"""
                 new {{className}}
                         {
                             {{string.Join(",\n            ", assignments)}}
                         }
                 """;
    }

    private string GenerateAccessTests(NinjadogEntityWithKey entity, string fact)
    {
        var st = entity.StringTokens;
        var access = entity.GetAccess(_hasAuth);
        var key = entity.Properties.GetEntityKey();
        var tests = string.Empty;

        if (access.Read != NinjadogEntityAccess.Public)
        {
            tests += $$"""
                           [Fact]
                           public async Task GetAll{{st.Models}}_WithoutToken_ReturnsUnauthorized()
                           {
                               Client.DefaultRequestHeaders.Authorization = null;

                               Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync(BaseUrl)).StatusCode);
                           }


                       """;
        }

        if (access.Write != NinjadogEntityAccess.Public)
        {
            tests += $$"""
                           [Fact]
                           public async Task Delete{{st.Model}}_WithoutToken_ReturnsUnauthorized()
                           {
                               Client.DefaultRequestHeaders.Authorization = null;

                               var response = await Client.DeleteAsync(UrlOf(BaseUrl, {{GenerateUnknownKey(key)}}));

                               Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                           }


                       """;
        }

        if (access.HasOwner)
        {
            var read = access.Read == NinjadogEntityAccess.Owner
                ? $"""

                          Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync(url)).StatusCode);
                          Assert.Empty((await Client.GetFromJsonAsync<{st.ClassGetAllModelsResponse}>(BaseUrl))!.{st.Models});
                  """
                : string.Empty;
            var write = access.Write == NinjadogEntityAccess.Admin
                ? string.Empty
                : "\n        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync(url)).StatusCode);";

            tests += $$"""
                           {{fact}}
                           public async Task {{st.Model}}_OfAnotherUser_IsNotFound()
                           {
                               var created = await CreateAsync<{{st.ClassModelResponse}}>(BaseUrl, await NewCreateRequestAsync());
                               var url = UrlOf(BaseUrl, created.{{key.PascalKey}});

                               SignIn("someone-else");
                       {{read}}{{write}}
                           }


                       """;
        }

        return tests;
    }

    private string GenerateUpdateRequest(NinjadogEntityWithKey entity)
    {
        // The update keeps the parents: they are the only ones that exist.
        var foreignKeys = entity.GetParents(_entities).ConvertAll(x => x.ForeignKey.Key);

        return GenerateObject(
            entity.StringTokens.ClassUpdateModelRequest,
            entity.Properties.FromKeys()
                .Where(p => !p.IsKey)
                .Select(p => foreignKeys.Contains(p.Key)
                    ? $"{p.PascalKey} = created.{p.PascalKey}"
                    : $"{p.PascalKey} = {SampleValues.Get(p, updated: true)?.CSharp ?? "default!"}"));
    }

    /// <summary>
    /// Generates a create request and, before it, the statements that create the parents it refers to.
    /// Returns null when no valid request is known.
    /// </summary>
    private string? GenerateCreateRequest(
        NinjadogEntityWithKey entity, List<(string Key, string Variable, string Code)> statements, List<string> path)
    {
        var parents = entity.GetParents(_entities);
        var assignments = new List<string>();
        List<string> childPath = [.. path, entity.Key];

        foreach (var p in entity.Properties.FromKeys().Where(p => !p.IsKey || entity.HasClientKey()))
        {
            var parent = parents.Find(x => x.ForeignKey.Key == p.Key).Parent;

            if (parent is null)
            {
                if (SampleValues.Get(p) is not { } sample)
                {
                    return null;
                }

                assignments.Add($"{p.PascalKey} = {sample.CSharp}");
            }
            else if (!childPath.Contains(parent.Key))
            {
                var variable = statements.Find(x => x.Key == parent.Key).Variable;

                if (variable is null)
                {
                    if (GenerateCreateRequest(parent, statements, childPath) is not { } request)
                    {
                        return null;
                    }

                    var st = parent.StringTokens;
                    variable = $"{st.VarModel}{statements.Count + 1}";
                    statements.Add((parent.Key, variable, $"""
                                                                   var {variable} = await CreateAsync<{st.ClassModelResponse}>(
                                                                       {CSharp.Literal(EntityCode.GetUrl(st.ModelEndpoint, _versioning))},
                                                                       {request});


                                                           """));
                }

                assignments.Add($"{p.PascalKey} = {variable}.{parent.Properties.GetEntityKey().PascalKey}");
            }
            else if (p.Required)
            {
                // The first record of a cycle cannot satisfy its own foreign key.
                return null;
            }
        }

        return GenerateObject(entity.StringTokens.ClassCreateModelRequest, assignments);
    }
}
