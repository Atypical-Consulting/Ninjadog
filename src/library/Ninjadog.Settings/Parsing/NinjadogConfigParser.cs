using System.Text.Json;
using Ninjadog.Settings.Config;

namespace Ninjadog.Settings.Parsing;

/// <summary>
/// Parses the "config" section of a ninjadog.json file into a <see cref="NinjadogLoadedConfiguration"/>.
/// </summary>
internal static class NinjadogConfigParser
{
    internal static NinjadogLoadedConfiguration Parse(JsonElement configElement)
    {
        var cors = ParseCors(configElement);
        var (softDelete, auditing, aot) = ParseFeatures(configElement);
        var databaseProvider = ParseDatabaseProvider(configElement);
        var versioning = ParseVersioning(configElement);
        var auth = ParseAuth(configElement);
        var rateLimit = ParseRateLimit(configElement);

        return new NinjadogLoadedConfiguration(
            Name: configElement.GetRequiredString("name"),
            Version: configElement.GetRequiredString("version"),
            Description: configElement.GetRequiredString("description"),
            RootNamespace: configElement.GetRequiredString("rootNamespace"),
            OutputPath: configElement.GetOptionalString("outputPath") ?? ".",
            SaveGeneratedFiles: configElement.GetOptionalBoolean("saveGeneratedFiles", defaultValue: true),
            Cors: cors,
            SoftDelete: softDelete,
            Auditing: auditing,
            DatabaseProvider: databaseProvider,
            Aot: aot,
            Auth: auth,
            RateLimit: rateLimit,
            Versioning: versioning);
    }

    private static NinjadogCorsConfiguration? ParseCors(JsonElement configElement)
    {
        return !configElement.TryGetOptionalObject("cors", out var corsElement)
            ? null
            : new NinjadogCorsConfiguration(
                corsElement.GetOptionalStringArray("origins") ?? [],
                corsElement.GetOptionalStringArray("methods"),
                corsElement.GetOptionalStringArray("headers"));
    }

    // The schema accepts each feature both under "features" and directly under "config".
    private static (bool SoftDelete, bool Auditing, bool Aot) ParseFeatures(JsonElement configElement)
    {
        _ = configElement.TryGetOptionalObject("features", out var featuresElement);
        return (IsEnabled("softDelete"), IsEnabled("auditing"), IsEnabled("aot"));

        bool IsEnabled(string feature)
            => featuresElement.GetOptionalBoolean(feature, configElement.GetOptionalBoolean(feature));
    }

    private static string ParseDatabaseProvider(JsonElement configElement)
    {
        _ = configElement.TryGetOptionalObject("database", out var databaseElement);
        return databaseElement.GetOptionalString("provider")
            ?? configElement.GetOptionalString("databaseProvider")
            ?? "sqlite";
    }

    private static NinjadogVersioningConfiguration? ParseVersioning(JsonElement configElement)
    {
        return !configElement.TryGetOptionalObject("versioning", out var versioningElement)
            ? null
            : new NinjadogVersioningConfiguration(
                Strategy: versioningElement.GetOptionalString("strategy") ?? NinjadogVersioningConfiguration.UrlPathStrategy,
                DefaultVersion: versioningElement.GetOptionalInt32("defaultVersion") ?? 1,
                Prefix: versioningElement.GetOptionalString("prefix") ?? "v",
                HeaderName: versioningElement.GetOptionalString("headerName") ?? "X-Api-Version");
    }

    private static NinjadogAuthConfiguration? ParseAuth(JsonElement configElement)
    {
        return !configElement.TryGetOptionalObject("auth", out var authElement)
            ? null
            : new NinjadogAuthConfiguration(
                Provider: authElement.GetOptionalString("provider") ?? "jwt",
                Issuer: authElement.GetOptionalString("issuer") ?? "https://localhost",
                Audience: authElement.GetOptionalString("audience") ?? "api",
                TokenExpirationMinutes: authElement.GetOptionalInt32("tokenExpirationMinutes") ?? 60,
                Roles: authElement.GetOptionalStringArray("roles"),
                GenerateLoginEndpoint: authElement.GetOptionalBoolean("generateLoginEndpoint", defaultValue: true),
                GenerateRegisterEndpoint: authElement.GetOptionalBoolean("generateRegisterEndpoint", defaultValue: true));
    }

    private static NinjadogRateLimitConfiguration? ParseRateLimit(JsonElement configElement)
    {
        return !configElement.TryGetOptionalObject("rateLimit", out var rateLimitElement)
            ? null
            : new NinjadogRateLimitConfiguration(
                PermitLimit: rateLimitElement.GetOptionalInt32("permitLimit") ?? 100,
                WindowSeconds: rateLimitElement.GetOptionalInt32("windowSeconds") ?? 60,
                SegmentsPerWindow: rateLimitElement.GetOptionalInt32("segmentsPerWindow") ?? 6);
    }
}
