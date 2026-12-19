using System.Text.Json;

namespace SCSKiller.Linux.Core.App;

public sealed record UpdateInfo(
    Version Version,
    string TagName,
    string ReleaseName,
    string ReleaseUrl,
    DateTimeOffset? PublishedAt);

/// <summary>Result of an update check. Update is non-null only when a newer
/// release exists; CheckSucceeded distinguishes 'no update' (true) from a
/// network/API failure (false, with Error).</summary>
public sealed record UpdateCheckResult(
    UpdateInfo? Update,
    bool CheckSucceeded,
    string? Error);

/// <summary>Checks the GitHub releases API for a newer SilkyShaders release.
/// Fail-silent: any network/parse error returns a failed result (no update shown).</summary>
public static class UpdateChecker
{
    public const string ReleasesApiUrl =
        "https://api.github.com/repos/Deuceter/SilkyShaders/releases/latest";

    public static async Task<UpdateInfo?> CheckForUpdateAsync(
        Version currentVersion,
        CancellationToken ct = default)
        => (await CheckForUpdateDetailedAsync(currentVersion, ct)).Update;

    public static async Task<UpdateCheckResult> CheckForUpdateDetailedAsync(
        Version currentVersion,
        CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"SilkyShaders/{currentVersion}");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            using var response = await http.GetAsync(ReleasesApiUrl, ct);
            if (!response.IsSuccessStatusCode)
                return new UpdateCheckResult(null, false, $"GitHub API returned {(int)response.StatusCode}");

            string json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("draft", out var draft) && draft.GetBoolean())
                return new UpdateCheckResult(null, true, null);
            if (root.TryGetProperty("prerelease", out var pre) && pre.GetBoolean())
                return new UpdateCheckResult(null, true, null);

            string? tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
            if (!TryParseVersion(tag, out var version))
                return new UpdateCheckResult(null, true, null);
            if (version <= currentVersion)
                return new UpdateCheckResult(null, true, null);

            string name = root.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
            string url = root.TryGetProperty("html_url", out var u) ? (u.GetString() ?? "") : "";
            DateTimeOffset? published = null;
            if (root.TryGetProperty("published_at", out var p) &&
                DateTimeOffset.TryParse(p.GetString(), out var dt))
                published = dt;

            return new UpdateCheckResult(
                new UpdateInfo(version, tag!, name, url, published),
                true, null);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(null, false, ex.Message);
        }
    }

    private static bool TryParseVersion(string? raw, out Version version)
    {
        version = new Version(0, 0);
        if (string.IsNullOrWhiteSpace(raw))
            return false;
        string v = raw.Trim().TrimStart('v', 'V');
        int dash = v.IndexOf('-');
        if (dash > 0) v = v[..dash];
        int plus = v.IndexOf('+');
        if (plus > 0) v = v[..plus];
        return Version.TryParse(v, out version!);
    }
}
