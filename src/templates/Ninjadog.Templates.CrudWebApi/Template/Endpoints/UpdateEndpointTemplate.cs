namespace Ninjadog.Templates.CrudWebAPI.Template.Endpoints;

/// <summary>
/// This template generates the Update endpoint for a given entity.
/// </summary>
public sealed class UpdateEndpointTemplate
    : EndpointTemplateBase
{
    /// <inheritdoc />
    public override string Name => "UpdateEndpoint";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOneByEntity(
        NinjadogEntityWithKey entity, string rootNamespace)
    {
        var st = entity.StringTokens;
        var ns = $"{rootNamespace}.Endpoints";
        var fileName = Path.Combine(st.Model, $"{st.ClassUpdateModelEndpoint}.cs");
        var entityKey = entity.Properties.GetEntityKey();

        var (services, checks) = GenerateParentChecks(entity);

        var content =
            $$"""

              using {{rootNamespace}}.Contracts.Requests;
              using {{rootNamespace}}.Contracts.Responses;
              using {{rootNamespace}}.Mapping;
              using {{rootNamespace}}.Services;
              using FastEndpoints;

              {{WriteFileScopedNamespace(ns)}}

              public partial class {{st.ClassUpdateModelEndpoint}}({{st.InterfaceModelService}} {{st.VarModelService}}{{services}})
                  : Endpoint<{{st.ClassUpdateModelRequest}}, {{st.ClassModelResponse}}>
              {
                  public override void Configure()
                  {
                      Put("{{st.ModelEndpoint}}/{{EntityCode.GetRouteParameter(entity.GetKeyRouteName(), entityKey.Type)}}");{{GenerateAccessCall(entity.GetAccess(HasAuth).Write)}}{{GenerateVersionCall(ApiVersion)}}
                  }

                  public override async Task HandleAsync({{st.ClassUpdateModelRequest}} req, CancellationToken ct)
                  {
              {{checks}}        var {{st.VarModel}} = req.{{st.MethodToModel}}();
                      var updated = await {{st.VarModelService}}.UpdateAsync({{st.VarModel}});

                      if (!updated)
                      {
                          await Send.NotFoundAsync(ct);
                          return;
                      }

                      var {{st.VarModelResponse}} = {{st.VarModel}}.{{st.MethodToModelResponse}}();
                      await Send.OkAsync({{st.VarModelResponse}}, ct);
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
