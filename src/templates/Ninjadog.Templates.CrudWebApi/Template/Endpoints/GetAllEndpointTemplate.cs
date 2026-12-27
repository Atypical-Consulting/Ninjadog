namespace Ninjadog.Templates.CrudWebAPI.Template.Endpoints;

/// <summary>
/// This template generates the GetAll endpoint for a given entity.
/// </summary>
public sealed class GetAllEndpointTemplate
    : EndpointTemplateBase
{
    /// <inheritdoc />
    public override string Name => "GetAllEndpoint";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOneByEntity(
        NinjadogEntityWithKey entity, string rootNamespace)
    {
        var st = entity.StringTokens;
        var ns = $"{rootNamespace}.Endpoints";
        var fileName = Path.Combine(st.Model, $"{st.ClassGetAllModelsEndpoint}.cs");

        // The names of the paging and sorting parameters are taken, and a binary value has no text form.
        var filters = entity.Properties.FromKeys()
            .Where(p => !p.IsKey && CSharp.TypeName(p.Type) != "byte[]")
            .Where(p => p.PascalKey.ToLowerInvariant() is not ("page" or "pagesize" or "sortby" or "sortdir"))
            .Select(p => $"        [\"{p.PascalKey}\"] = value => {GenerateParser(p.Type)}")
            .ToList();

        var content =
            $$"""

              using System.Globalization;
              using {{rootNamespace}}.Contracts.Responses;
              using {{rootNamespace}}.Mapping;
              using {{rootNamespace}}.Services;
              using FastEndpoints;

              {{WriteFileScopedNamespace(ns)}}

              public partial class {{st.ClassGetAllModelsEndpoint}}({{st.InterfaceModelService}} {{st.VarModelService}})
                  : EndpointWithoutRequest<{{st.ClassGetAllModelsResponse}}>
              {
                  private static readonly Dictionary<string, Func<string, object>> FilterParsers = new(StringComparer.OrdinalIgnoreCase)
                  {
              {{string.Join(",\n", filters)}}
                  };

                  public override void Configure()
                  {
                      Get("{{st.ModelEndpoint}}");{{GenerateAccessCall(entity.GetAccess(HasAuth).Read)}}{{GenerateVersionCall(ApiVersion)}}
                  }

                  public override async Task HandleAsync(CancellationToken ct)
                  {
                      var page = int.TryParse(HttpContext.Request.Query["page"], out var p) && p > 0 ? p : 1;
                      var pageSize = int.TryParse(HttpContext.Request.Query["pageSize"], out var ps) && ps > 0 ? Math.Min(ps, 100) : 10;

                      // Any query parameter named after a property is a filter
                      var filters = new Dictionary<string, object>();
                      foreach (var (name, values) in HttpContext.Request.Query)
                      {
                          var value = values.ToString();
                          if (value.Length == 0 || !FilterParsers.TryGetValue(name, out var parse))
                          {
                              continue;
                          }

                          try
                          {
                              filters[name] = parse(value);
                          }
                          catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
                          {
                              ThrowError($"The value of the filter '{name}' is not valid.");
                          }
                      }

                      var sortBy = HttpContext.Request.Query["sortBy"].ToString();
                      var sortDescending = string.Equals(
                          HttpContext.Request.Query["sortDir"].ToString(), "desc", StringComparison.OrdinalIgnoreCase);

                      var ({{st.VarModels}}, totalCount) = await {{st.VarModelService}}.GetAllAsync(
                          page, pageSize, filters, sortBy, sortDescending);
                      var {{st.VarModelsResponse}} = {{st.VarModels}}.{{st.MethodToModelsResponse}}(page, pageSize, totalCount);
                      await Send.OkAsync({{st.VarModelsResponse}}, ct);
                  }
              }
              """;

        return CreateNinjadogContentFile(fileName, content);
    }

    private static string GenerateParser(string type)
    {
        var name = CSharp.TypeName(type);

        return name switch
        {
            "string" => "value",
            "bool" => "bool.Parse(value)",
            "Guid" => "Guid.Parse(value)",
            "int" or "long" => $"{name}.Parse(value, CultureInfo.InvariantCulture)",
            "float" or "double" or "decimal" => $"{name}.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)",
            "DateTime" or "DateTimeOffset" =>
                $"{name}.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)",
            "DateOnly" or "TimeOnly" => $"{name}.Parse(value, CultureInfo.InvariantCulture)",

            // An enum is given by name or by number.
            _ => $"(int)Enum.Parse<{name}>(value, ignoreCase: true)"
        };
    }
}
