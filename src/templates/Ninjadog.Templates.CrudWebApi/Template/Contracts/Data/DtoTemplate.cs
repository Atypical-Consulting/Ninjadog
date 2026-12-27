namespace Ninjadog.Templates.CrudWebAPI.Template.Contracts.Data;

/// <summary>
/// This template generates the DTO class for a given entity.
/// </summary>
public sealed class DtoTemplate : NinjadogTemplate
{
    private bool _hasAuth;

    /// <inheritdoc />
    public override string Name => "DataTransferObject";

    /// <inheritdoc />
    public override IEnumerable<NinjadogContentFile> GenerateMany(NinjadogSettings ninjadogSettings)
    {
        _hasAuth = ninjadogSettings.Config.Auth is not null;
        return base.GenerateMany(ninjadogSettings);
    }

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOneByEntity(
        NinjadogEntityWithKey entity, string rootNamespace)
    {
        var st = entity.StringTokens;
        var ns = $"{rootNamespace}.Contracts.Data";
        var fileName = $"{st.ClassModelDto}.cs";

        var owner = entity.GetAccess(_hasAuth).HasOwner ? "\n\n    public string? CreatedBy { get; set; }" : string.Empty;

        var content =
            $$"""

              {{WriteFileScopedNamespace(ns)}}

              public partial class {{st.ClassModelDto}}
              {
              {{EntityCode.GenerateModelProperties(entity)}}{{owner}}
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
