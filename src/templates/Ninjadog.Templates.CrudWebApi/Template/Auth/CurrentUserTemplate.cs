namespace Ninjadog.Templates.CrudWebAPI.Template.Auth;

/// <summary>
/// Generates CurrentUser.cs, which tells the repositories who is calling.
/// </summary>
public class CurrentUserTemplate : AuthTemplateBase
{
    /// <inheritdoc />
    public override string Name => "CurrentUser";

    /// <inheritdoc />
    protected override NinjadogContentFile GenerateAuthContent(
        NinjadogSettings settings, NinjadogAuthConfiguration auth)
    {
        const string fileName = "CurrentUser.cs";

        var content =
            $$"""

              using System.Security.Claims;

              {{WriteFileScopedNamespace($"{settings.Config.RootNamespace}.Auth")}}

              /// <summary>
              /// The user of the current request. Outside a request there is none, and nobody's rows are visible.
              /// </summary>
              public class CurrentUser(IHttpContextAccessor accessor)
              {
                  public string? Id => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);

                  public bool IsAdmin => accessor.HttpContext?.User.IsInRole("Admin") == true;
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }
}
