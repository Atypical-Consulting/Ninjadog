namespace Ninjadog.Templates.CrudWebAPI.Template.Endpoints;

/// <summary>
/// This template generates the Create endpoint for a given entity.
/// </summary>
public sealed class CreateEndpointTemplate
    : EndpointTemplateBase
{
    /// <inheritdoc />
    public override string Name => "CreateEndpoint";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOneByEntity(
        NinjadogEntityWithKey entity, string rootNamespace)
    {
        var st = entity.StringTokens;
        var ns = $"{rootNamespace}.Endpoints";
        var fileName = Path.Combine(st.Model, $"{st.ClassCreateModelEndpoint}.cs");
        var entityKey = entity.Properties.GetEntityKey();

        // FastEndpoints refuses a request type without properties.
        var hasRequest = entity.HasClientKey() || entity.Properties.Count > 1;
        var (baseClass, parameters, request) = hasRequest
            ? ($"Endpoint<{st.ClassCreateModelRequest}, {st.ClassModelResponse}>", $"{st.ClassCreateModelRequest} req, CancellationToken ct", "req")
            : ($"EndpointWithoutRequest<{st.ClassModelResponse}>", "CancellationToken ct", $"new {st.ClassCreateModelRequest}()");

        var (services, checks) = GenerateParentChecks(entity);

        var content =
            $$"""

              using {{rootNamespace}}.Contracts.Requests;
              using {{rootNamespace}}.Contracts.Responses;
              using {{rootNamespace}}.Mapping;
              using {{rootNamespace}}.Services;
              using FastEndpoints;

              {{WriteFileScopedNamespace(ns)}}

              public partial class {{st.ClassCreateModelEndpoint}}({{st.InterfaceModelService}} {{st.VarModelService}}{{services}})
                  : {{baseClass}}
              {
                  public override void Configure()
                  {
                      Post("{{st.ModelEndpoint}}");{{GenerateAccessCall(entity.GetAccess(HasAuth).Write)}}{{GenerateVersionCall(ApiVersion)}}
                  }

                  public override async Task HandleAsync({{parameters}})
                  {
              {{checks}}        var {{st.VarModel}} = {{request}}.{{st.MethodToModel}}();

                      await {{st.VarModelService}}.CreateAsync({{st.VarModel}});

                      var {{st.VarModelResponse}} = {{st.VarModel}}.{{st.MethodToModelResponse}}();
                      await Send.CreatedAtAsync<{{st.ClassGetModelEndpoint}}>(
                          new RouteValueDictionary { ["{{entity.GetKeyRouteName()}}"] = {{st.VarModel}}.{{entityKey.PascalKey}} },
                          {{st.VarModelResponse}}, generateAbsoluteUrl: true, cancellation: ct);
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
