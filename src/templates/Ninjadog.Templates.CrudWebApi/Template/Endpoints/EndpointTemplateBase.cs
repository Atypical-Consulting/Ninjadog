namespace Ninjadog.Templates.CrudWebAPI.Template.Endpoints;

/// <summary>
/// Base class for endpoint templates that caches auth and versioning settings
/// from the GenerateMany pipeline.
/// </summary>
public abstract class EndpointTemplateBase
    : NinjadogTemplate
{
    /// <summary>
    /// Gets a value indicating whether auth is enabled.
    /// </summary>
    protected bool HasAuth { get; private set; }

    /// <summary>
    /// Gets the entities.
    /// </summary>
    protected IReadOnlyList<NinjadogEntityWithKey> Entities { get; private set; } = [];

    /// <summary>
    /// Gets the API version number when the URL carries it.
    /// </summary>
    protected int? ApiVersion { get; private set; }

    /// <inheritdoc />
    public override IEnumerable<NinjadogContentFile> GenerateMany(NinjadogSettings ninjadogSettings)
    {
        CacheSettings(ninjadogSettings);
        return base.GenerateMany(ninjadogSettings);
    }

    /// <summary>
    /// Generates the line that opens or closes the endpoint. FastEndpoints asks for a token by default.
    /// </summary>
    /// <param name="levels">The access levels that the caller needs, all of them.</param>
    /// <returns>The line, or nothing when any signed-in user can call the endpoint.</returns>
    protected static string GenerateAccessCall(params string[] levels)
    {
        return levels.Contains(NinjadogEntityAccess.Admin) ? "\n        Roles(\"Admin\");"
            : levels.All(level => level == NinjadogEntityAccess.Public) ? "\n        AllowAnonymous();"
            : string.Empty;
    }

    /// <summary>
    /// Caches auth and versioning settings from the provided configuration.
    /// Can be called by subclasses that override GenerateMany with custom iteration logic.
    /// </summary>
    /// <param name="ninjadogSettings">The settings to cache from.</param>
    protected void CacheSettings(NinjadogSettings ninjadogSettings)
    {
        HasAuth = ninjadogSettings.Config.Auth is not null;
        Entities = ninjadogSettings.Entities.FromKeys();
        ApiVersion = ninjadogSettings.Config.Versioning is { IsUrlPath: true } versioning
            ? versioning.DefaultVersion
            : null;
    }

    /// <summary>
    /// Generates the checks that the parents of a row are rows that the caller can see. The foreign key of the
    /// database only checks that they exist.
    /// </summary>
    /// <param name="entity">The entity that is written.</param>
    /// <returns>The services to inject, and the checks.</returns>
    protected (string Services, string Checks) GenerateParentChecks(NinjadogEntityWithKey entity)
    {
        var parents = entity.GetParents([.. Entities])
            .Where(x => x.Parent.GetAccess(HasAuth).Read == NinjadogEntityAccess.Owner)
            .ToList();

        var services = parents.Select(x => x.Parent)
            .Where(parent => parent.Key != entity.Key)
            .DistinctBy(parent => parent.Key)
            .Select(parent => $", {parent.StringTokens.InterfaceModelService} {parent.StringTokens.VarModelService}");

        var checks = parents.Select((x, i) => $$"""
                    if (req.{{x.ForeignKey.PascalKey}} is { } parent{{i + 1}} && await {{x.Parent.StringTokens.VarModelService}}.GetAsync(parent{{i + 1}}) is null)
                    {
                        ThrowError(r => r.{{x.ForeignKey.PascalKey}}, "This {{x.Parent.StringTokens.ModelHumanized}} does not exist.", StatusCodes.Status409Conflict);
                    }


            """);

        return (string.Concat(services), string.Concat(checks));
    }
}
