namespace Ninjadog.Templates.CrudWebAPI.Template.Docker;

/// <summary>
/// This template generates a Dockerfile for the Web API project.
/// </summary>
public class DockerfileTemplate : NinjadogTemplate
{
    /// <inheritdoc />
    public override string Name => "Dockerfile";

    /// <inheritdoc />
    public override NinjadogContentFile GenerateOne(NinjadogSettings ninjadogSettings)
    {
        var projectName = $"{ninjadogSettings.Config.Name}.CrudWebAPI";

        // Native AOT compiles with clang, and its result needs no .NET runtime.
        var (toolchain, image, entryPoint) = ninjadogSettings.Config.Aot
            ? ("RUN apt-get update && apt-get install -y --no-install-recommends clang zlib1g-dev\n",
                "runtime-deps",
                CSharp.Json($"./{projectName}"))
            : (string.Empty, "aspnet", $"\"dotnet\", {CSharp.Json($"{projectName}.dll")}");

        var content =
            $$"""
              # Stage 1: Build
              FROM mcr.microsoft.com/dotnet/sdk:{{NinjadogTemplateManifest.DotNetVersion}} AS build
              {{toolchain}}WORKDIR /src

              COPY [{{CSharp.Json($"{projectName}.csproj")}}, "."]
              RUN dotnet restore

              COPY . .
              RUN dotnet publish -c Release -o /app/publish

              # Stage 2: Runtime
              FROM mcr.microsoft.com/dotnet/{{image}}:{{NinjadogTemplateManifest.DotNetVersion}} AS runtime
              WORKDIR /app

              ENV ASPNETCORE_HTTP_PORTS=8080
              EXPOSE 8080

              COPY --from=build /app/publish .

              ENTRYPOINT [{{entryPoint}}]
              """;

        return CreateNinjadogContentFile("Dockerfile", content, false);
    }
}
