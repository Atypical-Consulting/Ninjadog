namespace Ninjadog.Templates.CrudWebAPI.Template.Mapping;

/// <summary>
/// This template generates the DomainToApiContractMapper class.
/// </summary>
public sealed class DomainToApiContractMapperTemplate
    : MapperTemplateBase
{
    /// <inheritdoc />
    public override string Name => "DomainToApiContractMapper";

    /// <inheritdoc />
    protected override string GenerateUsings(string rootNamespace)
    {
        return $"""
                using {rootNamespace}.Contracts.Responses;
                using {rootNamespace}.Domain;
                """;
    }

    /// <inheritdoc />
    protected override string GenerateMethods(List<NinjadogEntityWithKey> entities)
    {
        var toModelsResponseMethods = string.Join("\n", entities.Select(GenerateToModelsResponseMethods));
        var toModelResponseMethods = string.Join("\n", entities.Select(GenerateToModelResponseMethods));

        return $"{toModelsResponseMethods}\n    {toModelResponseMethods}";
    }

    private static string GenerateToModelResponseMethods(NinjadogEntityWithKey entity)
    {
        var st = entity.StringTokens;
        var properties = PropertyMappingGenerator.Generate(entity, st.VarModel, 12);

        return $$"""

                     public static {{st.ClassModelResponse}} {{st.MethodToModelResponse}}(this {{st.Model}} {{st.VarModel}})
                     {
                         return new {{st.ClassModelResponse}}
                         {
                             {{properties}}
                         };
                     }
                 """;
    }

    private static string GenerateToModelsResponseMethods(NinjadogEntityWithKey entity)
    {
        var st = entity.StringTokens;
        var properties = PropertyMappingGenerator.Generate(entity, "x", 16);

        return $$"""

                     public static {{st.ClassGetAllModelsResponse}} {{st.MethodToModelsResponse}}(this IEnumerable<{{st.Model}}> {{st.VarModels}}, int page, int pageSize, int totalCount)
                     {
                         return new {{st.ClassGetAllModelsResponse}}
                         {
                             {{st.Models}} = {{st.VarModels}}.Select(x => new {{st.ClassModelResponse}}
                             {
                                 {{properties}}
                             }),
                             Page = page,
                             PageSize = pageSize,
                             TotalCount = totalCount
                         };
                     }
                 """;
    }
}
