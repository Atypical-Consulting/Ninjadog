using Ninjadog.Templates.CrudWebAPI.Setup;

namespace Ninjadog.Templates.CrudWebAPI.Template.IntegrationTests;

/// <summary>
/// This template generates the .csproj file for the integration test project.
/// </summary>
public sealed class IntegrationTestCsprojTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "IntegrationTestCsproj";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var projectName = ninjadogSettings.Config.Name;
        var fileName = $"{projectName}.IntegrationTests.csproj";

        var content =
            $$"""
              <Project Sdk="Microsoft.NET.Sdk">

                <PropertyGroup>
                  <TargetFramework>{{NinjadogTemplateManifest.TargetFramework}}</TargetFramework>
                  <RollForward>Major</RollForward>
                  <ImplicitUsings>enable</ImplicitUsings>
                  <Nullable>enable</Nullable>
                  <IsPackable>false</IsPackable>
                  <IsTestProject>true</IsTestProject>
                </PropertyGroup>

                <ItemGroup>
              {{NinjadogTemplateManifest.RenderPackageReferences(CrudTemplateManifest.TestNuGetPackages)}}
                </ItemGroup>

                <ItemGroup>
                  <ProjectReference Include="..\{{projectName}}.CrudWebAPI\{{projectName}}.CrudWebAPI.csproj" />
                </ItemGroup>

              </Project>
              """;

        return CreateNinjadogContentFile(fileName, content, useDefaultLayout: false);
    }
}
