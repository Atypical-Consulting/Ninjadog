namespace Ninjadog.Templates.CrudWebAPI.Template.Contracts.Requests;

/// <summary>
/// This template generates the Update request for a given entity.
/// </summary>
public sealed class UpdateRequestTemplate
    : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "UpdateRequest";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOneByEntity(
        NinjadogEntityWithKey entity, string rootNamespace)
    {
        var st = entity.StringTokens;
        var ns = $"{rootNamespace}.Contracts.Requests";
        var fileName = $"{st.ClassUpdateModelRequest}.cs";

        var content =
            $$"""

              using FastEndpoints;

              {{WriteFileScopedNamespace(ns)}}

              /// <summary>
              ///     Request to update a {{st.Model}}.
              /// </summary>
              public partial class {{st.ClassUpdateModelRequest}}
              {
              {{EntityCode.GenerateRequestProperties(entity, includeKey: true, keyAttribute: "[RouteParam]")}}
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
