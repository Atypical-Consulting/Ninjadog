using System.Text.Json.Serialization;

namespace Ninjadog.Settings.Entities;

/// <summary>
/// Who can use the endpoints of an entity. Each side is one of <see cref="Levels"/>.
/// </summary>
/// <param name="Read">Who can read the rows.</param>
/// <param name="Write">Who can create, change and delete them.</param>
public sealed record NinjadogEntityAccess(string Read = NinjadogEntityAccess.Owner, string Write = NinjadogEntityAccess.Owner)
{
    /// <summary>
    /// Anyone, without a token.
    /// </summary>
    public const string Public = "public";

    /// <summary>
    /// Any signed-in user, on every row.
    /// </summary>
    public const string Users = "users";

    /// <summary>
    /// A signed-in user, on the rows that they created. The default.
    /// </summary>
    public const string Owner = "owner";

    /// <summary>
    /// The Admin role, which can also do all that the others can.
    /// </summary>
    public const string Admin = "admin";

    /// <summary>
    /// The levels, from the widest to the narrowest.
    /// </summary>
    public static readonly IReadOnlyList<string> Levels = [Public, Users, Owner, Admin];

    /// <summary>
    /// Gets a value indicating whether nothing needs an account.
    /// </summary>
    [JsonIgnore]
    public bool IsPublic => (Read, Write) == (Public, Public);

    /// <summary>
    /// Gets a value indicating whether the rows remember who created them.
    /// </summary>
    [JsonIgnore]
    public bool HasOwner => Read == Owner || Write == Owner;
}
