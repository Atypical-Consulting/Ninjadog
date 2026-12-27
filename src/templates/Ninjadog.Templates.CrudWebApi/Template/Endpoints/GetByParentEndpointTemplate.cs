namespace Ninjadog.Templates.CrudWebAPI.Template.Endpoints;

/// <summary>
/// This template generates nested GET endpoints for child entities under their parent.
/// For example, GET /parents/{parentId}/children.
/// </summary>
public sealed class GetByParentEndpointTemplate
    : EndpointTemplateBase
{
    /// <inheritdoc />
    public override string Name => "GetByParentEndpoint";

    /// <inheritdoc />
    public override IEnumerable<NinjadogContentFile> GenerateMany(NinjadogSettings ninjadogSettings)
    {
        CacheSettings(ninjadogSettings);
        var entities = ninjadogSettings.Entities.FromKeys();

        foreach (var entity in entities)
        {
            if (entity.Relationships == null)
            {
                continue;
            }

            var childNames = entity.Relationships.Values
                .Where(r => r.RelationshipType == NinjadogEntityRelationshipType.OneToMany)
                .Select(r => r.RelatedEntity)
                .Distinct();

            foreach (var childName in childNames)
            {
                var child = entities.FirstOrDefault(e => e.Key == childName);

                // Without a foreign key there is nothing to select the children by.
                if (child is not null && EntityCode.GetForeignKey(entity, child) is { } foreignKey)
                {
                    yield return GenerateNestedEndpoint(entity, child, foreignKey, ninjadogSettings.Config.RootNamespace);
                }
            }
        }
    }

    private NinjadogContentFile GenerateNestedEndpoint(
        NinjadogEntityWithKey parentEntity,
        NinjadogEntityWithKey childEntity,
        NinjadogEntityPropertyWithKey foreignKey,
        string rootNamespace)
    {
        var parentSt = parentEntity.StringTokens;
        var childSt = childEntity.StringTokens;
        var parentKey = parentEntity.Properties.GetEntityKey();
        var ns = $"{rootNamespace}.Endpoints";
        var className = $"Get{childSt.Models}By{parentSt.Model}Endpoint";
        var fileName = Path.Combine(childSt.Model, $"{className}.cs");

        // VarModel is escaped when it is a keyword, such as @event.
        var parentId = $"{parentSt.VarModel.TrimStart('@')}Id";

        // A self-referencing entity needs its service only once.
        var services = parentEntity.Key == childEntity.Key
            ? $"{childSt.InterfaceModelService} {childSt.VarModelService}"
            : $"{parentSt.InterfaceModelService} {parentSt.VarModelService}, {childSt.InterfaceModelService} {childSt.VarModelService}";

        var content =
            $$"""

              using {{rootNamespace}}.Contracts.Responses;
              using {{rootNamespace}}.Mapping;
              using {{rootNamespace}}.Services;
              using FastEndpoints;

              {{WriteFileScopedNamespace(ns)}}

              public partial class {{className}}({{services}})
                  : EndpointWithoutRequest<{{childSt.ClassGetAllModelsResponse}}>
              {
                  public override void Configure()
                  {
                      Get("{{parentSt.ModelEndpoint}}/{{EntityCode.GetRouteParameter(parentId, parentKey.Type)}}{{childSt.ModelEndpoint}}");{{GenerateAccessCall(parentEntity.GetAccess(HasAuth).Read, childEntity.GetAccess(HasAuth).Read)}}{{GenerateVersionCall(ApiVersion)}}
                  }

                  public override async Task HandleAsync(CancellationToken ct)
                  {
                      var {{parentId}} = Route<{{CSharp.TypeName(parentKey.Type)}}>("{{parentId}}"){{(CSharp.IsReferenceType(parentKey.Type) ? "!" : string.Empty)}};
                      if (await {{parentSt.VarModelService}}.GetAsync({{parentId}}) is null)
                      {
                          await Send.NotFoundAsync(ct);
                          return;
                      }

                      var page = int.TryParse(HttpContext.Request.Query["page"], out var p) && p > 0 ? p : 1;
                      var pageSize = int.TryParse(HttpContext.Request.Query["pageSize"], out var ps) && ps > 0 ? Math.Min(ps, 100) : 10;

                      var ({{childSt.VarModels}}, totalCount) = await {{childSt.VarModelService}}.GetAllAsync(
                          page, pageSize, new Dictionary<string, object> { ["{{foreignKey.PascalKey}}"] = {{parentId}} });
                      var {{childSt.VarModelsResponse}} = {{childSt.VarModels}}.{{childSt.MethodToModelsResponse}}(page, pageSize, totalCount);
                      await Send.OkAsync({{childSt.VarModelsResponse}}, ct);
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
