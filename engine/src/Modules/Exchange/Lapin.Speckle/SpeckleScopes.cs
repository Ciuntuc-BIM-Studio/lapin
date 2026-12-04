namespace Lapin.Speckle;

/// <summary>
/// The token scopes Lapin's calls need, in both of Speckle's namings (decision 1105). Speckle 2026.12 (app.speckle.systems)
/// names granular scopes (<c>user.profile.read</c>, <c>project.core.read</c>, …) and no longer has the older ones
/// (<c>profile:read</c>, <c>streams:read</c>, <c>streams:write</c>), which self-hosted 2.x servers still use. The older needs
/// are read from the server's open source (its GraphQL schema's <c>@hasScope</c> and the REST object routes: activeUser
/// <c>profile:read</c>, the e-mail <c>profile:email</c> or left out, projects, models, versions, the object download and
/// markReceived <c>streams:read</c>, the object upload and versionMutations.create <c>streams:write</c>). The granular ones'
/// checks are not in Speckle's public source: they are matched by the server's own descriptions (<c>serverInfo.scopes</c>).
/// </summary>
public static class SpeckleScopes
{
    /// <summary>What Lapin does with the token: each needs its own scopes and those of the actions before it.</summary>
    public enum Action { SignIn, Read, Send }

    /// <summary>A scope: its name, and the server's own words for it (the token page shows those).</summary>
    public sealed record Scope(string Name, string Description);

    /// <summary>Speckle 2026.12's granular scopes, per action (each action's own; <see cref="Needed"/> adds those before it).</summary>
    public static readonly IReadOnlyDictionary<Action, Scope[]> Granular = new Dictionary<Action, Scope[]>
    {
        // activeUser { id name }; the e-mail (user.email.read) is asked apart and left out when refused.
        [Action.SignIn] = [new("user.profile.read", "Read your profile")],
        // the projects, their models and versions, a version's objects downloaded.
        [Action.Read] =
        [
            new("project.core.read", "Read your projects, and the models, versions and objects inside them"),
            new("project.version.read", "Read versions in your projects' models"),
        ],
        // a model made, the objects uploaded, a version made (which the server now makes through a model ingestion).
        [Action.Send] =
        [
            new("project.core.write", "Create and edit your projects, and the models, versions and objects inside them"),
            new("project.model.write", "Create and edit models in your projects"),
            new("project.version.write", "Create and edit versions in your projects' models"),
            new("project.modelIngestion.write", "Create and edit model data ingestion in your projects"),
        ],
    };

    /// <summary>The older servers' scopes, per action.</summary>
    public static readonly IReadOnlyDictionary<Action, Scope[]> Legacy = new Dictionary<Action, Scope[]>
    {
        [Action.SignIn] = [new("profile:read", "profile:read")],
        [Action.Read] = [new("streams:read", "streams:read")],
        [Action.Send] = [new("streams:write", "streams:write")],
    };

    /// <summary>The optional scope for the e-mail shown beside the name (granular, older).</summary>
    public static readonly (string Granular, string Legacy) Email = ("user.email.read", "profile:email");

    /// <summary>Every scope <paramref name="action"/> needs in <paramref name="naming"/>: its own and those of the actions before it.</summary>
    public static IEnumerable<Scope> Needed(Action action, IReadOnlyDictionary<Action, Scope[]> naming) =>
        Enum.GetValues<Action>().Where(a => a <= action).SelectMany(a => naming[a]);

    /// <summary>
    /// What to tick on the token page for <paramref name="action"/> (a refusal on sign-in names everything Lapin does, so one
    /// new token is enough), named as the server lists its scopes (<paramref name="listed"/>: name → description; null when the
    /// server did not say, and then both namings are given).
    /// </summary>
    public static string Hint(Action action, IReadOnlyDictionary<string, string>? listed)
    {
        var upTo = action == Action.SignIn ? Action.Send : action;
        bool granular = listed?.ContainsKey("user.profile.read") == true || listed?.Keys.Any(k => k.StartsWith("project.", StringComparison.Ordinal)) == true;
        bool legacy = listed?.ContainsKey("profile:read") == true || listed?.ContainsKey("streams:read") == true;
        if (granular && !legacy)
            return $"The token needs, on Speckle's Access tokens page: {Words(Needed(upTo, Granular), listed)}; optional, for the e-mail: {Word(new(Email.Granular, "Read the email address you registered with"), listed)}.";
        if (legacy && !granular)
            return $"The token needs the scopes {string.Join(", ", Needed(upTo, Legacy).Select(s => s.Name))}; optional, for the e-mail: {Email.Legacy}.";
        return $"The token needs, on newer servers such as app.speckle.systems: {Words(Needed(upTo, Granular), listed)}; on older ones: {string.Join(", ", Needed(upTo, Legacy).Select(s => s.Name))}.";
    }

    static string Words(IEnumerable<Scope> scopes, IReadOnlyDictionary<string, string>? listed) => string.Join(", ", scopes.Select(s => Word(s, listed)));

    /// <summary>"Read your profile (user.profile.read)": the server's description when it gave one.</summary>
    static string Word(Scope s, IReadOnlyDictionary<string, string>? listed) =>
        $"{(listed != null && listed.TryGetValue(s.Name, out var d) && d.Length > 0 ? d : s.Description)} ({s.Name})";
}
