// recorded-row also hides for non-recordable APIs
// hide recorder button for non-DX12 APIs
// native Linux UI: api label + recorder N/A
// fossilize activity label for anti-cheat games
// anti-cheat card: hide recorded row, show warning
// Phase 2: recorder status
namespace SCSKiller.Linux.App;

public static class UiAssets
{
  public static string GetHtml()
  {
    var html = Html.Replace("{{VERSION}}", SCSKiller.Linux.Core.AppPaths.Version);
    html = html.Replace("{{HEADER_BACKGROUND}}", BuildHeaderBackgroundCss());
    return html.Replace("{{BOWTIE_IMAGE}}", BuildBowtieImage());
  }

  private static string BuildHeaderBackgroundCss()
  {
    const string imageName = "BlackSilkLight.png";
    var candidates = new System.Collections.Generic.List<string>();
    try { candidates.Add(System.IO.Path.Combine(System.AppContext.BaseDirectory, imageName)); } catch { }

    string cwd = "";
    try { cwd = System.IO.Directory.GetCurrentDirectory(); } catch { }
    if (!string.IsNullOrEmpty(cwd))
    {
      candidates.Add(System.IO.Path.Combine(cwd, imageName));
      try
      {
        var walkDir = new System.IO.DirectoryInfo(cwd);
        for (int i = 0; i < 8 && walkDir != null; i++)
        {
          candidates.Add(System.IO.Path.Combine(walkDir.FullName, imageName));
          candidates.Add(System.IO.Path.Combine(walkDir.FullName, "SCSKiller.Linux.App", imageName));
          candidates.Add(System.IO.Path.Combine(walkDir.FullName, "src", "SCSKiller.Linux.App", imageName));
          walkDir = walkDir.Parent;
        }
      }
      catch { }
    }

    var seen = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
    foreach (var imagePath in candidates)
    {
      if (!seen.Add(imagePath)) continue;
      try
      {
        if (!System.IO.File.Exists(imagePath)) continue;
        var info = new System.IO.FileInfo(imagePath);
        if (info.Length <= 0 || info.Length > 20_000_000) continue;
        byte[] bytes = System.IO.File.ReadAllBytes(imagePath);
        string b64 = System.Convert.ToBase64String(bytes);
        System.Console.Error.WriteLine($"[ui] HEADER BACKGROUND LOADED from {imagePath} ({bytes.Length} bytes)");
        return "linear-gradient(rgba(0, 0, 0, 0.52), rgba(0, 0, 0, 0.52)), url(\"data:image/png;base64," + b64 + "\")";
      }
      catch (System.Exception ex)
      {
        System.Console.Error.WriteLine($"[ui] header background read error {imagePath}: {ex.Message}");
      }
    }
    System.Console.Error.WriteLine("[ui] WARNING: BlackSilkLight.png not found; using dark fallback.");
    return "linear-gradient(135deg, #080a0d 0%, #171b20 50%, #080a0d 100%)";
  }


  private static string BuildBowtieImage()
  {
    const string imageName = "bowtie.png";
    var candidates = new System.Collections.Generic.List<string>();

    try
    {
      candidates.Add(System.IO.Path.Combine(
        System.AppContext.BaseDirectory, imageName));
    }
    catch { }

    string cwd = "";
    try { cwd = System.IO.Directory.GetCurrentDirectory(); } catch { }

    if (!string.IsNullOrEmpty(cwd))
    {
      candidates.Add(System.IO.Path.Combine(cwd, imageName));
      candidates.Add(System.IO.Path.Combine(cwd, "SilkyShaders.App", imageName));
      candidates.Add(System.IO.Path.Combine(cwd, "src", "SilkyShaders.App", imageName));

      try
      {
        var walkDir = new System.IO.DirectoryInfo(cwd);

        for (int i = 0; i < 8 && walkDir != null; i++)
        {
          candidates.Add(System.IO.Path.Combine(
            walkDir.FullName, imageName));
          candidates.Add(System.IO.Path.Combine(
            walkDir.FullName, "SilkyShaders.App", imageName));
          candidates.Add(System.IO.Path.Combine(
            walkDir.FullName, "src", "SilkyShaders.App", imageName));

          walkDir = walkDir.Parent;
        }
      }
      catch { }
    }

    var seen = new System.Collections.Generic.HashSet<string>(
      System.StringComparer.Ordinal);

    foreach (var imagePath in candidates)
    {
      if (!seen.Add(imagePath)) continue;

      try
      {
        if (!System.IO.File.Exists(imagePath)) continue;

        var info = new System.IO.FileInfo(imagePath);
        if (info.Length <= 0 || info.Length > 20_000_000) continue;

        byte[] bytes = System.IO.File.ReadAllBytes(imagePath);
        string b64 = System.Convert.ToBase64String(bytes);

        System.Console.Error.WriteLine(
          $"[ui] BOWTIE IMAGE LOADED from {imagePath} ({bytes.Length} bytes)");

        return "data:image/png;base64," + b64;
      }
      catch (System.Exception ex)
      {
        System.Console.Error.WriteLine(
          $"[ui] bowtie image read error {imagePath}: {ex.Message}");
      }
    }

    System.Console.Error.WriteLine(
      "[ui] WARNING: bowtie.png not found.");

    return "";
  }

  const string Html = """
  <!DOCTYPE html>
  <html lang="en">
  <head>
  <meta charset="UTF-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>SilkyShaders — shader stutter killer for Linux</title>
  <style>
  :root {
    color-scheme: dark;
    --bg: #0b0d12;
    --surface: #11151d;
    --card-bg: #151923;
    --card-border: #2b303d;
    --border: #2b303d;
    --text-main: #f2f2f7;
    --text-muted: #969baa;
    --accent: #b7a2e8;
    --accent-hover: #d0c0f5;
    --green: #238636;
    --green-glow: #2ea043;
    --orange: #d29922;
    --red: #f85149;
    --purple: #b7a2e8;
    --silk: #d9d2eb;
    --surface-raised: #1a1f2b;
  }
  * { box-sizing: border-box; margin: 0; padding: 0; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif; }
  body { background-color: var(--bg); color: var(--text-main); height: 100vh; display: flex; flex-direction: column; overflow: hidden; }

  /* Compact bowtie above the existing brand text */
  .brand-bowtie {
    display: block;
    width: 220px;
    max-width: 100%;
    height: 40px;
    object-fit: contain;
    object-position: left center;
    transform:  translate(45px, -5px) scale(1.45);
    transform-origin: left center;
    margin: 0 0 8px;
    opacity: 0.7;
  }

  .brand-bowtie[src=""] {
    display: none;
  }

  /* Top Header */
  header {
    position: relative;
    background: {{HEADER_BACKGROUND}};
    background-size: cover;
    background-position: center center;
    background-repeat: no-repeat;
    animation: none;
    border-bottom: 1px solid rgba(183, 162, 232, 0.22);
    padding: 18px 26px;
    min-height: 112px;
    background-color: #080a0f;
    box-shadow: 0 8px 28px rgba(0, 0, 0, 0.24);
    display: flex;
    align-items: center;
    justify-content: space-between;
    flex-wrap: wrap;
    gap: 10px;
    user-select: none;
    isolation: isolate;
    overflow: hidden;
  }
  header::before {
    content: "";
    position: absolute;
    inset: 0;
    z-index: -1;
    pointer-events: none;

    background:
    linear-gradient(
      108deg,
      transparent 0%,
      rgba(0, 0, 0, 0.12) 34%,
                    rgba(0, 0, 0, 0.48) 43%,
                    rgba(0, 0, 0, 0.72) 49%,
                    rgba(0, 0, 0, 0.48) 53%,
                    rgba(0, 0, 0, 0.18) 60%,
                    transparent 68%
    ),
    linear-gradient(
      90deg,
      rgba(8, 10, 14, 0.84),
                    rgba(12, 14, 18, 0.76),
                    rgba(8, 10, 14, 0.86)
    );

    background-size: 260% 100%, 100% 100%;
    background-position: 140% 0, center;

    animation: black-silk-drift 16s linear infinite;
  }

  @keyframes black-silk-drift {
    from {
      background-position: 140% 0, center;
    }
    to {
      background-position: -140% 0, center;
    }
  }

  @media (prefers-reduced-motion: reduce) {
    header::before {
      animation: none;
      background-position: center, center;
    }
  }
  header::after {
    content: "";
    position: absolute;
    left: 26px;
    right: 26px;
    bottom: 0;
    height: 1px;
    pointer-events: none;
    background: linear-gradient(90deg, transparent, rgba(183, 162, 232, 0.34) 28%, rgba(183, 162, 232, 0.48) 72%, transparent);
  }
  header > * { position: relative; z-index: 1; }
  .brand {
    display: flex;
    align-items: center;
    min-width: 250px;
    flex: 0 1 auto;
  }
  .brand-copy {
    display: flex;
    flex-direction: column;
    gap: 3px;
    position: relative;
    padding-left: 16px;
  }
  .brand-copy::before {
    content: "";
    position: absolute;
    left: 0;
    top: 2px;
    bottom: 2px;
    width: 3px;
    border-radius: 80% 20% 65% 35%;
    background: linear-gradient(180deg, #f1edf8 0%, #b7a2e8 58%, #7863ad 100%);
    box-shadow: 0 0 12px rgba(183, 162, 232, 0.28), 0 0 16px rgba(183, 162, 232, 0.10);
    transform: skewY(-9deg);
  }
  .brand-title {
    font-family: "Inter", "Manrope", "Cantarell", "Segoe UI", sans-serif;
    font-size: 25px;
    line-height: 1.05;
    font-weight: 850;
    letter-spacing: 2.8px;
    color: #eeeaf7;
    background: linear-gradient(100deg, #ffffff 0%, #e4deef 48%, #b8a5df 100%);
    -webkit-background-clip: text;
    background-clip: text;
    -webkit-text-fill-color: transparent;
    text-shadow: 0 2px 18px rgba(170, 145, 220, 0.16);
  }
  .brand-subtitle {
    font-family: "Inter", "Manrope", "Cantarell", "Segoe UI", sans-serif;
    font-size: 10.5px;
    color: #d6c9f1;
    font-weight: 750;
    text-transform: uppercase;
    letter-spacing: 2.05px;
    text-shadow: 0 2px 8px rgba(0, 0, 0, 0.95);
  }
  .brand-credit {
    font-size: 11px;
    color: rgba(238, 235, 246, 0.82);
    font-style: normal;
    letter-spacing: 0.2px;
    line-height: 1.4;
    margin-top: 2px;
    text-shadow: 0 2px 6px rgba(0, 0, 0, 0.95);
  }

  /* Centered header status stack: GPU identity above Mesa status */
  .header-status-stack {
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    gap: 6px;
    margin-left: auto;
    margin-right: auto;
    min-width: 0;
    flex-shrink: 0;
  }

  /* Driver Status Pill */
  .driver-pill {
    position: relative;
    left: auto;
    top: auto;
    transform: none;
    margin: 0;
    background: rgba(13, 16, 23, 0.78);
    border: 1px solid rgba(183, 162, 232, 0.24);
    box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.055), 0 5px 18px rgba(0, 0, 0, 0.2), 0 0 16px rgba(183, 162, 232, 0.045);
    border-radius: 20px;
    padding: 6px 16px;
    display: flex;
    align-items: center;
    gap: 12px;
    font-size: 12px;
  }
  .status-dot { width: 8px; height: 8px; border-radius: 50%; background-color: #3fb950; box-shadow: 0 0 8px #3fb950; }
  .driver-meta { color: #ffffff; text-shadow: 0 1px 3px rgba(0, 0, 0, 0.9); }
  .driver-meta strong { color: var(--text-main); }

  /* Silk Mesa status badge — transparent fill, static title, caps-list under */
  .silk-status-badge {
    display: flex;
    flex-direction: column;
    align-items: flex-start;
    gap: 3px;
    padding: 6px 11px;
    border-radius: 8px;
    background: rgba(10, 12, 18, 0.58);
    backdrop-filter: blur(5px);
    border: 1px solid rgba(183, 162, 232, 0.42);
    box-shadow: 0 0 10px rgba(140, 120, 200, 0.16), inset 0 1px 0 rgba(255,255,255,0.06);
    min-width: 130px;
    flex-shrink: 0;
    align-self: center;
  }
  .silk-badge-title {
    font-size: 10.5px;
    font-weight: 700;
    letter-spacing: 1.2px;
    color: #ffffff;
    text-shadow:
    0 0 5px rgba(180, 170, 220, 0.7),
    0 0 10px rgba(140, 120, 200, 0.4);
    line-height: 1;
  }
  .silk-badge-caps {
    display: flex;
    flex-direction: column;
    gap: 1px;
    width: 100%;
  }
  .silk-badge-cap {
    font-size: 9.5px;
    color: rgba(255, 255, 255, 0.94);
    font-variant-numeric: tabular-nums;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
    letter-spacing: 0.2px;
    line-height: 1.3;
    white-space: nowrap;
  }

  /* Action Buttons */
  /* Header actions pinned to the rightmost edge, always on one line */
  .header-actions {
    display: flex;
    gap: 8px;
    flex-wrap: nowrap;
    align-items: center;
    margin-left: 0;
    flex-shrink: 0;
  }
  button {
    cursor: pointer;
    border-radius: 8px;
    padding: 8px 14px;
    font-size: 13px;
    font-weight: 600;
    border: 1px solid transparent;
    transition: all 0.15s ease;
    display: inline-flex;
    align-items: center;
    gap: 6px;
  }
  .btn-primary { background-color: var(--green); color: #fff; border-color: rgba(240, 246, 252, 0.1); }
  .btn-primary:hover { background-color: var(--green-glow); box-shadow: 0 0 10px rgba(46, 160, 67, 0.4); }
  .btn-secondary { background: linear-gradient(180deg, #222735 0%, #191e29 100%); color: var(--text-main); border-color: #343a49; box-shadow: inset 0 1px 0 rgba(255,255,255,0.035); }
  .btn-secondary:hover { background: #292f3d; border-color: rgba(183, 162, 232, 0.5); }
  .btn-support { background: rgba(183, 162, 232, 0.12); color: #e0d3fa; border-color: rgba(183, 162, 232, 0.38); }
  .btn-support:hover { background: rgba(183, 162, 232, 0.22); border-color: #c8b5f0; box-shadow: 0 0 14px rgba(183, 162, 232, 0.18); }
  .btn-danger { background-color: rgba(248, 81, 73, 0.15); color: #f85149; border-color: rgba(248, 81, 73, 0.4); }
  .btn-danger:hover { background-color: #f85149; color: #fff; }

  /* Main Container */
  main {
    flex: 1;
    min-height: 0;
    padding: 14px 26px 16px;
    display: flex;
    flex-direction: column;
    overflow: hidden;
  }
  .section-title {
    flex-shrink: 0;
    font-size: 14px;
    font-weight: 600;
    color: var(--text-muted);
    text-transform: uppercase;
    letter-spacing: 1px;
    margin-bottom: 10px;
    padding: 0 1px 2px;
    display: flex;
    justify-content: space-between;
    align-items: center;
    flex-wrap: wrap;
    gap: 8px;
  }
  /* Grouped bulk actions moved into the section-title row */
  /* Right-side tagline in the section title. Italic Cantarell for
   *       narrative elegance; section-title's uppercase is overridden
   *       to preserve sentence case. */
  .section-stats {
    font-size: 12px;
    font-weight: 500;
    color: var(--text-muted);
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    opacity: 1;
    padding: 5px 10px;
    border: 1px solid rgba(183, 162, 232, 0.2);
    border-radius: 7px;
    background: rgba(183, 162, 232, 0.07);
    color: #cfc5e4;
  }
  .section-tagline {
    font-family: "Cantarell", "Noto Sans", "Liberation Sans", ui-sans-serif, system-ui, sans-serif;
    font-size: 14px;
    font-weight: 400;
    font-style: italic;
    letter-spacing: 0.25px;
    text-transform: none;
    color: #b7adca;
  }
  .section-actions {
    display: flex;
    gap: 8px;
    align-items: center;
    flex-wrap: wrap;
    margin-left: 13px;
  }
  /* Reset the section-title's uppercase + letter-spacing on the buttons,
   *       and size them to fit the row rather than the header */
  .section-title .btn-primary,
  .section-title .btn-danger {
    text-transform: none;
    letter-spacing: 0;
    padding: 6px 12px;
    font-size: 12px;
    font-weight: 600;
  }

  /* Launcher & Library Filter Bar */
  .filter-bar {
    flex-shrink: 0;
    display: flex;
    align-items: center;
    justify-content: space-between;
    flex-wrap: wrap;
    gap: 10px;
    margin-bottom: 12px;
    padding: 8px 11px;
    background: linear-gradient(180deg, #171c27 0%, #121720 100%);
    border: 1px solid #2c3240;
    border-radius: 12px;
    box-shadow: 0 8px 22px rgba(0, 0, 0, 0.14), inset 0 1px 0 rgba(255,255,255,0.025);
  }
  .filter-pills {
    display: flex;
    align-items: center;
    flex-wrap: wrap;
    gap: 6px;
  }
  .filter-divider {
    width: 1px;
    height: 22px;
    background-color: var(--card-border);
    margin: 0 4px;
  }
  .filter-pill {
    background-color: #10141d;
    color: #a5a9b7;
    border: 1px solid #303646;
    border-radius: 18px;
    padding: 5px 12px;
    font-size: 12px;
    font-weight: 600;
    cursor: pointer;
    display: inline-flex;
    align-items: center;
    gap: 6px;
    transition: all 0.15s ease;
  }
  .filter-pill:hover {
    color: var(--text-main);
    border-color: #484f58;
    background-color: #21262d;
  }
  .filter-pill.active-all {
    background-color: rgba(183, 162, 232, 0.15);
    color: #d6c6f5;
    border-color: rgba(183, 162, 232, 0.55);
    box-shadow: inset 0 0 12px rgba(183, 162, 232, 0.05);
  }
  .filter-pill.active-steam {
    background-color: #1b2838;
    color: #66c0f4;
    border-color: #66c0f4aa;
  }
  .filter-pill.active-heroic {
    background-color: #33152c;
    color: #f47bcf;
    border-color: #f47bcfaa;
  }
  .filter-pill.active-lutris {
    background-color: #38240f;
    color: #f5a623;
    border-color: #f5a623aa;
  }
  .filter-pill.active-needs {
    background-color: rgba(210, 153, 34, 0.18);
    color: #e3b341;
    border-color: rgba(210, 153, 34, 0.55);
  }
  .filter-count {
    font-size: 11px;
    padding: 1px 6px;
    border-radius: 10px;
    background-color: rgba(255, 255, 255, 0.08);
    color: inherit;
  }
  .search-box {
    position: relative;
    display: flex;
    align-items: center;
    min-width: 240px;
    flex: 1;
    max-width: 340px;
  }
  .search-icon {
    position: absolute;
    left: 10px;
    font-size: 12px;
    color: var(--text-muted);
    pointer-events: none;
  }
  .search-input {
    width: 100%;
    background-color: #0d1118;
    color: var(--text-main);
    border: 1px solid #303646;
    border-radius: 8px;
    padding: 6px 30px 6px 30px;
    font-size: 12.5px;
    outline: none;
    transition: border-color 0.15s ease;
  }
  .search-input::placeholder {
    color: var(--text-muted);
  }
  .search-input:focus {
    border-color: var(--accent);
    box-shadow: 0 0 0 3px rgba(183, 162, 232, 0.12);
  }
  .search-clear {
    display: none;
    position: absolute;
    right: 6px;
    background: transparent;
    border: none;
    color: var(--text-muted);
    padding: 2px 6px;
    font-size: 12px;
    border-radius: 4px;
  }
  .search-clear:hover {
    color: var(--text-main);
    background: #21262d;
  }
  /* Rescan button, repositioned into the filter bar so it sits next to
   *       the filter that most commonly precedes a scan (Needs Compile). */
  .filter-bar #btn-rescan {
    padding: 6px 14px;
    font-size: 12.5px;
    flex-shrink: 0;
    margin-left: 4px;
  }

  /* Cache activity overview */
  .cache-activity {
    flex-shrink: 0;
    display: grid;
    grid-template-columns: minmax(110px, 0.8fr) minmax(110px, 0.8fr) minmax(100px, 0.65fr) minmax(220px, 1.5fr);
    gap: 0;
    margin: 0 1px 10px;
    border: 1px solid rgba(183, 162, 232, 0.22);
    border-radius: 11px;
    overflow: hidden;
    background: linear-gradient(105deg, rgba(24, 21, 34, 0.94), rgba(17, 21, 29, 0.96) 52%, rgba(20, 23, 32, 0.96));
    box-shadow: 0 7px 20px rgba(0,0,0,0.13), inset 0 1px 0 rgba(255,255,255,0.025);
  }
  .activity-metric, .activity-latest {
    min-width: 0;
    padding: 8px 12px;
    display: flex;
    flex-direction: column;
    justify-content: center;
    gap: 3px;
  }
  .activity-metric + .activity-metric, .activity-latest {
    border-left: 1px solid rgba(255,255,255,0.055);
  }
  .activity-label {
    color: #929a9d;
    font-size: 9.5px;
    font-weight: 750;
    letter-spacing: 1.15px;
    text-transform: uppercase;
  }
  .activity-value {
    color: #edf4ef;
    font-size: 17px;
    line-height: 1.15;
    font-weight: 720;
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .activity-value.green { color: #c6b4f0; }
  .activity-latest-head {
    display: flex;
    align-items: center;
    gap: 7px;
    color: #aeb7b1;
    font-size: 10px;
    font-weight: 700;
    letter-spacing: 0.9px;
    text-transform: uppercase;
  }
  .activity-live-dot {
    width: 7px; height: 7px; flex: 0 0 7px; border-radius: 50%;
    background: #3fb950; box-shadow: 0 0 8px rgba(63,185,80,0.65);
  }
  .activity-live-dot.idle { background: #68736c; box-shadow: none; }
  .activity-latest-text {
    min-width: 0; color: #d7ded9; font-size: 11.5px; line-height: 1.35;
    white-space: nowrap; overflow: hidden; text-overflow: ellipsis;
  }

  /* Game Cards Grid */
  .game-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(min(100%, 400px), 1fr));
    gap: 12px;
    /* Extra right inset keeps the final card comfortably clear of the scrollbar. */
    padding: 2px 16px 12px 1px;
    scrollbar-width: auto;
    scrollbar-color: #75658f #11151d;
    scrollbar-gutter: stable;

    flex: 1;
    min-height: 0;
    overflow-y: auto;
    align-content: start;
    overscroll-behavior: contain;
  }
  .game-card {
    background: linear-gradient(155deg, #1a202c 0%, #141923 58%, #121720 100%);
    border: 1px solid #2b3240;
    border-radius: 13px;
    padding: 14px;
    box-shadow: 0 7px 20px rgba(0, 0, 0, 0.16), inset 0 1px 0 rgba(255,255,255,0.025);
    display: flex;
    flex-direction: column;
    gap: 8px;
    position: relative;
    isolation: isolate;
    transition: transform 0.18s ease, border-color 0.18s ease, box-shadow 0.18s ease, background 0.18s ease;
  }
  .game-card::before {
    content: "";
    position: absolute;
    top: 0;
    left: 18px;
    width: 62px;
    height: 2px;
    border-radius: 0 0 4px 4px;
    background: linear-gradient(90deg, #b7a2e8, rgba(183, 162, 232, 0));
    opacity: 0.28;
    transition: width 0.18s ease, opacity 0.18s ease;
    pointer-events: none;
  }
  .game-card:hover,
  .game-card:focus-within {
    border-color: rgba(183, 162, 232, 0.58);
    box-shadow: 0 12px 28px rgba(0, 0, 0, 0.28), 0 0 0 1px rgba(183, 162, 232, 0.08), 0 0 20px rgba(183, 162, 232, 0.07), inset 0 1px 0 rgba(255,255,255,0.045);
    transform: translateY(-2px);
  }
  .game-card:hover::before,
  .game-card:focus-within::before { width: 104px; opacity: 1; }
  .card-top {
    display: flex;
    justify-content: space-between;
    align-items: flex-start;
    gap: 10px;
    flex-wrap: wrap;
  }
  /* Heroic game artwork (48x48 thumbnail, left side of card) */
  .card-artwork {
    width: auto;
    height: auto;
    max-width: 167px;
    max-height: 167px;
    border-radius: 8px;
    object-fit: contain;
    flex-shrink: 0;
    background: #21262d;
    border: 1px solid var(--card-border);
    display: none;
  }
  .card-artwork.loaded {
    display: block;
  }
  .card-top-text {
    flex: 1;
    min-width: 0;
  }
  .game-title {
    font-size: 16px;
    font-weight: 720;
    line-height: 1.35;
    letter-spacing: 0.05px;
    color: #f4f2f8;
    overflow-wrap: anywhere;
    text-wrap: pretty;
  }
  .badges {
    display: flex;
    gap: 6px;
    flex-wrap: wrap;
    margin-top: 4px;
  }
  .badge {
    font-size: 11px;
    font-weight: 600;
    padding: 2px 8px;
    border-radius: 12px;
    text-transform: uppercase;
  }
  .badge-steam { background: #1b2838; color: #66c0f4; border: 1px solid #66c0f455; }
  .badge-heroic { background: #33152c; color: #f47bcf; border: 1px solid #f47bcf55; }
  .badge-lutris { background: #38240f; color: #f5a623; border: 1px solid #f5a62355; }
  .badge-engine { background: #21262d; color: var(--text-muted); border: 1px solid var(--card-border); }

  .status-compiled-inline {
    font-size: 11px;
    font-weight: 500;
    color: var(--text-muted);
    font-variant-numeric: tabular-nums;
    white-space: nowrap;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }

  .status-badge-group {
    display: flex;
    flex-direction: column;
    align-items: flex-end;
    gap: 5px;
    flex-shrink: 0;
  }
  .status-pill {
    font-size: 11px;
    font-weight: 700;
    padding: 4px 10px;
    border-radius: 7px;
    white-space: nowrap;
    letter-spacing: 0.15px;
  }
  .status-cached { background: rgba(35, 134, 54, 0.2); color: #65d879; border: 1px solid #3fb95077; box-shadow: inset 0 1px 0 rgba(255,255,255,0.035), 0 0 12px rgba(46,160,67,0.055); }
  .status-uncompiled { background: rgba(210, 153, 34, 0.2); color: #d29922; border: 1px solid #d2992255; }
  .status-compiling { background: rgba(88, 166, 255, 0.2); color: #58a6ff; border: 1px solid #58a6ff55; animation: pulse 1.5s infinite; }

  @keyframes pulse {
    0% { opacity: 0.7; }
    50% { opacity: 1; }
    100% { opacity: 0.7; }
  }

  .meta-row {
    display: grid;
    grid-template-columns: 130px 1fr;
    gap: 10px;
    align-items: center;
    font-size: 12px;
    color: var(--text-muted);
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }
  .meta-row strong {
    color: #d4d0df;
    text-align: right;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
    font-size: 11.5px;
    font-weight: 500;
  }
  .meta-row > .coverage-bar-track { justify-self: end; width: 25%; }
  .coverage-bar-track {
    width: 100%;
    height: 6px;
    background: #21262d;
    border-radius: 3px;
    overflow: hidden;
  }
  .coverage-bar-fill {
    height: 100%;
    border-radius: 3px;
    transition: width 0.3s ease;
  }
  /* Recorded Pipelines: value + pct + bar on one line. */
  .recorded-value-group {
    display: flex;
    align-items: center;
    justify-content: flex-end;
    gap: 10px;
    min-width: 0;
  }
  .recorded-value-group > strong {
    flex: 0 0 auto;
    text-align: right;
  }
  .coverage-bar-inline {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    flex: 0 1 auto;
    min-width: 0;
  }
  .coverage-bar-inline .coverage-pct {
    color: var(--text-main);
    font-weight: 500;
    font-size: 11px;
    white-space: nowrap;
    flex-shrink: 0;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }
  .coverage-bar-inline .coverage-bar-track {
    flex: 0 1 120px;
    min-width: 40px;
  }

  /* Progress Bar — black silk with aura shine */
  .progress-box {
    display: none;
    flex-direction: column;
    gap: 6px;
  }
  .progress-track {
    width: 100%;
    height: 8px;
    background: #21262d;
    border-radius: 4px;
  }
  .progress-fill {
    height: 100%;
    width: 0%;
    background:
    linear-gradient(90deg,
                    transparent 0%,
                    transparent 40%,
                    rgba(200, 190, 240, 0.55) 50%,
                    transparent 60%,
                    transparent 100%),
                    linear-gradient(90deg,
                                    #08080f 0%,
                                    #0f0f1e 15%,
                                    #171730 30%,
                                    #0f0f1e 45%,
                                    #171730 60%,
                                    #0f0f1e 75%,
                                    #08080f 90%,
                                    #08080f 100%);
                                    background-size: 200% 100%, 100% 100%;
                                    background-position: 100% 0, 0 0;
                                    border-radius: 4px;
                                    transition: width 0.15s ease;
                                    box-shadow:
                                    inset 0 1px 0 rgba(200, 190, 240, 0.22),
                                    inset 0 -1px 0 rgba(0, 0, 0, 0.6),
                                    0 0 5px rgba(140, 120, 200, 0.5),
                                    0 0 10px rgba(140, 120, 200, 0.25);
                                    animation: silk-sheen 4s linear infinite;
  }
  .progress-text {
    font-size: 11px;
    color: var(--text-muted);
    display: flex;
    justify-content: space-between;
    align-items: flex-start;
    gap: 10px;
    line-height: 1.4;
  }

  .progress-box.recording-active .progress-fill {
    width: 100%;
    background:
    linear-gradient(90deg,
                    transparent 0%,
                    transparent 40%,
                    rgba(180, 170, 220, 0.28) 50%,
                    transparent 60%,
                    transparent 100%),
                    linear-gradient(90deg,
                                    #050508 0%,
                                    #0a0a15 15%,
                                    #12122a 30%,
                                    #0a0a15 45%,
                                    #12122a 60%,
                                    #0a0a15 75%,
                                    #050508 90%,
                                    #050508 100%);
                                    background-size: 200% 100%, 100% 100%;
                                    background-position: 100% 0, 0 0;
                                    animation: silk-sheen 3.5s linear infinite, aura-pulse 3.5s ease-in-out infinite;
                                    box-shadow:
                                    inset 0 1px 0 rgba(180, 170, 220, 0.14),
                                    inset 0 -1px 0 rgba(0, 0, 0, 0.75),
                                    0 0 8px rgba(0, 0, 0, 0.85),
                                    0 0 18px rgba(0, 0, 0, 0.55);
  }
  .progress-box.recording-finished .progress-fill {
    width: 100%;
    background:
    linear-gradient(90deg,
                    transparent 0%,
                    transparent 40%,
                    rgba(200, 190, 240, 0.35) 50%,
                    transparent 60%,
                    transparent 100%),
                    linear-gradient(90deg,
                                    #08080f 0%,
                                    #0f0f1e 15%,
                                    #1a1a35 35%,
                                    #22224a 50%,
                                    #1a1a35 65%,
                                    #0f0f1e 85%,
                                    #08080f 100%);
                                    background-size: 200% 100%, 100% 100%;
                                    background-position: 100% 0, 0 0;
                                    animation: silk-sheen 6s linear infinite;
                                    box-shadow:
                                    inset 0 1px 0 rgba(200, 190, 240, 0.24),
                                    inset 0 -1px 0 rgba(0, 0, 0, 0.55),
                                    0 0 6px rgba(140, 120, 200, 0.5),
                                    0 0 14px rgba(140, 120, 200, 0.25);
  }
  @keyframes silk-sheen {
    from { background-position: 100% 0, 0 0; }
    to   { background-position: -100% 0, 0 0; }
  }
  @keyframes aura-pulse {
    0%, 100% { filter: brightness(1); }
    50%      { filter: brightness(1.04); }
  }
  /* Batch progress bar — matches the card progress fill's silk aesthetic */
  #batch-bar {
  background:
  linear-gradient(90deg,
                  transparent 0%,
                  transparent 40%,
                  rgba(200, 190, 240, 0.55) 50%,
                  transparent 60%,
                  transparent 100%),
                  linear-gradient(90deg,
                                  #08080f 0%,
                                  #0f0f1e 15%,
                                  #171730 30%,
                                  #0f0f1e 45%,
                                  #171730 60%,
                                  #0f0f1e 75%,
                                  #08080f 90%,
                                  #08080f 100%);
                                  background-size: 200% 100%, 100% 100%;
                                  background-position: 100% 0, 0 0;
                                  border-radius: 3px;
                                  animation: silk-sheen 4s linear infinite;
  }

  .card-actions {
    display: flex;
    justify-content: flex-end;
    flex-wrap: wrap;
    align-items: center;
    gap: 6px !important;
    margin-top: 4px;
  }

  /* Inline line under Check/Clear buttons: pipeline count and cache size.
   *       inline-flex shrinks to fit the buttons above rather than spanning the card. */
  .shaders-size-line {
    display: inline-flex;
    align-items: baseline;
    gap: 6px;
    margin-top: 8px;
    font-size: 12px;
    color: var(--text-muted);
    line-height: 1.3;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }
  .shaders-size-line strong {
    color: var(--text-muted);
    font-size: 11px;
    font-weight: 500;
    font-variant-numeric: tabular-nums;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }
  /* Compact buttons inside the actions row so all 6 fit on one line.
   *       Tooltips on each button preserve full descriptions. */
  .card-actions .btn-secondary,
  .card-actions .btn-danger {
    padding: 5px 10px !important;
    font-size: 11.5px !important;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }
  .card-actions .compile-controls {
    padding: 2px;
    gap: 3px;
  }
  .card-actions .compile-controls .compile-btn {
    padding: 5px 10px;
    font-size: 12px;
  }
  .card-actions .compile-controls .bake-toggle {
    padding: 4px 8px;
    font-size: 11px;
  }
  .card-actions .compile-controls .bake-clear-override {
    margin-left: 1px;
    margin-right: 2px;
    width: 18px;
    height: 18px;
    font-size: 11px;
  }

  /* Loading Spinner */
  .spinner {
    display: inline-block;
    width: 20px;
    height: 20px;
    border: 3px solid rgba(255,255,255,.2);
    border-radius: 50%;
    border-top-color: #58a6ff;
    animation: spin 1s ease-in-out infinite;
  }
  @keyframes spin {
    to { transform: rotate(360deg); }
  }

  /* Diagnostics Modal */
  .modal-backdrop {
    display: none;
    position: fixed;
    inset: 0;
    background: rgba(1, 4, 9, 0.78);
    z-index: 1000;
    align-items: center;
    justify-content: center;
    padding: 24px;
  }
  .modal-box {
    background: var(--card-bg);
    border: 1px solid var(--card-border);
    border-radius: 12px;
    width: 100%;
    max-width: 920px;
    max-height: 85vh;
    display: flex;
    flex-direction: column;
    overflow: hidden;
    box-shadow: 0 16px 48px rgba(0,0,0,0.6);
  }
  .modal-header {
    padding: 16px 20px;
    border-bottom: 1px solid var(--card-border);
    display: flex;
    justify-content: space-between;
    align-items: center;
  }
  .modal-header h2 { font-size: 16px; font-weight: 700; }
  .modal-body {
    padding: 20px;
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    gap: 18px;
    font-size: 13px;
  }
  .diag-source-block {
    border: 1px solid var(--card-border);
    border-radius: 8px;
    padding: 14px;
    background: #0d1117;
    display: flex;
    flex-direction: column;
    gap: 10px;
  }
  .diag-source-title {
    font-size: 14px;
    font-weight: 700;
    color: var(--accent);
    text-transform: uppercase;
    letter-spacing: 0.6px;
  }
  .diag-list {
    display: flex;
    flex-direction: column;
    gap: 6px;
    padding-left: 8px;
  }
  .diag-item {
    font-size: 12px;
    line-height: 1.45;
    color: var(--text-muted);
    word-break: break-all;
  }
  .diag-item strong { color: var(--text-main); }
  .tag-found { color: #3fb950; font-weight: 700; }
  .tag-missing { color: #8b949e; }
  .tag-skipped { color: #d29922; font-weight: 600; }
  .status-stale {
    background: rgba(210, 153, 34, 0.16);
    color: #e3b341;
    border: 1px solid rgba(210, 153, 34, 0.45);
  }
  .setting-row {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 18px;
    background: rgba(255, 255, 255, 0.02);
    border: 1px solid var(--border);
    border-radius: 10px;
    padding: 14px 16px;
  }
  .setting-info h3 {
    margin: 0 0 4px 0;
    font-size: 14px;
    color: var(--text-main);
  }
  .setting-info p {
    margin: 0;
    font-size: 12px;
    color: var(--text-muted);
    line-height: 1.45;
  }
  .setting-control {
    display: flex;
    align-items: center;
    justify-content: flex-end;
    flex: 0 0 90px;
    width: 90px;
    max-width: 90px;
    margin-left: 12px;
  }
  .capability-status {
    display: block;
    width: 100%;
    margin: 0 !important;
    font-size: 11px !important;
    font-weight: 400;
    line-height: 1.4 !important;
    text-align: left;
    overflow-wrap: anywhere;
  }
  .capability-status { color: var(--text-muted); }
  .capability-badge {
    display: inline-block;
    padding: 2px 7px;
    margin-left: 7px;
    border-radius: 5px;
    border: 1px solid transparent;
    font-size: 10px;
    font-weight: 700;
    letter-spacing: 0.25px;
    line-height: 1.4;
    vertical-align: 1px;
    white-space: nowrap;
  }
  .capability-badge[data-state="available"] {
    color: #3fb950;
    background: rgba(63, 185, 80, 0.12);
    border-color: rgba(63, 185, 80, 0.3);
  }
  .capability-badge[data-state="unsupported"] {
    color: #f85149;
    background: rgba(248, 81, 73, 0.12);
    border-color: rgba(248, 81, 73, 0.3);
  }
  .capability-badge[data-state="unknown"] {
    color: #9da7b3;
    background: rgba(157, 167, 179, 0.12);
    border-color: rgba(157, 167, 179, 0.25);
  }

  .toggle-switch {
    position: relative;
    display: inline-block;
    width: 46px;
    height: 24px;
    flex-shrink: 0;
  }
  .toggle-switch input {
    opacity: 0;
    width: 0;
    height: 0;
  }
  .toggle-slider {
    position: absolute;
    cursor: pointer;
    inset: 0;
    background-color: #30363d;
    border: 1px solid var(--border);
    transition: .2s;
    border-radius: 24px;
  }
  .toggle-slider:before {
    position: absolute;
    content: "";
    height: 18px;
    width: 18px;
    left: 2px;
    bottom: 2px;
    background-color: #c9d1d9;
    transition: .2s;
    border-radius: 50%;
  }
  .toggle-switch input:checked + .toggle-slider {
    background-color: rgba(183, 162, 232, 0.35);
    border-color: #b7a2e8;
  }
  .toggle-switch input:checked + .toggle-slider:before {
    transform: translateX(22px);
    background-color: #3fb950;
  }
  .setting-controls {
    display: flex;
    align-items: center;
    gap: 8px;
    flex-shrink: 0;
  }
  .cache-dropdown {
    position: relative;
    user-select: none;
  }
  .cache-dropdown-btn {
    min-width: 140px;
    height: 36px;
    justify-content: space-between;
    background: linear-gradient(180deg, #21262d 0%, #161b22 100%);
    color: var(--text-main);
    border: 1px solid var(--card-border);
    border-radius: 8px;
    padding: 0 12px;
    font-size: 13px;
    font-weight: 600;
    box-shadow: inset 0 1px 0 rgba(255, 255, 255, 0.04);
    transition: all 0.15s ease;
  }
  .cache-dropdown-btn:hover {
    background: linear-gradient(180deg, #292f38 0%, #1c2128 100%);
    border-color: #484f58;
  }
  .cache-dropdown.open .cache-dropdown-btn {
    background: #1c2128;
    border-color: var(--accent);
    box-shadow: 0 0 0 3px rgba(88, 166, 255, 0.16);
  }
  .cache-dropdown-label {
    display: inline-flex;
    align-items: center;
    gap: 7px;
    color: var(--text-main);
  }
  .cache-dropdown-dot {
    width: 7px;
    height: 7px;
    border-radius: 50%;
    background: linear-gradient(135deg, #a371f7, #58a6ff);
    box-shadow: 0 0 6px rgba(88, 166, 255, 0.55);
    flex-shrink: 0;
  }
  .cache-dropdown-chevron {
    display: inline-flex;
    align-items: center;
    color: var(--text-muted);
    transition: transform 0.18s ease, color 0.18s ease;
  }
  .cache-dropdown.open .cache-dropdown-chevron {
    transform: rotate(180deg);
    color: var(--accent);
  }
  .cache-dropdown-menu {
    display: none;
    position: absolute;
    bottom: calc(100% + 8px);
    right: 0;
    min-width: 196px;
    background: #161b22;
    border: 1px solid #3d444d;
    border-radius: 10px;
    padding: 6px;
    box-shadow: 0 14px 36px rgba(0, 0, 0, 0.68), 0 0 0 1px rgba(255, 255, 255, 0.03);
    z-index: 1050;
    flex-direction: column;
    gap: 2px;
  }
  .cache-dropdown.open .cache-dropdown-menu {
    display: flex;
  }
  .cache-dropdown-item {
    width: 100%;
    background: transparent;
    color: var(--text-main);
    border: 1px solid transparent;
    border-radius: 7px;
    padding: 7px 10px;
    font-size: 12.5px;
    font-weight: 600;
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 10px;
    text-align: left;
  }
  .cache-dropdown-item:hover {
    background: #21262d;
    color: #fff;
  }
  .cache-dropdown-item.active {
    background: rgba(88, 166, 255, 0.14);
    color: #79c0ff;
    border-color: rgba(88, 166, 255, 0.35);
  }
  .cache-dropdown-item-left {
    display: inline-flex;
    align-items: center;
    gap: 7px;
  }
  .cache-dropdown-tag {
    font-size: 10px;
    font-weight: 600;
    padding: 1px 6px;
    border-radius: 8px;
    background: rgba(255, 255, 255, 0.06);
    color: var(--text-muted);
  }
  .cache-dropdown-item.active .cache-dropdown-tag {
    background: rgba(88, 166, 255, 0.2);
    color: #79c0ff;
  }
  .cache-dropdown-check {
    opacity: 0;
    color: #79c0ff;
    font-size: 12px;
    font-weight: 700;
  }
  .cache-dropdown-item.active .cache-dropdown-check {
    opacity: 1;
  }
  .cache-dropdown-divider {
    height: 1px;
    background: var(--card-border);
    margin: 4px 2px;
  }
  .custom-cache-box {
    display: none;
    align-items: center;
    background: #0d1117;
    border: 1px solid var(--card-border);
    border-radius: 8px;
    padding: 0 10px 0 6px;
    height: 36px;
    transition: border-color 0.15s ease, box-shadow 0.15s ease;
  }
  .custom-cache-box:focus-within {
    border-color: var(--accent);
    box-shadow: 0 0 0 3px rgba(88, 166, 255, 0.16);
  }
  .setting-number {
    -webkit-appearance: none;
    appearance: none;
    background: transparent;
    color: var(--text-main);
    border: none;
    width: 54px;
    padding: 6px 6px;
    font-size: 13px;
    font-weight: 600;
    text-align: right;
    outline: none;
  }
  .setting-number::-webkit-inner-spin-button,
  .setting-number::-webkit-outer-spin-button {
    -webkit-appearance: none;
    margin: 0;
  }
  .custom-cache-unit {
    font-size: 11.5px;
    color: var(--text-muted);
    font-weight: 700;
    letter-spacing: 0.4px;
    user-select: none;
  }
  .crypto-list {
    display: flex;
    flex-direction: column;
    gap: 10px;
  }
  .crypto-card {
    background: #0d1117;
    border: 1px solid var(--card-border);
    border-radius: 8px;
    padding: 12px 14px;
    display: flex;
    flex-direction: column;
    gap: 8px;
  }
  .crypto-header {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 8px;
  }
  .crypto-coin {
    font-size: 13px;
    font-weight: 700;
    color: var(--text-main);
  }
  .crypto-net {
    font-size: 11px;
    font-weight: 600;
    padding: 2px 8px;
    border-radius: 10px;
    background: #21262d;
    color: var(--text-muted);
    border: 1px solid var(--card-border);
  }
  .crypto-net-warn {
    background: rgba(210, 153, 34, 0.18);
    color: #e3b341;
    border-color: rgba(210, 153, 34, 0.45);
  }
  .crypto-addr-row {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 10px;
  }
  .crypto-addr {
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
    font-size: 12px;
    color: #c9d1d9;
    background: rgba(255, 255, 255, 0.03);
    border: 1px solid rgba(48, 54, 61, 0.8);
    border-radius: 6px;
    padding: 6px 10px;
    flex: 1;
    word-break: break-all;
    user-select: all;
  }
  .btn-copy {
    padding: 6px 12px;
    font-size: 12px;
    flex-shrink: 0;
    min-width: 78px;
    justify-content: center;
  }
  /* Deep Bake toggle group — compact switch + label inside card-actions */
  .deep-bake-group {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    padding: 6px 10px;
    background-color: #21262d;
    border: 1px solid var(--card-border);
    border-radius: 6px;
    font-size: 12px;
    font-weight: 600;
    transition: all 0.15s ease;
    cursor: pointer;
    user-select: none;
  }
  .deep-bake-group:hover {
    background-color: #30363d;
    border-color: #484f58;
  }
  .deep-bake-group.checked {
    background-color: rgba(188, 140, 255, 0.12);
    border-color: rgba(188, 140, 255, 0.45);
  }
  .deep-bake-group .deep-bake-label {
    color: var(--text-muted);
    transition: color 0.15s ease;
    white-space: nowrap;
  }
  .deep-bake-group.checked .deep-bake-label {
    color: #d2a8ff;
  }
  .deep-bake-group .toggle-switch-sm {
    position: relative;
    display: inline-block;
    width: 32px;
    height: 18px;
    flex-shrink: 0;
  }
  .deep-bake-group .toggle-switch-sm input {
    opacity: 0;
    width: 0;
    height: 0;
  }
  .deep-bake-group .toggle-switch-sm .toggle-slider {
    position: absolute;
    cursor: pointer;
    inset: 0;
    background-color: #30363d;
    border: 1px solid var(--border);
    transition: .2s;
    border-radius: 18px;
  }
  .deep-bake-group .toggle-switch-sm .toggle-slider:before {
    position: absolute;
    content: "";
    height: 14px;
    width: 14px;
    left: 1px;
    top: 1px;
    background-color: #c9d1d9;
    transition: .2s;
    border-radius: 50%;
  }
  .deep-bake-group .toggle-switch-sm input:checked + .toggle-slider {
    background-color: rgba(188, 140, 255, 0.35);
    border-color: #bc8cff;
  }
  .deep-bake-group .toggle-switch-sm input:checked + .toggle-slider:before {
    transform: translateX(14px);
    background-color: #d2a8ff;
  }

  /* Unified compile controls: Deep Bake toggle + action button as one group */
  .compile-controls {
    display: inline-flex;
    align-items: center;
    gap: 4px;
    padding: 3px;
    border-radius: 10px;
    border: 1px solid var(--card-border);
    background: rgba(255,255,255,0.02);
    align-self: flex-start;
  }
  .compile-controls .bake-toggle {
    display: inline-flex;
    align-items: center;
    gap: 8px;
    padding: 5px 10px;
    border-radius: 7px;
    cursor: pointer;
    user-select: none;
    font-size: 12px;
    font-weight: 600;
    color: var(--text-muted);
    transition: all 0.15s ease;
    white-space: nowrap;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }
  .compile-controls .bake-toggle:hover {
    background: #21262d;
    color: var(--text-main);
  }
  .compile-controls .bake-toggle.is-on {
    color: #c6b4f0;
    background: rgba(183, 162, 232, 0.16);
  }
  .compile-controls .bake-toggle.is-on:hover {
    background: rgba(35, 134, 54, 0.28);
  }
  .compile-controls .bake-toggle .bake-checkbox {
    display: none;
  }
  .compile-controls .bake-toggle .bake-label-on { display: none; }
  .compile-controls .bake-toggle.is-on .bake-label-off { display: none; }
  .compile-controls .bake-toggle.is-on .bake-label-on { display: inline; }
  .compile-controls .bake-toggle .toggle-switch-sm {
    position: relative;
    display: inline-block;
    width: 32px;
    height: 18px;
    flex-shrink: 0;
    pointer-events: none;
  }
  .compile-controls .bake-toggle .toggle-slider {
    position: absolute;
    inset: 0;
    background-color: #30363d;
    border: 1px solid var(--border);
    transition: .2s;
    border-radius: 18px;
  }
  .compile-controls .bake-toggle .toggle-slider:before {
    position: absolute;
    content: "";
    height: 14px;
    width: 14px;
    left: 1px;
    top: 1px;
    background-color: #c9d1d9;
    transition: .2s;
    border-radius: 50%;
  }
  .compile-controls .bake-toggle.is-on .toggle-slider {
    background-color: rgba(63, 185, 80, 0.35);
    border-color: #3fb950;
  }
  .compile-controls .bake-toggle.is-on .toggle-slider:before {
    transform: translateX(14px);
    background-color: #3fb950;
  }
  /* Launch in progress — dim the toggle until the game starts */
  .compile-controls.launch-pending .bake-toggle {
    pointer-events: none;
    opacity: 0.5;
  }

  /* Badge replacing the toggle on D3D11-family games (visibility via container class) */
  .compile-controls .bake-toggle-na {
    display: none;
    cursor: default;
    padding: 5px 10px;
    border-radius: 7px;
    font-size: 12px;
    color: var(--text-muted);
  }
  .compile-controls.has-badge .bake-toggle { display: none; }
  .compile-controls.has-badge .bake-toggle-na {
    display: inline-flex;
    align-items: center;
    gap: 4px;
  }
  .compile-controls .compile-btn {
    border: none;
    border-radius: 7px;
    background: var(--green);
    color: #fff;
    padding: 6px 12px;
    font-size: 13px;
    font-weight: 600;
    cursor: pointer;
    transition: all 0.15s ease;
    white-space: nowrap;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }    .compile-controls .compile-btn:disabled {
    cursor: not-allowed;
    opacity: 0.55;
    filter: grayscale(0.4);
  }
  /* Deep toggle dimmed + non-interactive during an active compile */
  /* Small x next to the toggle when the game has an explicit Deep Bake override */
  .compile-controls .bake-clear-override {
    background: transparent;
    border: 1px solid var(--card-border);
    color: var(--text-muted);
    font-size: 13px;
    line-height: 1;
    width: 20px;
    height: 20px;
    border-radius: 4px;
    padding: 0;
    margin-left: 2px;
    margin-right: 4px;
    position: relative;
    cursor: pointer;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    transition: all 0.15s ease;
  }
  .compile-controls .bake-clear-override:hover {
    background: rgba(248, 81, 73, 0.18);
    border-color: rgba(248, 81, 73, 0.5);
    color: #f85149;
  }

  /* Record button pin (mirrors bake-clear-override for the recorder toggle) */
  .recorder-clear-override {
    background: transparent;
    border: 1px solid var(--card-border);
    color: var(--text-muted);
    font-size: 13px;
    line-height: 1;
    width: 20px;
    height: 20px;
    border-radius: 4px;
    padding: 0;
    margin-left: 2px;
    cursor: pointer;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    transition: all 0.15s ease;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }
  .recorder-clear-override:hover {
    background: rgba(248, 81, 73, 0.18);
    border-color: rgba(248, 81, 73, 0.5);
    color: #f85149;
  }
  .compile-controls .bake-toggle.is-disabled {
    pointer-events: none;
    opacity: 0.5;
  }
  /* Secondary and danger buttons dimmed when disabled (Record, Clear Cache) */
  .btn-secondary:disabled,
  .btn-danger:disabled {
    cursor: not-allowed;
    opacity: 0.5;
  }
  .compile-controls .compile-btn:hover:not(:disabled) {
    background: var(--green-glow);
    box-shadow: 0 0 10px rgba(183, 162, 232, 0.38);
  }
  .compile-controls .compile-btn.is-even-smoother {
    background: linear-gradient(135deg, #8957e5, #388bfd);
  }
  .compile-controls .compile-btn.is-even-smoother:hover:not(:disabled) {
    background: linear-gradient(135deg, #a371f7, #58a6ff);
    box-shadow: 0 0 12px rgba(188, 140, 255, 0.45);
  }

  .btn-copy.copied {
    background-color: rgba(183, 162, 232, 0.2);
    color: #c6b4f0;
    border-color: #b7a2e8;
  }
  .support-warning {
    background: rgba(210, 153, 34, 0.12);
    border: 1px solid rgba(210, 153, 34, 0.4);
    border-radius: 8px;
    padding: 10px 14px;
    font-size: 12px;
    color: #e3b341;
    line-height: 1.45;
  }
  .support-upstream {
    background: rgba(88, 166, 255, 0.08);
    border: 1px solid rgba(88, 166, 255, 0.3);
    border-radius: 8px;
    padding: 12px 14px;
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: 12px;
    flex-wrap: wrap;
  }
  /* Toast notifications - replaces blocking alert() calls */
  .toast {
    background: #21262d;
    border: 1px solid var(--card-border);
    border-left: 3px solid var(--accent);
    border-radius: 6px;
    padding: 10px 16px;
    font-size: 13px;
    color: var(--text-main);
    box-shadow: 0 8px 24px rgba(0,0,0,0.45);
    max-width: 380px;
    word-wrap: break-word;
    animation: toast-in 0.2s ease-out;
    pointer-events: auto;
  }
  .toast.toast-error {
    border-left-color: var(--red);
    color: #f85149;
  }
  .toast.toast-dismissing {
    opacity: 0;
    transform: translateY(12px);
    transition: all 0.2s ease-in;
  }
  @keyframes toast-in {
    from { opacity: 0; transform: translateY(12px); }
    to { opacity: 1; transform: translateY(0); }
  }
  /* Settings tabs (pill style, matches filter pills) */
  .settings-tabs {
    display: flex;
    gap: 6px;
    padding: 12px 20px;
    border-bottom: 1px solid var(--card-border);
    background: rgba(255, 255, 255, 0.02);
  }
  .settings-tab {
    background: #0d1117;
    color: var(--text-muted);
    border: 1px solid var(--card-border);
    border-radius: 8px;
    padding: 6px 16px;
    font-size: 12px;
    font-weight: 600;
    cursor: pointer;
    transition: all 0.15s ease;
  }
  .settings-tab:hover {
    color: var(--text-main);
    border-color: #484f58;
    background: #21262d;
  }
  .settings-tab.active {
    background: rgba(88, 166, 255, 0.16);
    color: #79c0ff;
    border-color: rgba(88, 166, 255, 0.55);
  }
  .tab-content {
    display: none;
  }
  .tab-content.active {
    display: flex;
    flex-direction: column;
    gap: 18px;
  }
  /* Settings tabs - scoped to #settings-modal so it can ONLY affect
   *       settings modal content, never any other modal or element */
  .settings-tabs {
    display: flex;
    gap: 6px;
    padding: 12px 20px;
    border-bottom: 1px solid var(--card-border);
    background: rgba(255, 255, 255, 0.02);
  }
  .settings-tab {
    background: #0d1117;
    color: var(--text-muted);
    border: 1px solid var(--card-border);
    border-radius: 8px;
    padding: 6px 16px;
    font-size: 12px;
    font-weight: 600;
    cursor: pointer;
    transition: all 0.15s ease;
  }
  .settings-tab:hover {
    color: var(--text-main);
    border-color: #484f58;
    background: #21262d;
  }
  .settings-tab.active {
    background: rgba(88, 166, 255, 0.16);
    color: #79c0ff;
    border-color: rgba(88, 166, 255, 0.55);
  }
  /* Scoped to #settings-modal > .modal-body > .tab-content only */
  #settings-modal .modal-body > .tab-content:not(.active) {
  display: none;
  }
  #settings-modal .modal-body > .tab-content.active {
  display: flex;
  flex-direction: column;
  gap: 18px;
  }
  /* Settings tabs - scoped to settings modal only */
  .settings-tabs {
    display: flex;
    gap: 6px;
    padding: 12px 20px;
    border-bottom: 1px solid var(--card-border);
    background: rgba(255, 255, 255, 0.02);
  }
  .settings-tab {
    background: #0d1117;
    color: var(--text-muted);
    border: 1px solid var(--card-border);
    border-radius: 8px;
    padding: 6px 16px;
    font-size: 12px;
    font-weight: 600;
    cursor: pointer;
    transition: all 0.15s ease;
  }
  .settings-tab:hover {
    color: var(--text-main);
    border-color: #484f58;
    background: #21262d;
  }
  .settings-tab.active {
    background: rgba(88, 166, 255, 0.16);
    color: #79c0ff;
    border-color: rgba(88, 166, 255, 0.55);
  }
  #settings-modal .modal-body > .tab-content:not(.active) {
  display: none;
  }
  #settings-modal .modal-body > .tab-content.active {
  display: flex;
  flex-direction: column;
  gap: 18px;
  }

  /* Premium scrollbars: wider library rail, inset thumb and restrained lavender glow. */
  .game-grid::-webkit-scrollbar {
    width: 15px;
  }
  .game-grid::-webkit-scrollbar-track {
    background: linear-gradient(180deg, #111720 0%, #0e141b 100%);
    border: 1px solid rgba(139, 158, 145, 0.10);
    border-radius: 10px;
    margin: 3px 0 8px;
  }
  .game-grid::-webkit-scrollbar-thumb {
    background: linear-gradient(180deg, #c8b8ed 0%, #8d79bb 48%, #66577f 100%);
    border: 3px solid #10151d;
    border-radius: 10px;
    box-shadow: inset 0 0 0 1px rgba(238, 232, 250, 0.16),
    0 0 7px rgba(183, 162, 232, 0.16);
    transition: background 180ms ease, box-shadow 180ms ease;
  }
  .game-grid::-webkit-scrollbar-thumb:hover {
    background: linear-gradient(180deg, #e0d5fa 0%, #b7a2e8 58%, #8d75c7 100%);
    box-shadow: inset 0 0 0 1px rgba(250, 247, 255, 0.30),
    0 0 12px rgba(183, 162, 232, 0.42);
  }
  .game-grid::-webkit-scrollbar-thumb:active {
    background: linear-gradient(180deg, #f0eaff 0%, #c6b4f0 100%);
    box-shadow: 0 0 15px rgba(183, 162, 232, 0.55);
  }

  /* Keep modal scrollbars compact; the library scrollbar gets the premium treatment. */
  .modal-body::-webkit-scrollbar {
    width: 10px;
  }
  .modal-body::-webkit-scrollbar-track {
    background: #10141c;
    border-radius: 8px;
  }
  .modal-body::-webkit-scrollbar-thumb {
    background: #494258;
    border: 2px solid #10141c;
    border-radius: 8px;
  }
  .modal-body::-webkit-scrollbar-thumb:hover {
    background: #6a5c80;
  }

  /* cache-activity-inline: label + value on one line */
  .cache-activity .activity-metric,
  .cache-activity .activity-latest {
    flex-direction: row;
    align-items: baseline;
    justify-content: space-between;
    gap: 8px;
  }
  .cache-activity .activity-label {
    flex-shrink: 0;
    white-space: nowrap;
  }
  .cache-activity .activity-value {
    font-size: 15px;
    text-align: right;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .cache-activity .activity-latest-head {
    flex-shrink: 0;
  }
  .cache-activity .activity-latest-text {
    flex: 1 1 auto;
    text-align: right;
    min-width: 0;
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }

  /* compact-top-row: Export/Check/Clear stay on one line */
  .card-actions.compact-top-row {
    flex-wrap: nowrap;
    gap: 4px;
  }
  .card-actions.compact-top-row .btn-secondary,
  .card-actions.compact-top-row .btn-danger {
    padding: 4px 8px;
    font-size: 11px;
    flex-shrink: 0;
    font-family: ui-monospace, SFMono-Regular, "SF Mono", Menlo, Consolas, monospace;
  }

  @media (max-width: 1100px) {
    header {
      gap: 12px 18px;
    }
    .header-status-stack {
      margin-left: auto;
      margin-right: auto;
    }
    .header-actions {
      margin-left: 0;
    }
    .section-tagline {
      display: none;
    }
  }
  @media (max-width: 760px) {
    header {
      padding: 16px 18px;
    }
    .brand {
      min-width: 0;
      flex: 1 1 100%;
    }
    .brand-title {
      font-size: 22px;
    }
    .driver-pill {
      margin-left: 0;
    }
    .header-actions {
      flex-wrap: wrap;
    }
    main {
      padding: 16px;
    }
    .section-title {
      align-items: flex-start;
    }
    .section-actions {
      margin-left: 0;
    }
    .filter-bar {
      align-items: stretch;
    }
    .search-box {
      min-width: 100%;
      max-width: none;
    }
    .cache-activity {
      grid-template-columns: repeat(3, minmax(0, 1fr));
    }
    .activity-latest {
      grid-column: 1 / -1;
      border-left: 0;
      border-top: 1px solid rgba(255,255,255,0.055);
    }
    .activity-metric { padding: 9px 10px; }
    .activity-value { font-size: 15px; }
    .game-grid {
      grid-template-columns: minmax(0, 1fr);
    }
  }
  </style>
  </head>
  <body>
  <div id="toast-container" style="position: fixed; bottom: 24px; right: 24px; z-index: 9999; display: flex; flex-direction: column; gap: 8px; pointer-events: none; max-width: 420px;"></div>

  <header>
  <div class="brand">
  <div class="brand-copy">
  <img class="brand-bowtie" src="{{BOWTIE_IMAGE}}" alt="">
  <h1 class="brand-title">SILKY SHADERS</h1>
  <div class="brand-subtitle">BUILT FOR AMD GAMERS ON LINUX</div>
  <div class="brand-credit">Unofficial Linux port of SCSKiller and Shaderless.</div>
  </div>
  </div>

  <div class="header-status-stack">
  <div class="driver-pill" id="update-pill" style="display: none; cursor: pointer; border-color: rgba(210, 153, 34, 0.6);" onclick="openUpdateRelease()" title="A newer SilkyShaders release is available">
  <div class="status-dot" style="background: #d29922; box-shadow: 0 0 8px #d29922;"></div>
  <div class="driver-meta" id="update-pill-text">Update available</div>
  </div>
  <div class="driver-pill" id="driver-pill">
  <div class="status-dot"></div>
  <div class="driver-meta">Scanning GPU & Driver...</div>
  </div>

  <div class="silk-status-badge" id="silk-status-badge">
  <div class="silk-badge-title" id="silk-badge-title">Detecting…</div>
  <div class="silk-badge-caps" id="silk-badge-caps"></div>
  </div>
  </div>

  <div class="header-actions">
  <button class="btn-secondary" id="btn-diagnose" onclick="openDiagnose()" title="Inspect all checked library paths, discovered games, and skipped manifests">🩺 Diagnose</button>
  <button class="btn-secondary" id="btn-settings" onclick="openSettings()" title="Configure automation options (all off by default)">⚙️ Settings</button>
  <button class="btn-support" id="btn-support" onclick="openSupport()" title="Support SilkyShaders">💜 Support</button>
  </div>
  </header>

  <div id="batch-progress" style="display: none; background: #0d1117; border-bottom: 1px solid var(--card-border); padding: 10px 24px;">
  <div style="display: flex; align-items: center; gap: 12px; font-size: 12px;">
  <div class="spinner" style="width: 14px; height: 14px; border-width: 2px;"></div>
  <span id="batch-label" style="color: var(--text-main); font-weight: 600; white-space: nowrap;">Compiling…</span>
  <span id="batch-detail" style="color: var(--text-muted); flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;">—</span>
  <div style="flex: 0 0 200px; height: 6px; background: #21262d; border-radius: 3px;">
  <div id="batch-bar" style="height: 100%; width: 0%; transition: width 0.3s ease;"></div>
  </div>
  <button id="btn-cancel-batch" class="btn-secondary" style="padding: 4px 10px; font-size: 11px; flex-shrink: 0;" onclick="cancelBatch()">Cancel</button>
  </div>
  </div>

  <main>
  <div class="section-title">
  <span id="library-count">Installed Games</span>
  <div class="section-actions">
  <button class="btn-secondary" onclick="openCommunityImport()" title="Import a shared .silkyshaders recording bundle (validated, SHA-512 verified, merged atomically)">📥 Import Recording</button>
  <button class="btn-primary" onclick="compileAll()" title="Prepare shader caches for every game that needs it — including games with newly recorded pipelines. Uses each game's Deep Bake setting.">⚡ Prepare all</button>
  <button class="btn-danger" id="btn-cancel-all" onclick="cancelAll()" title="Cancel every running compile, replay, and stale 'Playing' status. Safe: compiled shaders already on disk are kept.">⏹ Cancel</button>
  <button class="btn-danger" onclick="clearCache()" title="Purge ALL compiled shaders from GPU driver and Steam game caches">🗑️ Clear All Caches</button>
  </div>
  <span class="section-stats" id="section-stats"></span>
  <span class="section-tagline">Every shader pre-warmed. Every stutter pre-solved.</span>
  </div>

  <div class="filter-bar" id="filter-bar">
  <div class="filter-pills">
  <button class="filter-pill active-all" id="flt-all" onclick="setLauncherFilter('all')">
  <span>All</span><span class="filter-count" id="cnt-all">0</span>
  </button>
  <button class="filter-pill" id="flt-steam" onclick="setLauncherFilter('steam')">
  <span>Steam</span><span class="filter-count" id="cnt-steam">0</span>
  </button>
  <button class="filter-pill" id="flt-heroic" onclick="setLauncherFilter('heroic')">
  <span>Heroic</span><span class="filter-count" id="cnt-heroic">0</span>
  </button>
  <button class="filter-pill" id="flt-lutris" onclick="setLauncherFilter('lutris')">
  <span>Lutris</span><span class="filter-count" id="cnt-lutris">0</span>
  </button>
  <div class="filter-divider"></div>
  <button class="filter-pill" id="flt-needs" onclick="toggleNeedsCompileFilter()" title="Show only games that need pre-compilation, are stale, or have newly recorded pipelines">
  <span>⚡ Needs Compile</span><span class="filter-count" id="cnt-needs">0</span>
  </button>
  </div>

  <button class="btn-secondary" id="btn-rescan" onclick="scanGames()">🔄 Rescan</button>

  <div class="search-box">
  <span class="search-icon">🔍</span>
  <input type="text" class="search-input" id="search-input" placeholder="Search game, engine, or ID... (/)" oninput="onSearchInput(this.value)" />
  <button class="search-clear" id="btn-clear-search" onclick="clearSearch()" title="Clear search">✕</button>
  </div>
  </div>

  <section class="cache-activity" id="cache-activity" aria-label="Cache activity overview">
  <div class="activity-metric">
  <span class="activity-label">Games cached</span>
  <strong class="activity-value green" id="activity-cached-count">—</strong>
  </div>
  <div class="activity-metric">
  <span class="activity-label">Cache footprint</span>
  <strong class="activity-value" id="activity-cache-size">—</strong>
  </div>
  <div class="activity-metric">
  <span class="activity-label">Need attention</span>
  <strong class="activity-value" id="activity-needs-count">—</strong>
  </div>
  <div class="activity-latest">
  <div class="activity-latest-head"><span class="activity-live-dot idle" id="activity-live-dot"></span><span id="activity-live-label">Cache activity</span></div>
  <div class="activity-latest-text" id="activity-latest">Waiting for library scan…</div>
  </div>
  </section>

  <div class="game-grid" id="game-grid">
  <div style="color: var(--text-muted); padding: 40px; display: flex; align-items: center; gap: 12px;">
  <div class="spinner"></div>
  <span>Scanning game libraries (Steam, Heroic, Lutris)...</span>
  </div>
  </div>
  </main>

  <div class="modal-backdrop" id="diag-modal" onclick="if(event.target === this) closeDiagnose()">
  <div class="modal-box">
  <div class="modal-header">
  <h2>🩺 Library Discovery Diagnostics (Native, XDG & Flatpak)</h2>
  <div style="display: flex; gap: 8px;">
  <button class="btn-secondary" id="btn-copy-diag" style="padding: 4px 10px; font-size: 12px;" onclick="copyDiagnoseReport()">📋 Copy Report</button>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeDiagnose()">✕ Close</button>
  </div>
  </div>
  <div class="modal-body" id="diag-body">
  <div style="color: var(--text-muted); display: flex; align-items: center; gap: 10px;">
  <div class="spinner"></div>
  <span>Inspecting launcher directories and manifests...</span>
  </div>
  </div>
  </div>
  </div>

  <div class="modal-backdrop" id="settings-modal" onclick="if(event.target === this) closeSettings()">
  <div class="modal-box" style="max-width: 620px;">
  <div class="modal-header">
  <h2>⚙️ Settings ("Set and Forget")</h2>
  <div style="display: flex; align-items: center; gap: 12px; margin-left: auto;">
  <a href="#" onclick="checkForUpdatesNow(); return false;"
     style="font-size: 12px; color: var(--accent); text-decoration: underline; text-underline-offset: 3px; cursor: pointer;"
     title="Check GitHub for a newer SilkyShaders release">🔄 Check for updates</a>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeSettings()">✕ Close</button>
  </div>
  </div>
  <div class="settings-tabs">
  <button class="settings-tab active" data-tab="basic" onclick="switchSettingsTab('basic', true)">Basic</button>
  <button class="settings-tab" data-tab="advanced" onclick="switchSettingsTab('advanced', true)">Advanced</button>
  </div>
  <div class="modal-body">
  <div class="tab-content active" id="tab-basic">
  <div class="setting-row" style="display:block;">
  <div class="setting-info" style="margin-bottom:10px;">
  <h3>SilkyShaders GPU selection</h3>
  <p>Choose the GPU whose driver and shader caches SilkyShaders manages. This does not switch the GPU used to render games.</p>
  </div>
  <select id="sel-gpu" onchange="saveSettings()" style="width:100%; padding:10px; border:1px solid var(--border); border-radius:8px; background:var(--card-bg); color:var(--text);">
  <option value="">Detect preferred GPU automatically</option>
  </select>
  <p id="gpu-selection-error" style="display:none; color:var(--danger, #e07070); font-size:12px; margin:8px 0 0;"></p>
  </div>
  <div class="setting-row">
  <div class="setting-info">
  <h3>Record all games automatically <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: ON)</span></h3>
  <p>Automatically install the pipeline recorder on eligible games when scanning so you don't need to click Record on each one. Games with anti-cheat are always excluded, and you can still toggle Record per game.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-auto-record" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <!-- silky-patch: Enable logging (default ON) -->
  <div class="setting-row">
  <div class="setting-info">
  <h3>Enable logging <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: ON)</span></h3>
  <p>Write application diagnostics to silkshaders.log in the app folder. Critical errors are always reported.</p>
  <div style="margin-top: 6px;">
  <a href="#" onclick="openLogViewer(); return false;"
     style="font-size: 12px; color: var(--accent); text-decoration: underline; text-underline-offset: 3px; cursor: pointer;"
     title="View the application log (last 200 lines)">📄 View log</a>
  </div>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-enable-logging" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Automatically compile new pipelines after game exit <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span></h3>
  <p>When enabled, SilkyShaders checks for newly collected pipeline data after a game exits and compiles it once Steam has finished writing its archives.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-auto-compile" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Compile Vulkan pipelines after game exit <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span></h3>
  <p>When enabled, after a game exits SilkyShaders compiles only the game's validated Vulkan pipeline archives. It does not run when automatic compile already handles that exit, or when the game has no accepted archives.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-auto-replay-fossilize" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Default new games to Deep Bake <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: ON)</span></h3>
  <p>When ON, games you haven't toggled before start in 🔥 Deep mode. When OFF, they start in ⚡ Normal mode. Each card's toggle overrides this.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-global-deepbake-default" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Per-game Deep Bake overrides <span id="per-game-overrides-count" style="font-size: 12px; font-weight: 600; color: var(--text-muted); margin-left: 4px;">(none)</span></h3>
  <p>Games you've pinned to an explicit mode via the × button on their card. Reset clears all pins — every game will follow the global default above.</p>
  </div>
  <button class="btn-secondary" id="btn-reset-deep-overrides" style="padding: 6px 14px; font-size: 12px;" onclick="resetDeepOverrides()" disabled>Reset All</button>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Max shader cache size <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: 10 GB)</span></h3>
  <p>Raises the GPU driver shader cache cap (NVIDIA &amp; AMD Mesa) so large UE5 games never evict older shaders. On NVIDIA, SilkyShaders also splits caches into &lt;1.85 GB lock-free multi-part files automatically so caches never truncate at 2 GB.</p>
  </div>
  <div class="setting-controls">
  <div class="cache-dropdown" id="cache-dropdown" data-value="10">
  <button type="button" class="cache-dropdown-btn" id="btn-max-cache" onclick="toggleMaxCacheDropdown(event)" aria-haspopup="listbox" aria-expanded="false">
  <span class="cache-dropdown-label">
  <span class="cache-dropdown-dot"></span>
  <span id="lbl-max-cache">10 GB</span>
  </span>
  <span class="cache-dropdown-chevron">
  <svg width="12" height="12" viewBox="0 0 12 12" fill="none"><path d="M2.5 4.5L6 8L9.5 4.5" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"/></svg>
  </span>
  </button>
  <div class="cache-dropdown-menu" id="menu-max-cache" role="listbox">
  <button type="button" class="cache-dropdown-item active" data-val="10" onclick="selectMaxCacheOption('10')">
  <span class="cache-dropdown-item-left"><span>10 GB</span><span class="cache-dropdown-tag">Default</span></span>
  <span class="cache-dropdown-check">✓</span>
  </button>
  <button type="button" class="cache-dropdown-item" data-val="25" onclick="selectMaxCacheOption('25')">
  <span class="cache-dropdown-item-left"><span>25 GB</span></span>
  <span class="cache-dropdown-check">✓</span>
  </button>
  <button type="button" class="cache-dropdown-item" data-val="50" onclick="selectMaxCacheOption('50')">
  <span class="cache-dropdown-item-left"><span>50 GB</span></span>
  <span class="cache-dropdown-check">✓</span>
  </button>
  <button type="button" class="cache-dropdown-item" data-val="100" onclick="selectMaxCacheOption('100')">
  <span class="cache-dropdown-item-left"><span>100 GB</span></span>
  <span class="cache-dropdown-check">✓</span>
  </button>
  <div class="cache-dropdown-divider"></div>
  <button type="button" class="cache-dropdown-item" data-val="custom" onclick="selectMaxCacheOption('custom')">
  <span class="cache-dropdown-item-left"><span>Custom...</span><span class="cache-dropdown-tag">5–500 GB</span></span>
  <span class="cache-dropdown-check">✓</span>
  </button>
  </div>
  </div>
  <div id="custom-max-cache-wrap" class="custom-cache-box">
  <input type="text" inputmode="numeric" id="inp-max-cache-custom" class="setting-number" maxlength="3" value="10" onchange="onMaxCacheCustomChange()" onkeydown="if(event.key === 'Enter') { event.preventDefault(); this.blur(); }">
  <span class="custom-cache-unit">GB</span>
  </div>
  </div>
  </div>
  </div>
  <div class="tab-content" id="tab-advanced">
  <div style="border-top: 1px solid var(--border); padding-top: 12px; margin-top: 10px;">
  <div style="display:flex;justify-content:space-between;align-items:center;">
  <h3 style="margin: 0 0 6px;">RADV / VKD3D-Proton optimizations</h3>
  <button class="btn-secondary" style="padding:4px 10px;font-size:11px;" onclick="recheckVkd3dCapabilities()" title="Re-scan VKD3D-Proton and Vulkan driver for feature support">🔄 Re-check capabilities</button>
  </div>
  <p style="font-size: 12px; color: var(--text-muted); margin: 0 0 10px;">
  Optional graphics-driver and Direct3D 12 runtime optimizations.
  </p>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>WMMA RDNA3 workaround <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: ON)</span><span class="capability-badge" id="badge-status-wmma-rdna3" data-state="unknown">Unknown</span></h3>
  <p>Applies the RDNA3 WMMA workaround in DXIL-to-SPIR-V shader translation. This is a compatibility workaround for RDNA3, not a general performance setting.</p>
  <p class="capability-status" id="status-wmma-rdna3" data-state="unknown">Unknown — checking selected GPU</p>
  </div>
  <div class="setting-control"><label class="toggle-switch">
  <input type="checkbox" id="chk-wmma-rdna3" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label></div>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Mesa shader cache statistics <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span><span class="capability-badge" id="badge-status-mesa-cache-stats" data-state="unknown">Unknown</span></h3>
  <p>Prints Mesa shader-cache statistics, helping inspect cache activity and hit/miss behaviour. This is diagnostic output and does not directly improve rendering performance.</p>
  <p class="capability-status" id="status-mesa-cache-stats" data-state="unknown">Unknown — checking selected GPU</p>
  </div>
  <div class="setting-control"><label class="toggle-switch">
  <input type="checkbox" id="chk-mesa-cache-stats" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label></div>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>RADV NIR cache <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span><span class="capability-badge" id="badge-status-radv-nir-cache" data-state="unknown">Unknown</span></h3>
  <p>Caches per-stage NIR representations for graphics pipelines, potentially reducing repeated shader compilation work and pipeline creation overhead.</p>
  <p class="capability-status" id="status-radv-nir-cache" data-state="unknown">Unknown — checking selected GPU</p>
  </div>
  <div class="setting-control"><label class="toggle-switch">
  <input type="checkbox" id="chk-radv-nir-cache" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label></div>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>RADV DMA shaders <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span><span class="capability-badge" id="badge-status-radv-dma-shaders" data-state="unknown">Unknown</span></h3>
  <p>Uploads shaders to invisible VRAM. Potentially useful on systems without Resizable BAR (ReBAR), where the CPU cannot directly access the full VRAM aperture. Performance benefits depend on hardware and workload.</p>
  <p class="capability-status" id="status-radv-dma-shaders" data-state="unknown">Unknown — checking selected GPU</p>
  </div>
  <div class="setting-control"><label class="toggle-switch">
  <input type="checkbox" id="chk-radv-dma-shaders" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label></div>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>VKD3D descriptor heap <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span><span class="capability-badge" id="badge-status-vkd3d-descriptor-heap" data-state="unknown">Unknown</span></h3>
  <p>Enables VKD3D-Proton's descriptor heap configuration for Direct3D 12 descriptor management. Relevant to games running through the VKD3D-Proton translation layer.</p>
  <p class="capability-status" id="status-vkd3d-descriptor-heap" data-state="unknown">Unknown — checking selected GPU</p>
  </div>
  <div class="setting-control"><label class="toggle-switch">
  <input type="checkbox" id="chk-vkd3d-descriptor-heap" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label></div>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>VKD3D pipeline library app cache <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span><span class="capability-badge" id="badge-status-vkd3d-pipeline-library" data-state="unknown">Unknown</span></h3>
  <p>Enables application pipeline-library caching, allowing compatible pipeline data to be reused across runs. Can help reduce repeated pipeline creation and shader compilation stutter.</p>
  <p class="capability-status" id="status-vkd3d-pipeline-library" data-state="unknown">Unknown — checking selected GPU</p>
  </div>
  <div class="setting-control"><label class="toggle-switch">
  <input type="checkbox" id="chk-vkd3d-pipeline-library" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label></div>
  </div>

  <div style="border-top: 1px solid var(--border); padding-top: 12px; margin-top: 4px;">
  <h3 style="margin: 0 0 6px;">Per-game cache isolation</h3>
  <p style="color: var(--text-muted); font-size: 12px; margin: 0 0 12px;">
  Keep selected graphics caches in separate per-game locations instead of sharing the default cache location.
  These options change cache paths; they do not disable shader or pipeline caching.
  </p>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Heroic AMD Mesa shader cache <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: ON)</span></h3>
  <p>Isolate the Mesa shader cache for each Heroic game. Only applies when the active GPU driver is AMD Mesa.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-heroic-mesa-isolation" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Lutris AMD Mesa shader cache <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: ON)</span></h3>
  <p>Isolate the Mesa shader cache for each Lutris game into <code>~/.cache/silkshaders/lutris-mesa/</code>. Only applies when the active GPU driver is AMD Mesa.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-lutris-mesa-isolation" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Steam AMD Mesa shader cache <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: ON)</span></h3>
  <p>Isolate the Mesa shader cache for each Steam game into <code>~/.cache/silkshaders/steam-mesa/</code>. Only applies when the active GPU driver is AMD Mesa. The isolated cache is hard-linked back into <code>steamapps/shadercache/&lt;appId&gt;</code> so Steam and the game see it.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-steam-mesa-isolation" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>Mesa GLSL cache isolation <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span></h3>
  <p>Use a separate per-game location for Mesa's GLSL cache.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-mesa-glsl-isolation" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>VKD3D-Proton cache isolation <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span></h3>
  <p>Use a separate per-game location for Direct3D 12 pipeline caches managed by VKD3D-Proton.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-vkd3d-isolation" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>DXVK state cache isolation <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span></h3>
  <p>Use a separate per-game location for DXVK state cache files.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-dxvk-isolation" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>

  <div class="setting-row">
  <div class="setting-info">
  <h3>AMD Vulkan pipeline cache isolation <span style="font-size: 11px; color: var(--text-muted); font-weight: 400;">(Default: OFF)</span></h3>
  <p>Use a separate per-game location for AMD Vulkan pipeline cache files.</p>
  </div>
  <label class="toggle-switch">
  <input type="checkbox" id="chk-amd-vulkan-isolation" onchange="saveSettings()">
  <span class="toggle-slider"></span>
  </label>
  </div>
  <div style="font-size: 11px; color: var(--text-muted); padding: 4px 2px;">
  Saved in <code>~/.local/share/silkshaders/settings.json</code>
  </div>
  </div>
  </div>
  </div>

  <div class="modal-backdrop" id="launch-modal" onclick="if(event.target === this) closeLaunchModal()">
  <div class="modal-box" style="max-width: 500px;">
  <div class="modal-header">
  <h2 id="launch-modal-title">Launch game</h2>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeLaunchModal()">✕ Close</button>
  </div>
  <div class="modal-body" style="gap: 14px;">
  <p id="launch-modal-message" style="font-size: 13px; line-height: 1.5; color: var(--text-main);"></p>
  <p id="launch-modal-hint" style="font-size: 12px; line-height: 1.45; color: var(--text-muted); margin: 0;"></p>
  <div style="display: flex; gap: 8px; justify-content: flex-end; flex-wrap: wrap; margin-top: 4px;">
  <button class="btn-secondary" onclick="closeLaunchModal()">Cancel</button>
  <button class="btn-secondary" id="launch-anyway-btn" onclick="launchGameNow(launchModalState.gameId, true)">Launch Anyway</button>
  <button class="btn-primary" id="launch-compile-btn" onclick="launchGameNow(launchModalState.gameId, false)">Prepare &amp; Play</button>
  </div>
  <div style="text-align: center; margin-top: 4px;">
  <a href="#" onclick="launchModalPrepareOnly(); return false;" style="font-size: 13px; color: var(--text-main); font-weight: 600; text-decoration: underline; text-underline-offset: 3px; cursor: pointer;">✨ Or just prepare now (don't launch)</a>
  </div>
  </div>
  </div>
  </div>

  <div class="modal-backdrop" id="log-modal" onclick="if(event.target === this) closeLogViewer()" style="display: none;">
  <div class="modal-box" style="max-width: 900px;">
  <div class="modal-header">
  <h2>📄 Application log</h2>
  <div style="display: flex; gap: 8px;">
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="copyLogText()">📋 Copy</button>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeLogViewer()">✕ Close</button>
  </div>
  </div>
  <div class="modal-body" id="log-body" style="gap: 10px;">
  <div id="log-path" style="font-size: 11.5px; color: var(--text-muted); font-family: ui-monospace, SFMono-Regular, monospace; word-break: break-all;"></div>
  <pre id="log-content" style="margin: 0; padding: 10px 12px; background: #0d1117; border: 1px solid var(--card-border); border-radius: 8px; font-size: 11px; line-height: 1.45; color: #c9d1d9; white-space: pre-wrap; word-break: break-all; max-height: 60vh; overflow-y: auto;"></pre>
  </div>
  </div>
  </div>

  <div class="modal-backdrop" id="game-diag-modal" onclick="if(event.target === this) closeGameDiagnostic()">
  <div class="modal-box" style="max-width: 720px;">
  <div class="modal-header">
  <h2 id="game-diag-title">Game Diagnostic</h2>
  <div style="display: flex; gap: 8px;">
  <button class="btn-secondary" id="btn-copy-game-diag" style="padding: 4px 10px; font-size: 12px;" onclick="copyGameDiagnostic()">Copy JSON</button>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeGameDiagnostic()">Close</button>
  </div>
  </div>
  <div class="modal-body" id="game-diag-body" style="gap: 14px;">
  </div>
  </div>
  </div>

  <div class="modal-backdrop" id="support-modal" onclick="if(event.target === this) closeSupport()">
  <div class="modal-box" style="max-width: 640px;">
  <div class="modal-header">
  <h2>💜 Support SilkyShaders</h2>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeSupport()">✕ Close</button>
  </div>
  <div class="modal-body" style="gap: 14px;">
  <div style="color: var(--text-muted); line-height: 1.5;">
  <strong style="color: var(--text-main);">SilkyShaders is free and stays free — no paid features, ever.</strong><br/><br/>
  <strong style="color: var(--text-main);">Enjoying smoother gameplay with SilkyShaders?</strong><br/>
  If SilkyShaders has helped tame shader stutter and made your gaming sessions smoother, help keep pushing the project forward! Every star, contribution and bit of support helps SilkyShaders grow and reach more Linux gamers.
  </div>

  <div class="crypto-list">
  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Bitcoin (BTC)</span>
      <span class="crypto-net">Network: Bitcoin</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">1ECNoY9osMRvUjVn8cGgQwX2kRtnLcDxDS</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, '1ECNoY9osMRvUjVn8cGgQwX2kRtnLcDxDS')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Solana (SOL)</span>
      <span class="crypto-net">Network: Solana</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">EizUQUiTNyHK9qKVNCv1r3zPQEoBFhyh7G2ZQLbTJsf6</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 'EizUQUiTNyHK9qKVNCv1r3zPQEoBFhyh7G2ZQLbTJsf6')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Dogecoin (DOGE)</span>
      <span class="crypto-net">Network: Dogecoin</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">DEkeG33Dgu6Ue6fCGdJAzfT1shurAWsWBB</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 'DEkeG33Dgu6Ue6fCGdJAzfT1shurAWsWBB')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Litecoin (LTC)</span>
      <span class="crypto-net">Network: Litecoin</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">LUqVyzQQU9SFMuAkiBHuivMBCnYpw3N65A</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 'LUqVyzQQU9SFMuAkiBHuivMBCnYpw3N65A')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Bitcoin Gold (BTG)</span>
      <span class="crypto-net">Network: Bitcoin Gold</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">GTTU8uRXNLoVBZmtTyxisfdJujyPmws4yf</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 'GTTU8uRXNLoVBZmtTyxisfdJujyPmws4yf')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Bitcoin Cash (BCH)</span>
      <span class="crypto-net">Network: Bitcoin Cash</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">bitcoincash:qp5hy2mrezpf58hyha7dlqut53rv7u5xssjn3ku5kv</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 'bitcoincash:qp5hy2mrezpf58hyha7dlqut53rv7u5xssjn3ku5kv')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Ripple (XRP)</span>
      <span class="crypto-net">Network: XRP Ledger</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">rGVuGER1sSJ3eeeg6S5apFjWDZgGerKPXY</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 'rGVuGER1sSJ3eeeg6S5apFjWDZgGerKPXY')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Zcash (ZEC)</span>
      <span class="crypto-net">Network: Zcash</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">t1PcqDHQz9SfGt4FbRtQvR466qkdhCFktY7</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 't1PcqDHQz9SfGt4FbRtQvR466qkdhCFktY7')">📋 Copy</button>
    </div>
  </div>

  <div class="crypto-card">
    <div class="crypto-header">
      <span class="crypto-coin">Dash (DASH)</span>
      <span class="crypto-net">Network: Dash</span>
    </div>
    <div class="crypto-addr-row">
      <code class="crypto-addr">XkJPZ2kUMCQnG35BPvcqJRyCpumEs5NiWA</code>
      <button class="btn-secondary btn-copy" onclick="copyAddress(this, 'XkJPZ2kUMCQnG35BPvcqJRyCpumEs5NiWA')">📋 Copy</button>
    </div>
  </div>
  </div>

  <div class="support-warning">
    ⚠ <strong>Network check:</strong> Send only the listed cryptocurrency using its specified network. Always verify the address and network before confirming a transaction. Cryptocurrency transfers are generally irreversible.
  </div>

  <div class="support-upstream">
  <div style="font-size: 12px; color: var(--text-muted); line-height: 1.45; flex: 1; min-width: 240px;">
  <strong style="color: var(--text-main);">Love the smoother sessions? Help spread the word!</strong><br/>
  You can also help by starring <strong style="color: var(--text-main);">SilkyShaders</strong> on GitHub or sharing feedback:
  </div>
  <div style="display: flex; gap: 8px; flex-wrap: wrap;">
  <button class="btn-secondary" style="font-size: 12px; padding: 6px 12px;" onclick="openExternalUrl('https://github.com/Deuceter/SilkyShaders')">⭐ Star on GitHub</button>
  </div>
  </div>
  </div>
  </div>
  </div>

  <div class="modal-backdrop" id="community-import-modal" onclick="if(event.target === this) closeCommunityImport()">
  <div class="modal-box" style="max-width: 720px;">
  <div class="modal-header">
  <h2>📥 Import Community Recording</h2>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeCommunityImport()">✕ Close</button>
  </div>
  <div class="modal-body" style="gap: 14px;">
  <div>
  <label style="font-size: 12px; color: var(--text-muted); display: block; margin-bottom: 6px;">Bundle path (.silkyshaders file)</label>
  <div style="display: flex; gap: 6px; align-items: stretch;">
  <input type="text" id="community-bundle-path" class="search-input" placeholder="/path/to/bundle.silkyshaders" style="flex: 1;">
  <button class="btn-secondary" onclick="pickCommunityBundle()" title="Browse for a .silkyshaders file (legacy .shaderless also accepted)">📁 Browse</button>
  </div>
  <p style="font-size: 11px; color: var(--text-muted); margin: 6px 0 0;">Companion .sha512 sidecar is checked automatically if present. Legacy .shaderless bundles still import.</p>
  <details id="community-bundles-details" style="font-size: 12px; margin-top: 8px;">
  <summary id="community-bundles-summary" style="cursor: pointer; color: var(--text-muted); user-select: none;">Show bundles in exports folder</summary>
  <div id="community-bundles-list" style="margin-top: 6px; max-height: 180px; overflow-y: auto; background: #0d1117; border: 1px solid var(--card-border); border-radius: 6px; font-size: 11.5px;"></div>
  </details>
  </div>
  <div style="display: flex; gap: 8px; align-items: center;">
  <button class="btn-secondary" onclick="inspectCommunityBundle()">🔍 Inspect</button>
  <button class="btn-primary" id="community-import-btn" onclick="importCommunityBundle()" disabled>📥 Import</button>
  <span id="community-import-status" style="font-size: 12px; color: var(--text-muted); margin-left: auto;"></span>
  </div>
  <div id="community-import-details" style="display: none; background: #0d1117; border: 1px solid var(--card-border); border-radius: 8px; padding: 12px; font-size: 12px; line-height: 1.55;"></div>
  </div>
  </div>
  </div>

  <div class="modal-backdrop" id="community-noop-modal" onclick="if(event.target === this) closeCommunityNoop()">
  <div class="modal-box" style="max-width: 620px;">
  <div class="modal-header">
  <h2 id="community-noop-title">Nothing new to import</h2>
  <button class="btn-secondary" style="padding: 4px 10px; font-size: 12px;" onclick="closeCommunityNoop()">✕ Close</button>
  </div>
  <div class="modal-body" style="gap: 14px;">
  <div id="community-noop-message" style="font-size: 13px; color: var(--text-main); line-height: 1.55;"></div>
  <div id="community-noop-details" style="background: #0d1117; border: 1px solid var(--card-border); border-radius: 8px; padding: 12px; font-size: 12px;"></div>
  <div id="community-noop-explain" style="font-size: 12px; color: var(--text-muted); line-height: 1.55;"></div>
  <div style="display: flex; gap: 8px; justify-content: flex-end; flex-wrap: wrap; margin-top: 4px;">
  <button class="btn-secondary" onclick="closeCommunityNoop()">Close</button>
  <button class="btn-secondary" onclick="openGameDiagnostic(window._communityNoopGameId)">🔍 Check game</button>
  <button class="btn-danger" onclick="forceRecompileTest()" title="Debugging only. Backs up and deletes warmed-keys.txt so Even smoother appears. Compiled cache is NOT deleted.">⚠ Force test recompile</button>
  </div>
  </div>
  </div>
  </div>

  <script>
  window.onerror = function(msg, src, lineno, colno, err) {
    try { post({ action: 'debug-log', message: '[js-error] ' + msg + ' @ ' + (src || '?') + ':' + (lineno || '?') + ':' + (colno || '?') + (err && err.stack ? '\n' + err.stack : '') }); } catch {}
    return false;
  };
  function ensureAllModalsAtBodyLevel() {
    const modalIds = ['diag-modal', 'settings-modal', 'launch-modal', 'game-diag-modal', 'support-modal'];
    let moved = 0;
    for (const id of modalIds) {
      const el = document.getElementById(id);
      if (!el) continue;
      if (el.parentElement === document.body) continue;
      const from = (el.parentElement && (el.parentElement.id || el.parentElement.className || el.parentElement.tagName)) || 'unknown';
      try {
        post({ action: 'debug-log', message: '[dom] relocating ' + id + ' from ' + from + ' to body' });
        document.body.appendChild(el);
        moved++;
      } catch (e) {
        try { post({ action: 'debug-log', message: '[dom] relocate ' + id + ' failed: ' + (e && e.message ? e.message : e) }); } catch {}
      }
    }
    if (moved > 0) {
      try { post({ action: 'debug-log', message: '[dom] relocated ' + moved + ' modal(s) to body' }); } catch {}
    }
  }

  document.addEventListener('DOMContentLoaded', function() {
    setTimeout(function() {
      try { logGameDiagModalLocation(); } catch {}
      try { ensureAllModalsAtBodyLevel(); } catch {}
    }, 200);
  });
  let currentGames = [];
  const currentRunningGames = Object.create(null);
  // Games with a recorder Install/Uninstall in flight. During this window,
  // a game-running-state:true message is suspect: RecorderManager.Install
  // and Uninstall both call ExeDir(game), which tree-walks the install dir
  // and can take seconds. During that walk, the exit monitor can observe a
  // leftover wineserver from the previous session and briefly classify the
  // game as running. The toggle-in-flight map lets the UI ignore that
  // transient and re-sync after the toggle completes.
  const recorderToggleInFlight = Object.create(null);
  // Phase 2: recorder-status map, populated by type='recorder-status' messages.
  const currentRecorderStatus = Object.create(null);
  let currentDxApis = {};
  // anti-cheat card: per-game anti-cheat name from the state payload (or null).
  // Only used to hide meaningless rows and to warn the user; never a safety proof.
  let currentAntiCheatByGameId = {};
  // fossilize activity label for anti-cheat games: last-known PipelineRecords count
  // and the CheckedAtUtc reported by the most recent fossilize-estimate message.
  // Cumulative snapshot, not a live counter: the game's foz archive is written by
  // Steam opportunistically, and ProbeFossilizeEstimate skips running games, so
  // this refreshes at scan time / game-exit, not continuously during play.
  let currentFossilizeSnapshot = {};
  let currentImports = {};   // per-game community import counts from state push
  let _gdToggleUserEditedAt = 0;
  let currentArtworkAvailability = {};
  let artworkCache = {};
  let currentVkd3dCapabilities = null;
  let currentGpus = [];
  let currentSettingsTab = 'basic';
  try { currentSettingsTab = localStorage.getItem('shaderless.settings.tab') || 'basic'; } catch {}
  let currentSettings = {
    autoRecordAllGames: true,
    autoCompileOnExit: false,
    autoReplayFossilizeOnExit: false,
    maxCacheSizeGb: 10,
    heroicMesaCacheIsolation: true,
    mesaGlslCacheIsolation: false,
    vkd3dCacheIsolation: false,
    dxvkCacheIsolation: false,
    amdVulkanCacheIsolation: true
  };
  const MAX_CACHE_PRESETS = [10, 25, 50, 100];

  function populateGpuSelect() {
    const select = document.getElementById("sel-gpu");
    if (!select) return;

    const selectedId = currentSettings.selectedGpuPciId || "";
    select.replaceChildren();

    const auto = document.createElement("option");
    auto.value = "";
    auto.textContent = "Detect preferred GPU automatically";
    select.appendChild(auto);

    for (const gpu of currentGpus) {
      const option = document.createElement("option");
      option.value = gpu.pciId;
      option.textContent = `${gpu.name} — ${gpu.userspaceDriver} [${gpu.pciId}]${gpu.isPreferredDefault ? " • Preferred" : ""}`;
      select.appendChild(option);
    }

    if (selectedId && !currentGpus.some(gpu => gpu.pciId === selectedId)) {
      const missing = document.createElement("option");
      missing.value = selectedId;
      missing.textContent = `Unavailable GPU — ${selectedId} (reselect required)`;
      select.appendChild(missing);
    }

    select.value = selectedId;
  }

  function clampMaxCacheGb(val) {
    const n = parseInt(val, 10);
    if (isNaN(n) || n <= 0) return 10;
    return Math.max(5, Math.min(500, n));
  }

  function closeMaxCacheDropdown() {
    const dd = document.getElementById('cache-dropdown');
    const btn = document.getElementById('btn-max-cache');
    if (dd) dd.classList.remove('open');
    if (btn) btn.setAttribute('aria-expanded', 'false');
  }

  function toggleMaxCacheDropdown(e) {
    if (e) e.stopPropagation();
    const dd = document.getElementById('cache-dropdown');
    const btn = document.getElementById('btn-max-cache');
    if (!dd) return;
    const willOpen = !dd.classList.contains('open');
    dd.classList.toggle('open', willOpen);
    if (btn) btn.setAttribute('aria-expanded', willOpen ? 'true' : 'false');
  }

  function updateMaxCacheDropdownUi(modeVal) {
    const dd = document.getElementById('cache-dropdown');
    const lbl = document.getElementById('lbl-max-cache');
    const menu = document.getElementById('menu-max-cache');
    if (!dd || !lbl || !menu) return;
    dd.dataset.value = modeVal;
    lbl.innerText = modeVal === 'custom' ? 'Custom' : `${modeVal} GB`;
    for (const item of menu.querySelectorAll('.cache-dropdown-item')) {
      item.classList.toggle('active', item.dataset.val === modeVal);
    }
  }

  function syncMaxCacheControls(gb) {
    const clamped = clampMaxCacheGb(gb);
    const wrap = document.getElementById('custom-max-cache-wrap');
    const inp = document.getElementById('inp-max-cache-custom');
    if (!wrap || !inp) return;
    inp.value = String(clamped);
    if (MAX_CACHE_PRESETS.includes(clamped)) {
      updateMaxCacheDropdownUi(String(clamped));
      wrap.style.display = 'none';
    } else {
      updateMaxCacheDropdownUi('custom');
      wrap.style.display = 'inline-flex';
    }
  }

  function getSelectedMaxCacheGb() {
    const dd = document.getElementById('cache-dropdown');
    const inp = document.getElementById('inp-max-cache-custom');
    if (!dd) return clampMaxCacheGb(currentSettings.maxCacheSizeGb);
    const modeVal = dd.dataset.value || '10';
    if (modeVal === 'custom') {
      return clampMaxCacheGb(inp ? inp.value : currentSettings.maxCacheSizeGb);
    }
    return clampMaxCacheGb(modeVal);
  }

  function selectMaxCacheOption(val) {
    closeMaxCacheDropdown();
    const wrap = document.getElementById('custom-max-cache-wrap');
    const inp = document.getElementById('inp-max-cache-custom');
    if (!wrap || !inp) return;
    updateMaxCacheDropdownUi(val);
    if (val === 'custom') {
      wrap.style.display = 'inline-flex';
      inp.value = String(clampMaxCacheGb(currentSettings.maxCacheSizeGb));
      inp.focus();
      inp.select();
      return;
    }
    wrap.style.display = 'none';
    inp.value = val;
    saveSettings();
  }

  function onMaxCacheCustomChange() {
    const inp = document.getElementById('inp-max-cache-custom');
    if (!inp) return;
    const clamped = clampMaxCacheGb(inp.value);
    inp.value = String(clamped);
    saveSettings();
  }
  let activeLauncherFilter = 'all';
  let onlyNeedsCompileFilter = false;
  let searchQuery = '';
  try {
    activeLauncherFilter = localStorage.getItem('shaderless.filter.launcher') || 'all';
    onlyNeedsCompileFilter = localStorage.getItem('shaderless.filter.needsCompile') === '1';
    searchQuery = localStorage.getItem('shaderless.filter.search') || '';
    if (searchQuery) {
      const _si = document.getElementById('search-input');
      if (_si) _si.value = searchQuery;
    }
  } catch {}

  let batchState = null;

  function cancelBatch() {
    post({ action: 'cancel-batch' });
  }

  // Cancel everything: batch, single compiles, Vulkan replays, and any
  // stale "Playing" badge. The backend releases compileLock and emits a
  // terminal progress event for every in-flight game; the frontend clears
  // the local state maps so cards reset immediately rather than waiting
  // for the next state push.
  function cancelAll() {
    // 1. Clear the frontend's optimistic maps first so the UI responds at
    //    once, even if the backend message is slow.
    for (const id of Object.keys(recentProgress)) {
      const p = recentProgress[id];
      if (p && !p.isComplete) {
        p.isComplete = true;
        p.failed = true;
        p.currentAction = 'Cancelled by user';
        p.errorMessage = 'Cancelled by user';
        const card = document.getElementById('game-' + id);
        if (card) applyProgressToCard(card, p);
      }
    }
    for (const id of Object.keys(recentReplayProgress)) {
      const p = recentReplayProgress[id];
      if (p && !p.isComplete) {
        p.isComplete = true;
        p.failed = true;
        p.currentAction = 'Cancelled by user';
        p.errorMessage = 'Cancelled by user';
        if (p.fossilize) {
          p.fossilize.stage = 'failed';
          p.fossilize.success = false;
          p.fossilize.error = 'Cancelled by user';
          p.fossilize.message = 'Cancelled by user';
        }
      }
    }
    for (const id of Object.keys(launchPendingState)) {
      clearLaunchState(id);
    }
    // 2. Ask the backend to cancel all CTS-linked work and force a
    //    running-state resync. The backend replies with game-running-state
    //    and progress-terminal events that confirm.
    post({ action: 'cancel-all' });
    if (Array.isArray(currentGames)) renderGames();
    showToast('Cancel requested. Any in-flight compile or replay will stop at the next safe point.');
  }

  // Release a "Playing" badge that has gone stale (game exited, recorder
  // toggled, or exit monitor missed the event). Used by toggleRecorder and
  // by cancelAll(). Safe to call any time.
  function clearPlayingState(gameId) {
    if (!gameId) return;
    let changed = false;
    if (currentRunningGames[gameId]) {
      delete currentRunningGames[gameId];
      changed = true;
    }
    const rec = recentRecording[gameId];
    if (rec && rec.isRecording === true) {
      // Do NOT delete recentRecording here — that would lose the metrics
      // line. Instead mark it ended so the card leaves "Playing".
      rec.isRecording = false;
      changed = true;
    }
    if (launchPendingState[gameId]) {
      clearLaunchState(gameId);
      changed = true;
    }
    if (changed && Array.isArray(currentGames)) renderGames();
  }

  function updateBatch(m) {
    const el = document.getElementById('batch-progress');
    if (!el) return;
    if (m.phase === 'start') {
      batchState = { total: m.totalGames || 0, completed: 0, failed: 0, currentGameName: null, currentGamePercentage: 0 };
      el.style.display = 'block';
      const cancelBtn = document.getElementById('btn-cancel-batch');
      if (cancelBtn) cancelBtn.style.display = '';
      renderBatch();
    } else if (m.phase === 'complete') {
      const label = document.getElementById('batch-label');
      const detail = document.getElementById('batch-detail');
      const bar = document.getElementById('batch-bar');
      const cancelBtn = document.getElementById('btn-cancel-batch');
      if (cancelBtn) cancelBtn.style.display = 'none';
      if (label) {
        label.innerText = m.cancelled
        ? `Cancelled: ${m.completedCount} of ${m.totalGames} compiled`
        : (m.failedCount > 0
        ? `Done: ${m.completedCount} compiled, ${m.failedCount} failed`
        : `Done: ${m.completedCount} game${m.completedCount === 1 ? '' : 's'} compiled`);
      }
      if (detail) detail.innerText = '';
      if (bar) bar.style.width = '100%';
      batchState = null;
      updateCacheActivity();
      setTimeout(() => { if (!batchState) el.style.display = 'none'; }, 5000);
    }
  }

  function updateBatchFromGameProgress(p) {
    // Vulkan replay is a separate workload, not D3D shader-warming progress.
    // Fossilize-only completion is still allowed to finish its batch item.
    if (p.progressKind === 'fossilize' || p.standaloneReplay) return;
    if (!batchState) return;
    if (p.gameName) batchState.currentGameName = p.gameName;
    batchState.currentGamePercentage = p.percentage || 0;
    if (p.isComplete) {
      if (p.failed) batchState.failed++;
      else batchState.completed++;
      batchState.currentGamePercentage = 0;
    }
    renderBatch();
  }

  function renderBatch() {
    if (!batchState) return;
    const label = document.getElementById('batch-label');
    const detail = document.getElementById('batch-detail');
    const bar = document.getElementById('batch-bar');
    if (!label || !detail || !bar) return;
    const total = batchState.total || 1;
    const done = batchState.completed + batchState.failed;
    const overall = ((done + batchState.currentGamePercentage / 100) / total) * 100;
    const idx = Math.min(done + (batchState.currentGamePercentage > 0 || done < total ? 1 : 0), total);
    label.innerText = `Compiling ${Math.max(1, idx)} of ${total}…`;
    if (batchState.currentGameName) {
      detail.innerText = `${batchState.currentGameName} · ${Math.round(batchState.currentGamePercentage)}% · ${Math.round(overall)}% overall`;
    } else {
      detail.innerText = `${Math.round(overall)}% overall`;
    }
    bar.style.width = `${Math.min(100, overall)}%`;
    updateCacheActivity();
  }

  function escapeHtml(str) {
    return String(str ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
  }

  // native Linux UI: the Windows-only DirectXDetector returns 'Unknown' for
  // native games, which used to drive the ⏺ ? badge and a misleading
  // '⚡ Unknown' label. These helpers read the new g.platform / g.graphicsApi
  // fields first (populated by SteamLinuxSource on the Dagor path), and fall
  // back to the existing dxApis map for Windows games — so Windows behavior
  // is bit-for-bit unchanged.
  function isNativeGame(g) {
    return g && (g.platform === 1 || g.platform === 'NativeLinux');
  }
  // A native Linux game whose API is Vulkan. Such a game has no D3D
  // compile path: the D3D shader compiler has nothing to warm, and the
  // modal's "Prepare & Play" / "prepare now" buttons have no work to do.
  // Click Launch -> launchGameNow(gameId, skipCompile=true) directly.
  //
  // This function was declared in an earlier patch but has gone missing
  // (a later revert or a script that landed partially); without it the
  // native-Vulkan launch wrapper throws ReferenceError on every click
  // and the try/catch falls through to the modal, which is exactly the
  // 'modal still appears for War Thunder' symptom.
  function isNativeVulkan(g) {
    if (!isNativeGame(g)) return false;
    const api = g.graphicsApi;
    return api === 1 || api === 'Vulkan';
  }

  // Install the native-Vulkan launch bypass. Wrapped on DOMContentLoaded
  // so the original openLaunchModal is guaranteed to exist on window
  // before we wrap it, regardless of which <script> block declared it.
  // If the document is already loaded, install immediately.
  function installNativeVulkanLaunchBypassOnce() {
    if (window.__silkyNativeVkLaunchInstalled) return;
    const _orig = window.openLaunchModal;
    if (typeof _orig !== 'function') return;   // try again after DOMContentLoaded
    const wrapped = function(gameId) {
      try {
        const g = (currentGames || []).find(x => x.id === gameId);
        if (isNativeVulkan(g)) {
          try { post({ action: 'debug-log', message: '[launch-bypass] native Vulkan ' + gameId + ' -> launchGameNow(skipCompile=true)' }); } catch {}
          return launchGameNow(gameId, true);
        }
      } catch (e) {
        try { post({ action: 'debug-log', message: '[launch-bypass] error: ' + (e && e.message ? e.message : e) }); } catch {}
      }
      return _orig.apply(this, arguments);
    };
    wrapped.__wrappedBySilkyNativeVkLaunch = true;
    window.openLaunchModal = wrapped;
    window.__silkyNativeVkLaunchInstalled = true;
  }
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', installNativeVulkanLaunchBypassOnce, { once: true });
  } else {
    installNativeVulkanLaunchBypassOnce();
  }
  function getGameApiLabel(g) {
    if (isNativeGame(g)) {
      const api = g.graphicsApi;
      if (api === 1 || api === 'Vulkan') return 'Vulkan';
      if (api === 2 || api === 'OpenGL') return 'OpenGL';
      return 'Unknown';
    }
    return currentDxApis[g.id] || 'Unknown';
  }

  // The recorder hooks D3D12 pipeline creation only.
  // Unknown and non-D3D12 APIs must not display recorder status.
  function isD3D12RecorderEligible(g) {
    if (!g) return false;
    const api = getGameApiLabel(g);
    return api === 'D3D12' || api === 'Both';
  }

  function getGameSourceKey(g) {
    if (g.source === 0 || g.source === 'Steam') return 'steam';
    if (g.source === 1 || g.source === 'Heroic') return 'heroic';
    if (g.source === 2 || g.source === 'Lutris') return 'lutris';
    return 'other';
  }

  function gameNeedsAction(g) {
    const isCached = g.state === 1 || g.state === 'Cached';
    return !isCached || (g.newRecordedPsos > 0);
  }

  function getFilteredGames() {
    const q = (searchQuery || '').trim().toLowerCase();
    return (currentGames || []).filter(g => {
      const srcKey = getGameSourceKey(g);
      if (activeLauncherFilter !== 'all' && srcKey !== activeLauncherFilter) return false;
      if (onlyNeedsCompileFilter && !gameNeedsAction(g)) return false;
      if (q.length > 0) {
        const name = (g.name || '').toLowerCase();
        const id = (g.id || '').toLowerCase();
        const engine = getEngineName(g.engine).toLowerCase();
        const fp = g.isFlatpak ? 'flatpak' : '';
    if (!name.includes(q) && !id.includes(q) && !engine.includes(q) && !srcKey.includes(q) && !fp.includes(q)) {
      return false;
    }
      }
      return true;
    });
  }

  function updateFilterBarUI(filteredCount) {
    const all = currentGames || [];
    const steamCnt = all.filter(g => getGameSourceKey(g) === 'steam').length;
    const heroicCnt = all.filter(g => getGameSourceKey(g) === 'heroic').length;
    const lutrisCnt = all.filter(g => getGameSourceKey(g) === 'lutris').length;
    const needsCnt = all.filter(g => gameNeedsAction(g)).length;

    const setTxt = (id, val) => { const el = document.getElementById(id); if (el) el.innerText = val; };
    setTxt('cnt-all', all.length);
    setTxt('cnt-steam', steamCnt);
    setTxt('cnt-heroic', heroicCnt);
    setTxt('cnt-lutris', lutrisCnt);
    setTxt('cnt-needs', needsCnt);

    const launchers = ['all', 'steam', 'heroic', 'lutris'];
    for (const key of launchers) {
      const btn = document.getElementById(`flt-${key}`);
      if (!btn) continue;
      btn.className = activeLauncherFilter === key ? `filter-pill active-${key}` : 'filter-pill';
    }

    const needsBtn = document.getElementById('flt-needs');
    if (needsBtn) {
      needsBtn.className = onlyNeedsCompileFilter ? 'filter-pill active-needs' : 'filter-pill';
    }

    const clrBtn = document.getElementById('btn-clear-search');
    if (clrBtn) {
      clrBtn.style.display = (searchQuery && searchQuery.length > 0) ? 'inline-flex' : 'none';
    }

    const isFiltered = activeLauncherFilter !== 'all' || onlyNeedsCompileFilter || (searchQuery && searchQuery.trim().length > 0);
    const countLabel = document.getElementById('library-count');
    if (countLabel) {
      countLabel.innerText = isFiltered
      ? `Showing ${filteredCount} of ${all.length} Installed Games`
      : `Installed Games (${all.length})`;
    }
  }

  function setLauncherFilter(launcher) {
    activeLauncherFilter = launcher;
    renderGames();
  }

  function toggleNeedsCompileFilter() {
    onlyNeedsCompileFilter = !onlyNeedsCompileFilter;
    renderGames();
  }

  function onSearchInput(val) {
    searchQuery = val || '';
    renderGames();
  }

  function clearSearch() {
    searchQuery = '';
    const input = document.getElementById('search-input');
    if (input) input.value = '';
    renderGames();
  }

  function resetAllFilters() {
    activeLauncherFilter = 'all';
    onlyNeedsCompileFilter = false;
    clearSearch();
  }

  function post(data) {
    if (window.external && window.external.sendMessage) {
      window.external.sendMessage(JSON.stringify(data));
    }
  }

  function showToast(message, type) {
    const container = document.getElementById('toast-container');
    if (!container) return;
    const el = document.createElement('div');
    el.className = 'toast' + (type === 'error' ? ' toast-error' : '');
    el.textContent = String(message || '');
    container.appendChild(el);
    setTimeout(() => {
      el.classList.add('toast-dismissing');
      setTimeout(() => el.remove(), 220);
    }, 4000);
  }

  function updateOverridesCount() {
    const el = document.getElementById('per-game-overrides-count');
    const btn = document.getElementById('btn-reset-deep-overrides');
    const n = Object.keys((currentSettings && currentSettings.deepBakeModePerGame) || {}).length;
    if (el) {
      el.innerText = n === 0 ? '(none)' : '(' + n + ' game' + (n === 1 ? '' : 's') + ')';
    el.style.color = n === 0 ? 'var(--text-muted)' : '#d29922';
    }
    if (btn) btn.disabled = n === 0;
  }

  function resetDeepOverrides() {
    const n = Object.keys((currentSettings && currentSettings.deepBakeModePerGame) || {}).length;
    if (n === 0) return;
    if (!confirm('Clear all ' + n + ' per-game Deep Bake override' + (n === 1 ? '' : 's') + '?\n\nEvery game will follow the global default again.')) return;
    post({ action: 'reset-deep-overrides' });
  }

  function exportRecording(id) {
    post({ action: 'export-recording', gameId: id });
  }

  function openCommunityImport() {
    const p = document.getElementById('community-bundle-path');
    const s = document.getElementById('community-import-status');
    const d = document.getElementById('community-import-details');
    const b = document.getElementById('community-import-btn');
    if (s) { s.innerText = ''; s.style.color = 'var(--text-muted)'; }
    if (d) d.style.display = 'none';
    if (b) b.disabled = true;
    window._communityInspectGameId = null;
    const modal = document.getElementById('community-import-modal');
    if (modal && modal.parentElement !== document.body) {
      try { document.body.appendChild(modal); } catch {}
    }
    if (modal) modal.style.display = 'flex';
    if (p) p.value = window._communityExportsRoot ? (window._communityExportsRoot + '/') : '';
    const details = document.getElementById('community-bundles-details');
    if (details) details.open = true;
    refreshCommunityBundleList();
  }

  function closeCommunityImport() {
    const modal = document.getElementById('community-import-modal');
    if (modal) modal.style.display = 'none';
    window._communityInspectGameId = null;
  }

  function inspectCommunityBundle() {
    const p = document.getElementById('community-bundle-path');
    const s = document.getElementById('community-import-status');
    const d = document.getElementById('community-import-details');
    const b = document.getElementById('community-import-btn');
    if (!p) return;
    const path = p.value.trim();
    if (!path) { showToast('Enter a bundle path first', 'error'); return; }
    if (s) { s.innerText = 'Inspecting...'; s.style.color = 'var(--text-muted)'; }
    if (d) d.style.display = 'none';
    if (b) b.disabled = true;
    window._communityInspectGameId = null;
    post({ action: 'inspect-bundle', path });
  }

  function renderBundleInspect(m) {
    const s = document.getElementById('community-import-status');
    const d = document.getElementById('community-import-details');
    const b = document.getElementById('community-import-btn');
    if (!s || !d || !b) return;
    if (!m.ok) {
      s.style.color = 'var(--red)';
    s.innerText = '✗ ' + (m.error || 'validation failed');
    d.style.display = 'none';
    b.disabled = true;
    window._communityInspectGameId = null;
    return;
    }
    const mf = m.manifest || {};
    s.style.color = '#3fb950';
    s.innerText = '✓ Bundle validated';
    const rows = [
      ['Game', escapeHtml(mf.gameName || '?') + ' · ' + escapeHtml(mf.gameSource || '?') + ' · ' + escapeHtml(mf.engine || '?')],
             ['Raw ID', '<code>' + escapeHtml(mf.gameRawId || '?') + '</code>'],
             ['Matched to', '<strong>' + escapeHtml(m.matchedGameName || '?') + '</strong>'],
             ['Driver', escapeHtml((mf.driverName || '?') + ' ' + (mf.driverVersion || ''))],
             ['Pipelines', (mf.pipelineCount || 0).toLocaleString() + ' executable · ' + (m.recordCount || 0).toLocaleString() + ' total records'],
             ['recording.db', formatBytes(m.recordingDbBytes || 0)],
             ['Bundle SHA-512', '<code style="font-size:10px;">' + escapeHtml((m.bundleSha512 || '').substring(0, 32)) + '...</code>'],
             ['Exported', escapeHtml(mf.exportedAtUtc || '?')],
             ['Contributor', escapeHtml(mf.contributor || '(anonymous)')],
             ['Notes', escapeHtml(mf.notes || '(none)')],
    ];
    let html = '<table style="width:100%; border-collapse:collapse;">';
    for (const [k, v] of rows) {
      html += '<tr><td style="padding:3px 8px 3px 0; color: var(--text-muted); white-space: nowrap; vertical-align: top;">' + k + '</td><td style="padding:3px 0;">' + v + '</td></tr>';
    }
    html += '</table>';
    if (m.warnings && m.warnings.length) {
      html += '<div style="margin-top:8px; color:#d29922; font-size:11px;">⚠ ' + m.warnings.map(escapeHtml).join('<br/>⚠ ') + '</div>';
    }
    html += '<div style="margin-top:10px; padding-top:10px; border-top:1px solid var(--card-border); color:#d29922; font-size:11px;">⚠ Importing merges the bundle\'s pipelines into this game\'s recording.db. Only import bundles from sources you trust — SHA-512 catches corruption and simple tampering but cannot prove authorship.</div>';
    d.innerHTML = html;
    d.style.display = 'block';
    b.disabled = false;
    window._communityInspectGameId = m.matchedGameId;
  }

  function importCommunityBundle() {
    const p = document.getElementById('community-bundle-path');
    const s = document.getElementById('community-import-status');
    const b = document.getElementById('community-import-btn');
    if (!p || !window._communityInspectGameId) { showToast('Inspect the bundle first', 'error'); return; }
    const path = p.value.trim();
    if (!path) return;
    const gameName = (currentGames.find(g => g.id === window._communityInspectGameId) || {}).name || 'this game';
    if (!confirm('Merge this bundle into ' + gameName + '?\n\nThe import is atomic and logged to community-history.log. Bundles are only as trustworthy as their source.')) return;
    if (s) { s.style.color = 'var(--text-muted)'; s.innerText = 'Importing...'; }
    if (b) b.disabled = true;
    post({ action: 'import-bundle', gameId: window._communityInspectGameId, path });
  }

  function pickCommunityBundle() {
    const p = document.getElementById('community-bundle-path');
    const startDir = (p && p.value) ? p.value.substring(0, p.value.lastIndexOf('/')) : '';
    post({ action: 'pick-community-bundle', startDir });
  }

  function refreshCommunityBundleList() {
    const list = document.getElementById('community-bundles-list');
    if (list) list.innerHTML = '<div style="padding:8px;color:var(--text-muted);">Loading…</div>';
    post({ action: 'list-community-bundles' });
  }

  function renderCommunityBundles(bundles) {
    const list = document.getElementById('community-bundles-list');
    const sum = document.getElementById('community-bundles-summary');
    if (!list) return;
    const arr = bundles || [];
    if (sum) sum.innerText = arr.length === 0
      ? 'No bundles in exports folder yet (use 📤 Export on a card)'
    : 'Show ' + arr.length + ' bundle' + (arr.length === 1 ? '' : 's') + ' in exports folder';
    list.innerHTML = '';
    for (const b of arr) {
      const row = document.createElement('div');
      row.style.cssText = 'display:flex;justify-content:space-between;gap:8px;padding:6px 8px;border-bottom:1px solid var(--card-border);cursor:pointer;';
    row.title = b.path;
    const nameSpan = document.createElement('span');
    nameSpan.style.cssText = 'flex:1;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;';
    nameSpan.textContent = (b.path || '').split('/').pop() || b.path;
    const metaSpan = document.createElement('span');
    metaSpan.style.cssText = 'color:var(--text-muted);white-space:nowrap;';
    const sz = formatBytes(b.sizeBytes || 0);
    const age = formatRelativeTime(b.modifiedAtUtc || '');
    const sidecar = b.hasSidecar ? '' : ' ⚠no sha512';
    metaSpan.textContent = sz + ' · ' + age + sidecar;
    row.appendChild(nameSpan);
    row.appendChild(metaSpan);
    row.onclick = () => selectCommunityBundle(b.path);
    row.onmouseover = () => { row.style.background = '#21262d'; };
    row.onmouseout = () => { row.style.background = ''; };
    list.appendChild(row);
    }
  }

  function selectCommunityBundle(path) {
    const p = document.getElementById('community-bundle-path');
    if (p) p.value = path;
  }

  function showCommunityNoopModal(msg) {
    const m = document.getElementById('community-noop-modal');
    const title = document.getElementById('community-noop-title');
    const message = document.getElementById('community-noop-message');
    const details = document.getElementById('community-noop-details');
    const explain = document.getElementById('community-noop-explain');
    if (!m || !title || !message || !details || !explain) return;

    window._communityNoopGameId = msg.gameId;
    window._communityNoopBundlePath = msg.bundlePath || null;

    const gameName = msg.gameName || 'game';
    const inBundle = msg.recordCountInBundle || 0;
    const added = msg.added || 0;
    const recordedNow = msg.recordedNow || 0;
    const unwarmedNow = msg.unwarmedNow || 0;
    const warmed = Math.max(0, recordedNow - unwarmedNow);

    title.innerText = 'Nothing new to import';
    message.innerHTML = `The bundle contained <strong>${inBundle.toLocaleString()}</strong> records, but every one of them was already in ${escapeHtml(gameName)}'s recording.db.`;

    const rows = [
      ['Bundle records', inBundle.toLocaleString()],
             ['Added this import', `<strong style="color:#d29922;">${added.toLocaleString()}</strong>`],
             ['Recording.db now', recordedNow.toLocaleString()],
             ['Warmed-keys now', warmed.toLocaleString()],
             ['Status', unwarmedNow === 0
             ? '<strong style="color:#3fb950;">All recorded pipelines already warmed</strong>'
    : `<strong style="color:#d29922;">${unwarmedNow.toLocaleString()} pending warm</strong>`]
    ];
    let html = '<table style="width:100%;border-collapse:collapse;">';
    for (const [k, v] of rows) {
      html += `<tr><td style="padding:3px 8px 3px 0;color:var(--text-muted);white-space:nowrap;vertical-align:top;">${k}</td><td style="padding:3px 0;">${v}</td></tr>`;
    }
    html += '</table>';
    details.innerHTML = html;

    explain.innerHTML =
    '<div style="margin-bottom:8px;">This is normal when:</div>' +
    '<ul style="margin:0;padding-left:20px;">' +
    '<li>You import your own export back into the same game</li>' +
    '<li>You import a bundle you already imported</li>' +
    '<li>The bundle was exported after your own recording session</li>' +
    '</ul>' +
    '<div style="margin-top:10px;padding-top:10px;border-top:1px solid var(--card-border);color:#d29922;font-size:11px;">' +
    'Force test recompile backs up and deletes warmed-keys.txt so Even smoother appears. Compiled cache is NOT deleted. Use for debugging the pipeline, not for normal gameplay.' +
    '</div>';

    m.style.display = 'flex';
  }

  function closeCommunityNoop() {
    const m = document.getElementById('community-noop-modal');
    if (m) m.style.display = 'none';
    window._communityNoopGameId = null;
    window._communityNoopBundlePath = null;
  }

  function forceRecompileTest() {
    const gameId = window._communityNoopGameId;
    if (!gameId) return;
    const proceed = confirm(
      'Force test recompile\n\n' +
    'This will:\n' +
    '  • Back up warmed-keys.txt (timestamped)\n' +
    '  • Delete warmed-keys.txt\n' +
    '  • Cause Even smoother to appear on the game card after next scan\n\n' +
    'Your compiled cache will NOT be deleted. Only warmed-keys.txt is affected.\n\n' +
    'Use only for testing the import → compile pipeline. Continue?'
    );
    if (!proceed) return;
    post({ action: 'force-recompile-test', gameId });
    closeCommunityNoop();
    showToast('Backing up warmed-keys and forcing recompile…');
  }

  function scanGames() {
    const btn = document.getElementById('btn-rescan');
    if (btn) btn.innerText = '🔄 Scanning...';
    post({ action: 'scan' });
  }

  let _latestUpdateUrl = '';
  function openUpdateRelease() {
    if (_latestUpdateUrl) post({ action: 'open-url', url: _latestUpdateUrl });
  }
  function checkForUpdatesNow() {
    post({ action: 'check-update' });
  }
  function openDiagnose() {
    const modal = document.getElementById('diag-modal');
    const body = document.getElementById('diag-body');
    modal.style.display = 'flex';
    body.innerHTML = '<div style="color: var(--text-muted); display: flex; align-items: center; gap: 10px;"><div class="spinner"></div><span>Inspecting launcher directories and manifests...</span></div>';
    post({ action: 'diagnose' });
  }

  function closeDiagnose() {
    document.getElementById('diag-modal').style.display = 'none';
  }
  function openLogViewer() {
    const lp = document.getElementById('log-path');
    const lc = document.getElementById('log-content');
    const lm = document.getElementById('log-modal');
    if (lp) lp.textContent = 'Loading…';
    if (lc) lc.textContent = '';
    if (lm) lm.style.display = 'flex';
    post({ action: 'view-log' });
  }
  function closeLogViewer() {
    const lm = document.getElementById('log-modal');
    if (lm) lm.style.display = 'none';
  }
  function copyLogText() {
    post({ action: 'copy-log' });
  }


  let lastGameDiagnostic = null;

  function relocateGameDiagnosticModal() {
    const el = document.getElementById('game-diag-modal');
    if (!el) return false;
    if (el.parentElement === document.body) return true;
    try {
      const parentDesc = el.parentElement
      ? (el.parentElement.id || el.parentElement.className || el.parentElement.tagName)
      : 'none';
    try { post({ action: 'debug-log', message: '[diag] relocate: detaching from ' + parentDesc + ' -> body' }); } catch {}
    document.body.appendChild(el);
    return el.parentElement === document.body;
    } catch (e) {
      try { post({ action: 'debug-log', message: '[diag] relocate error: ' + (e && e.message ? e.message : String(e)) }); } catch {}
      return false;
    }
  }

  function logGameDiagModalLocation() {
    const el = document.getElementById('game-diag-modal');
    if (!el) {
      try { post({ action: 'debug-log', message: '[diag] load: game-diag-modal not found in DOM' }); } catch {}
      return;
    }
    const chain = [];
    let cur = el;
    while (cur) {
      chain.push(cur.id || cur.className || cur.tagName);
      cur = cur.parentElement;
    }
    try { post({ action: 'debug-log', message: '[diag] load: game-diag-modal chain = ' + chain.join(' > ') }); } catch {}
  }

  function openGameDiagnostic(gameId) {
    try { post({ action: 'debug-log', message: '[diag] openGameDiagnostic fired: gameId=' + gameId }); } catch {}
    relocateGameDiagnosticModal();
    const _hcModal = document.getElementById('game-diag-modal');
    const _hcSettings = document.getElementById('settings-modal');
    const _hcNested = !!(_hcSettings && _hcModal && _hcSettings.contains(_hcModal));
    let _hcHiddenAnc = 'none';
    if (_hcModal) {
      let anc = _hcModal.parentElement;
      while (anc) {
        try {
          if (window.getComputedStyle(anc).display === 'none') {
            _hcHiddenAnc = anc.id || anc.className || anc.tagName;
            break;
          }
        } catch {}
        anc = anc.parentElement;
      }
    }
    let _hcRect = 'n/a';
    let _hcDisplay = 'n/a';
    if (_hcModal) {
      try {
        const r = _hcModal.getBoundingClientRect();
        _hcRect = Math.round(r.width) + 'x' + Math.round(r.height);
        _hcDisplay = window.getComputedStyle(_hcModal).display;
      } catch {}
    }
    try { post({ action: 'debug-log', message: '[diag] health: modal=' + !!_hcModal + ' nested_in_settings=' + _hcNested + ' hidden_ancestor=' + _hcHiddenAnc + ' display=' + _hcDisplay + ' rect=' + _hcRect + ' parent=' + (_hcModal && _hcModal.parentElement ? (_hcModal.parentElement.id || _hcModal.parentElement.className || _hcModal.parentElement.tagName) : 'none') }); } catch {}
    const modal = document.getElementById('game-diag-modal');
    const body = document.getElementById('game-diag-body');
    const title = document.getElementById('game-diag-title');
    if (!modal || !body || !title) return;
    const g = (currentGames || []).find(x => x.id === gameId);
    title.innerText = (g ? g.name : 'Game') + ' - Diagnostic';
    body.innerHTML = '<div style="color: var(--text-muted); display: flex; align-items: center; gap: 10px;"><div class="spinner"></div><span>Inspecting cache and prefix...</span></div>';
    modal.style.display = 'flex';
    lastGameDiagnostic = null;
    post({ action: 'diagnose-game', gameId });
  }

  function closeGameDiagnostic() {
    document.getElementById('game-diag-modal').style.display = 'none';
    lastGameDiagnostic = null;
  }

  function renderFossilizeReports(reports) {
    if (!Array.isArray(reports) || reports.length === 0) return '';

    const n = value => Number(value || 0).toLocaleString();
    const bytes = value => formatBytes(value || 0);
    const esc = value => escapeHtml(String(value ?? ''));

    const item = (label, value) =>
      '<div class="diag-item"><strong>' + esc(label) +
      ':</strong> ' + esc(value) + '</div>';

    const section = (heading, summary, content) =>
      '<details style="border:1px solid var(--border-color, var(--border));border-radius:8px;padding:9px 11px;margin:8px 0;">' +
      '<summary style="cursor:pointer;font-weight:600;">' +
      esc(heading) +
      ' <span style="color:var(--text-muted);font-size:0.9em;font-weight:400;">' +
      esc(summary) +
      '</span></summary><div class="diag-list" style="padding-top:9px;">' +
      content + '</div></details>';

    return reports.map((r, index) => {
      if (!r) return '';

      const integrity = r.integrity || {};
      const apps = r.applications || {};
      const pipelines = r.pipelines || {};
      const refs = r.references || {};
      const modules = r.shaderModules || {};

      const archiveContent =
        item('Status', r.status || 'Unknown') +
        item('Version', r.version) +
        item('Entries', n(r.entries)) +
        item('Unique resources', n(r.uniqueResources)) +
        item('Duplicate archive keys', n(r.duplicateEntries)) +
        item('JSON parsed / unavailable',
          n(r.jsonParsed) + ' / ' + n(r.jsonUnavailable)) +
        item('CRC32 verified / mismatches / absent',
          n(integrity.checksumsVerified) + ' / ' +
          n(integrity.checksumMismatches) + ' / ' +
          n(integrity.entriesWithoutChecksum)) +
        item('Deflate validated / invalid / skipped',
          n(integrity.deflateValidated) + ' / ' +
          n(integrity.deflateInvalid) + ' / ' +
          n(integrity.deflateSkipped)) +
        item('Uncompressed-size mismatches',
          n(integrity.uncompressedSizeMismatches)) +
        item('Archive state',
          integrity.truncated ? 'Truncated' :
          integrity.malformed ? 'Malformed entry encountered' :
          'No truncation or malformed entry detected');

      const attribution = (r.applicationAttribution || []).map(app => {
        const tagCounts = Object.entries(app.tagCounts || {})
          .map(([tag, count]) => tag + ': ' + n(count))
          .join(', ') || 'none';

        return item(
          app.applicationName || app.applicationHash,
          (app.engineName ? 'Engine: ' + app.engineName + '; ' : '') +
          n(app.linkCount) + ' links; ' +
          n(app.pipelineLinkCount) + ' pipeline links; tags [' +
          tagCounts + ']'
        );
      }).join('') || item('Application attribution', 'No application links found.');

      const unresolvedApps = (r.unresolvedApplicationLinks || []).map(link =>
        item(
          link.applicationName || link.applicationHash,
          'Unresolved application link → tag ' +
          link.targetTag + ':' + link.targetHash +
          (link.engineName ? ' (engine: ' + link.engineName + ')' : '')
        )
      ).join('') || item('Unresolved application links', 'None');

      const applicationContent =
        item('Application identities', n(apps.identityCount)) +
        item('Application links / groups',
          n(apps.linkCount) + ' / ' + n(apps.applicationGroupCount)) +
        item('Link targets: exact / case-only / unresolved',
          n(apps.exactMatches) + ' / ' +
          n(apps.caseOnlyMatches) + ' / ' +
          n(apps.unresolvedLinks)) +
        item('Target tags',
          Object.entries(apps.targetTagCounts || {})
            .map(([tag, count]) => tag + ': ' + n(count))
            .join(', ') || 'None') +
        '<div style="font-weight:600;margin:10px 0 5px;">Application attribution</div>' +
        attribution +
        '<div style="font-weight:600;margin:10px 0 5px;">Unresolved application links</div>' +
        unresolvedApps;

      const pipelineContent =
        item('Graphics / compute / ray tracing',
          n(pipelines.graphics) + ' / ' +
          n(pipelines.compute) + ' / ' +
          n(pipelines.rayTracing)) +
        item('Total pipeline records', n(pipelines.totalRecords)) +
        item('Records with extracted dependency edges',
          n(pipelines.recordsWithDependencyEdges)) +
        item('Edge-complete / unresolved dependencies',
          n(pipelines.edgeComplete) + ' / ' +
          n(pipelines.withUnresolvedDependencies)) +
        item('Records without extracted dependency edges',
          n(pipelines.withoutDependencyEdges)) +
        item('Pipeline references: exact / case-only / unresolved',
          n(pipelines.referenceExact) + ' / ' +
          n(pipelines.referenceCaseOnly) + ' / ' +
          n(pipelines.referenceUnresolved)) +
        ((r.pipelinesWithoutEdges || []).length
          ? item('Pipeline records without extracted edges',
              r.pipelinesWithoutEdges.join(', '))
          : '');

      const unresolvedEdges = (r.unresolvedResourceEdges || []).map(edge =>
        item(
          edge.fromTag + ':' + edge.fromHash,
          '--' + edge.kind + '--> ' +
          edge.toTag + ':' + edge.toHash
        )
      ).join('') || item('Unresolved Vulkan resource edges', 'None');

      const referenceContent =
        item('All resource references: exact / case-only / unresolved',
          n(refs.exactMatches) + ' / ' +
          n(refs.caseOnlyMatches) + ' / ' +
          n(refs.unresolved)) +
        unresolvedEdges;

      const moduleContent =
        item('Distinct modules referenced by pipelines',
          n(modules.referencedDistinctModules)) +
        item('Unresolved referenced modules',
          n(modules.unresolvedReferencedModules)) +
        item('Stored module records', n(modules.moduleRecordsFound)) +
        item('SPIR-V streams structurally validated',
          n(modules.moduleStreamsValidated) + ' / ' +
          n(modules.moduleRecordsFound)) +
        item('Validated SPIR-V code bytes',
          bytes(modules.validatedCodeBytes)) +
        item('Graphics only / compute only',
          n(modules.graphicsOnly) + ' / ' +
          n(modules.computeOnly)) +
        item('Graphics and compute / ray tracing only',
          n(modules.graphicsAndCompute) + ' / ' +
          n(modules.rayTracingOnly)) +
        item('Other pipeline combinations',
          n(modules.otherPipelineCombinations)) +
        item('Not referenced by extracted pipelines',
          n(modules.notReferencedByExtractedPipelines)) +
        item('Unreferenced with / without application links',
          n(modules.notReferencedWithApplicationLinks) + ' / ' +
          n(modules.notReferencedWithoutApplicationLinks)) +
        item('Application-linked hashes / stored modules',
          n(modules.applicationLinkedHashes) + ' / ' +
          n(modules.applicationLinkedStoredModules)) +
        item('Application-linked hashes without stored modules',
          n(modules.applicationLinkedHashesWithoutStoredModule));

      const evidenceContent =
        item('Interpretation boundary', r.evidenceBoundary);

      const heading = 'Fossilize archive ' + (index + 1);
      const summary = r.available
        ? n(r.entries) + ' entries · ' +
          n(r.uniqueResources) + ' resources'
        : 'Analysis unavailable';

      return '<div class="diag-source-block">' +
        '<div class="diag-source-title">' + esc(heading) + '</div>' +
        section('Archive integrity', summary, archiveContent) +
        (r.available ? (
          section('Application attribution',
            n(apps.linkCount) + ' links · ' +
            n(apps.applicationGroupCount) + ' groups',
            applicationContent) +
          section('Pipeline coverage',
            n(pipelines.totalRecords) + ' pipeline records',
            pipelineContent) +
          section('Vulkan resource references',
            n(refs.unresolved) + ' unresolved',
            referenceContent) +
          section('Shader modules and SPIR-V',
            n(modules.moduleStreamsValidated) + ' validated streams',
            moduleContent) +
          section('Evidence boundaries',
            'Read-only evidence',
            evidenceContent)
        ) : '') +
        '</div>';
    }).join('');
  }

  function renderGameDiagnostic(report) {
    lastGameDiagnostic = report;
    const body = document.getElementById('game-diag-body');
    if (!body) return;
    if (!report) { body.innerHTML = '<div style="color: var(--red);">Failed to load diagnostic.</div>'; return; }
    const checksHtml = (report.checks || []).map(c =>
    '<div class="diag-item"><span class="' + (c.ok ? 'tag-found' : 'tag-missing') + '">' + (c.ok ? '[OK]' : '[ISSUE]') + '</span> <strong>' + escapeHtml(c.name) + ':</strong> ' + escapeHtml(c.detail) + '</div>'
    ).join('') || '<div class="diag-item">(no checks)</div>';
    const hintsHtml = (report.hints || []).map(h =>
    '<div class="diag-item" style="color: #d29922;">-> ' + escapeHtml(h) + '</div>'
    ).join('') || '<div class="diag-item" style="color: var(--text-muted);">No hints - nothing looks wrong.</div>';

    const inventory = report.workloadInventory || {};
    const fossilizeHtml = renderFossilizeReports(inventory.fossilizeReports);
    const inventoryHtml =
      '<div class="diag-source-block"><div class="diag-source-title">Workload inventory (read-only)</div><div class="diag-list">' +
      '<div class="diag-item"><strong>Files inspected:</strong> ' + Number(inventory.filesVisited || 0).toLocaleString() +
      ' | <strong>Directories:</strong> ' + Number(inventory.directoriesVisited || 0).toLocaleString() + '</div>' +
      '<div class="diag-item"><strong>Candidate files:</strong> ' + Number(inventory.candidateFileCount || 0).toLocaleString() +
      ' | <strong>Total size:</strong> ' + formatBytes(inventory.candidateBytes || 0) + '</div>' +
      (inventory.extensions || []).map(x =>
        '<div class="diag-item">' + escapeHtml(x.extension || '(no extension)') +
        ': ' + Number(x.count || 0).toLocaleString() + ' file(s), ' + formatBytes(x.bytes || 0) + '</div>'
      ).join('') +
      (inventory.candidates || []).map(x =>
        '<div class="diag-item"><strong>' + escapeHtml(x.format) + '</strong><br>' +
        escapeHtml(x.relativePath) + ' (' + formatBytes(x.bytes || 0) + ')</div>'
      ).join('') +
      '<div class="diag-item" style="color:var(--text-muted);">' +
      escapeHtml(inventory.note || 'No inventory information available.') + '</div></div></div>';

    body.innerHTML =
    '<div class="diag-source-block"><div class="diag-source-title">Checks</div><div class="diag-list">' + checksHtml + '</div></div>' +
    '<div class="diag-source-block"><div class="diag-source-title">Hints</div><div class="diag-list">' + hintsHtml + '</div></div>' +
    inventoryHtml +
    fossilizeHtml +
    '<div class="diag-source-block"><div class="diag-source-title">Summary</div><div class="diag-item">State: ' + escapeHtml(String(report.state)) + ' | Cache: ' + formatBytes(report.cacheSizeBytes) + ' (' + report.cachedFilesCount + ' files) | Last compiled: ' + (report.lastCompiledAt ? formatRelativeTime(report.lastCompiledAt) : 'Never') + '</div></div>';
  }

  function copyGameDiagnostic() {
    if (!lastGameDiagnostic) return;
    const text = JSON.stringify(lastGameDiagnostic, null, 2);
    const btn = document.getElementById('btn-copy-game-diag');
    const markCopied = (ok) => {
      if (!btn) return;
      const prev = btn.dataset.origLabel || 'Copy JSON';
      btn.dataset.origLabel = prev;
      btn.innerText = ok ? 'Copied!' : 'Failed';
    if (btn._copyTimer) clearTimeout(btn._copyTimer);
    btn._copyTimer = setTimeout(() => { btn.innerText = prev; }, 1800);
    };
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(() => markCopied(true)).catch(() => markCopied(false));
    } else {
      markCopied(false);
    }
  }

  function copyDiagnoseReport() {
    const body = document.getElementById('diag-body');
    if (!body) return;
    const btn = document.getElementById('btn-copy-diag');
    const text = (body.innerText || body.textContent || '').trim();
    if (!text || text.length < 30 || body.querySelector('.spinner')) {
      if (btn) {
        const prev = btn.dataset.origLabel || '📋 Copy Report';
    btn.dataset.origLabel = prev;
    btn.innerText = 'Nothing to copy yet';
    if (btn._copyTimer) clearTimeout(btn._copyTimer);
    btn._copyTimer = setTimeout(() => { btn.innerText = prev; }, 1800);
      }
      return;
    }
    const markCopied = (ok) => {
      if (!btn) return;
      const prev = btn.dataset.origLabel || '📋 Copy Report';
      btn.dataset.origLabel = prev;
      btn.innerText = ok ? '✓ Copied!' : '✗ Copy failed';
    if (btn._copyTimer) clearTimeout(btn._copyTimer);
    btn._copyTimer = setTimeout(() => { btn.innerText = prev; }, 1800);
    };
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(() => markCopied(true)).catch(() => markCopied(false));
    } else {
      const ta = document.createElement('textarea');
      ta.value = text;
      ta.style.position = 'fixed';
    ta.style.opacity = '0';
    document.body.appendChild(ta);
    ta.focus();
    ta.select();
    try { document.execCommand('copy'); markCopied(true); } catch { markCopied(false); }
    document.body.removeChild(ta);
    }
  }

  function switchSettingsTab(tab) {
    if (tab !== 'basic' && tab !== 'advanced') return;
    currentSettingsTab = tab;
    try { localStorage.setItem('shaderless.settings.tab', tab); } catch {}
    document.querySelectorAll('.settings-tab').forEach(el => {
      el.classList.toggle('active', el.dataset.tab === tab);
    });
    document.querySelectorAll('.tab-content').forEach(el => {
      el.classList.toggle('active', el.id === 'tab-' + tab);
    });
  }

  function switchSettingsTab(tab) {
    try { post({ action: 'debug-log', message: '[tabs] switchSettingsTab: ' + tab }); } catch {}
    if (tab !== 'basic' && tab !== 'advanced') return;
    currentSettingsTab = tab;
    try { localStorage.setItem('shaderless.settings.tab', tab); } catch {}
    try {
      document.querySelectorAll('#settings-modal .settings-tab').forEach(el => {
        el.classList.toggle('active', el.dataset.tab === tab);
      });
      document.querySelectorAll('#settings-modal .modal-body > .tab-content').forEach(el => {
        el.classList.toggle('active', el.id === 'tab-' + tab);
      });
    } catch (e) {
      try { post({ action: 'debug-log', message: '[tabs] switchSettingsTab error: ' + (e && e.message ? e.message : String(e)) }); } catch {}
    }
  }

  function switchSettingsTab(tab, persist) {
    try { post({ action: 'debug-log', message: '[tabs] switchSettingsTab: ' + tab + ' persist=' + !!persist }); } catch {}
    if (tab !== 'basic' && tab !== 'advanced') return;
    currentSettingsTab = tab;
    try { currentSettings.settingsTab = tab; } catch {}
    try {
      document.querySelectorAll('#settings-modal .settings-tab').forEach(el => {
        el.classList.toggle('active', el.dataset.tab === tab);
      });
      document.querySelectorAll('#settings-modal .modal-body > .tab-content').forEach(el => {
        el.classList.toggle('active', el.id === 'tab-' + tab);
      });
    } catch (e) {
      try { post({ action: 'debug-log', message: '[tabs] switchSettingsTab error: ' + (e && e.message ? e.message : String(e)) }); } catch {}
    }
    if (persist) {
      try { post({ action: 'debug-log', message: '[tabs] persisting ' + tab }); } catch {}
      try { post({ action: 'set-settings-tab', tab: tab }); } catch (e) {
        try { post({ action: 'debug-log', message: '[tabs] set-settings-tab post error: ' + (e && e.message ? e.message : String(e)) }); } catch {}
      }
      try { saveSettings(); } catch (e) {
        try { post({ action: 'debug-log', message: '[tabs] saveSettings from tab-switch error: ' + (e && e.message ? e.message : String(e)) }); } catch {}
      }
    }
  }

  function openSettings() {
    const _sm = document.getElementById('settings-modal');
    if (_sm && _sm.parentElement !== document.body) {
      try { document.body.appendChild(_sm); } catch {}
    }
    try { post({ action: 'debug-log', message: '[settings] openSettings fired' }); } catch {}
    try {
      const _savedTab = (currentSettings && currentSettings.settingsTab) || currentSettingsTab || 'basic';
    try { post({ action: 'debug-log', message: '[settings] openSettings _savedTab=' + _savedTab + ' (currentSettings.settingsTab=' + (currentSettings && currentSettings.settingsTab) + ')' }); } catch {}
    switchSettingsTab(_savedTab, false);
    } catch (e) {
      try { post({ action: 'debug-log', message: '[settings] apply tab error: ' + (e && e.message ? e.message : String(e)) }); } catch {}
    }
    populateGpuSelect();
    closeMaxCacheDropdown();
    document.getElementById('chk-auto-record').checked = !!currentSettings.autoRecordAllGames;
    document.getElementById('chk-auto-compile').checked = !!currentSettings.autoCompileOnExit;
    document.getElementById('chk-enable-logging').checked = currentSettings.enableLogging !== false;
    const _chkArfOpen = document.getElementById('chk-auto-replay-fossilize');
    if (_chkArfOpen) _chkArfOpen.checked = !!currentSettings.autoReplayFossilizeOnExit;
    const _gdToggle = document.getElementById('chk-global-deepbake-default');
    if (_gdToggle) _gdToggle.checked = currentSettings.globalDeepBakeDefault !== 'normal';

    document.getElementById('chk-heroic-mesa-isolation').checked = currentSettings.heroicMesaCacheIsolation !== false;
    document.getElementById('chk-lutris-mesa-isolation').checked = currentSettings.lutrisMesaCacheIsolation !== false;
    document.getElementById('chk-steam-mesa-isolation').checked = currentSettings.steamMesaCacheIsolation !== false;
    document.getElementById('chk-mesa-glsl-isolation').checked = !!currentSettings.mesaGlslCacheIsolation;
    document.getElementById('chk-vkd3d-isolation').checked = !!currentSettings.vkd3dCacheIsolation;
    document.getElementById('chk-dxvk-isolation').checked = !!currentSettings.dxvkCacheIsolation;
    document.getElementById('chk-amd-vulkan-isolation').checked = !!currentSettings.amdVulkanCacheIsolation;
    document.getElementById('chk-wmma-rdna3').checked = currentSettings.enableWmmaRdna3Workaround !== false;
    document.getElementById('chk-mesa-cache-stats').checked = !!currentSettings.enableMesaCacheStats;
    document.getElementById('chk-radv-nir-cache').checked = !!currentSettings.enableRadvNirCache;
    document.getElementById('chk-radv-dma-shaders').checked = !!currentSettings.enableRadvDmaShaders;
    document.getElementById('chk-vkd3d-descriptor-heap').checked = !!currentSettings.enableVkd3dDescriptorHeap;
    document.getElementById('chk-vkd3d-pipeline-library').checked = !!currentSettings.enableVkd3dPipelineLibraryAppCache;

    syncMaxCacheControls(currentSettings.maxCacheSizeGb || 10);
    switchSettingsTab(currentSettingsTab);
    document.getElementById('settings-modal').style.display = 'flex';
  }

  function closeSettings() {
    closeMaxCacheDropdown();
    document.getElementById('settings-modal').style.display = 'none';
  }

  function openSupport() {
    const _sup = document.getElementById('support-modal');
    if (_sup && _sup.parentElement !== document.body) {
      try { document.body.appendChild(_sup); } catch {}
    }
    document.getElementById('support-modal').style.display = 'flex';
  }

  function closeSupport() {
    document.getElementById('support-modal').style.display = 'none';
  }

  function openExternalUrl(url) {
    post({ action: 'open-url', url });
  }

  function copyAddress(btn, text) {
    post({ action: 'copy-text', text });

    const markCopied = () => {
      if (!btn) return;
      const prev = btn.dataset.origLabel || '📋 Copy';
      btn.dataset.origLabel = prev;
      btn.classList.add('copied');
      btn.innerText = '✓ Copied!';
    if (btn._copyTimer) clearTimeout(btn._copyTimer);
    btn._copyTimer = setTimeout(() => {
      btn.classList.remove('copied');
      btn.innerText = prev;
    }, 1800);
    };

    const fallbackCopy = () => {
      const ta = document.createElement('textarea');
      ta.value = text;
      ta.style.position = 'fixed';
    ta.style.opacity = '0';
    document.body.appendChild(ta);
    ta.focus();
    ta.select();
    try { document.execCommand('copy'); } catch (e) {}
    document.body.removeChild(ta);
    markCopied();
    };

    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(markCopied).catch(fallbackCopy);
    } else {
      fallbackCopy();
    }
  }

  document.addEventListener('click', (e) => {
    const dd = document.getElementById('cache-dropdown');
    if (dd && dd.classList.contains('open') && !dd.contains(e.target)) {
      closeMaxCacheDropdown();
    }
  });

  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape') {
      const dd = document.getElementById('cache-dropdown');
      if (dd && dd.classList.contains('open')) {
        closeMaxCacheDropdown();
        return;
      }
      const anyModalOpen = ['diag-modal', 'settings-modal', 'support-modal', 'launch-modal', 'game-diag-modal']
      .some(id => document.getElementById(id)?.style.display === 'flex');
      if (anyModalOpen) {
        closeDiagnose();
        closeSettings();
        closeSupport();
        closeLaunchModal();
        closeGameDiagnostic();
      } else if (searchQuery && searchQuery.length > 0) {
        clearSearch();
        document.getElementById('search-input')?.blur();
      }
    } else if (e.key === '/' && document.activeElement?.tagName !== 'INPUT' && document.activeElement?.tagName !== 'TEXTAREA') {
      const anyModalOpen = ['diag-modal', 'settings-modal', 'support-modal', 'launch-modal', 'game-diag-modal']
      .some(id => document.getElementById(id)?.style.display === 'flex');
      if (!anyModalOpen) {
        e.preventDefault();
        document.getElementById('search-input')?.focus();
      }
    }
  });

  function saveSettings() {
    const autoRecord = document.getElementById('chk-auto-record').checked;
    const autoCompile = document.getElementById('chk-auto-compile').checked;
    const enableLogging = document.getElementById('chk-enable-logging').checked;
    const autoReplayFossilize = !!document.getElementById('chk-auto-replay-fossilize')?.checked;
    const _gdToggleSave = document.getElementById('chk-global-deepbake-default');
    const globalDeepBakeDefault = (_gdToggleSave && !_gdToggleSave.checked) ? 'normal' : 'deep';
    _gdToggleUserEditedAt = Date.now();
    const maxCacheSizeGb = getSelectedMaxCacheGb();

    const heroicMesaCacheIsolation = document.getElementById('chk-heroic-mesa-isolation').checked;
    const lutrisMesaCacheIsolation = document.getElementById('chk-lutris-mesa-isolation').checked;
    const steamMesaCacheIsolation = document.getElementById('chk-steam-mesa-isolation').checked;
    const mesaGlslCacheIsolation = document.getElementById('chk-mesa-glsl-isolation').checked;
    const vkd3dCacheIsolation = document.getElementById('chk-vkd3d-isolation').checked;
    const dxvkCacheIsolation = document.getElementById('chk-dxvk-isolation').checked;
    const amdVulkanCacheIsolation = document.getElementById('chk-amd-vulkan-isolation').checked;
    const enableWmmaRdna3Workaround = document.getElementById('chk-wmma-rdna3').checked;
    const enableMesaCacheStats = document.getElementById('chk-mesa-cache-stats').checked;
    const enableRadvNirCache = document.getElementById('chk-radv-nir-cache').checked;
    const enableRadvDmaShaders = document.getElementById('chk-radv-dma-shaders').checked;
    const enableVkd3dDescriptorHeap = document.getElementById('chk-vkd3d-descriptor-heap').checked;
    const enableVkd3dPipelineLibraryAppCache = document.getElementById('chk-vkd3d-pipeline-library').checked;
    const selectedGpuPciId = document.getElementById('sel-gpu')?.value || null;

    currentSettings = {
      ...currentSettings,
      autoRecordAllGames: autoRecord,
      autoCompileOnExit: autoCompile,
      enableLogging,
      autoReplayFossilizeOnExit: autoReplayFossilize,
      globalDeepBakeDefault,
      maxCacheSizeGb,
      heroicMesaCacheIsolation,
      lutrisMesaCacheIsolation,
      steamMesaCacheIsolation,
      mesaGlslCacheIsolation,
      vkd3dCacheIsolation,
      dxvkCacheIsolation,
      amdVulkanCacheIsolation,
      enableWmmaRdna3Workaround,
      enableMesaCacheStats,
      enableRadvNirCache,
      enableRadvDmaShaders,
      enableVkd3dDescriptorHeap,
      enableVkd3dPipelineLibraryAppCache,
      selectedGpuPciId
    };

    post({
      action: 'save-settings',
      ...currentSettings,
      autoRecordAllGames: autoRecord,
      autoCompileOnExit: autoCompile,
      enableLogging,
      globalDeepBakeDefault,
      maxCacheSizeGb,
      heroicMesaCacheIsolation,
      lutrisMesaCacheIsolation,
      steamMesaCacheIsolation,
      mesaGlslCacheIsolation,
      vkd3dCacheIsolation,
      dxvkCacheIsolation,
      amdVulkanCacheIsolation,
      enableWmmaRdna3Workaround,
      enableMesaCacheStats,
      enableRadvNirCache,
      enableRadvDmaShaders,
      enableVkd3dDescriptorHeap,
      enableVkd3dPipelineLibraryAppCache,
      selectedGpuPciId
    });
  }

  function recheckVkd3dCapabilities() {
    post({ action: 'recheck-vkd3d' });
  }

  function toggleDeepCompile(id, checked) {
    const label = document.getElementById('bake-' + id);
    if (label) label.classList.toggle('is-on', checked);
    post({ action: 'toggle-deep-compile', gameId: id, checked: !!checked });
  }

  function clearDeepOverride(id, event) {
    if (event) { event.preventDefault(); event.stopPropagation(); }
    post({ action: 'remove-deep-override', gameId: id });
  }

  function clearRecorderOverride(id, event) {
    if (event) { event.preventDefault(); event.stopPropagation(); }
    post({ action: 'clear-recorder-override', gameId: id });
  }

  // True while a Vulkan replay is running for this game. Stage complete/failed ends it even when the
  // combined compile keeps the overall operation open for the D3D warmer.
  function isReplayBusy(id) {
    const r = recentReplayProgress[id];
    if (!r || r.isComplete) return false;
    const stage = r.fossilize && r.fossilize.stage;
    return stage !== 'complete' && stage !== 'failed';
  }

  // Vulkan-only replay: no D3D work. Clear stale records so this run owns the card's progress box.
  // ⟲ Reset Vulkan: clear SilkyShaders' persisted state for this game. The
  // backend backs up every file it modifies and deletes only the allowlist
  // (SilkyShaders' state files and the driver caches it wrote). Steam's own
  // .foz archives are NOT deleted; the next scan re-reads them.
  function resetVulkanState(gameId, gameName) {
    const ok = confirm(
      'Reset SilkyShaders\' Vulkan state for ' + gameName + '?\n\n' +
      'This clears the completion records, the estimate, the profile cache, ' +
      'and the driver caches SilkyShaders wrote for this game.\n\n' +
      'Steam\'s own .foz archives are NOT deleted. The next scan re-reads them.\n\n' +
      'Everything is backed up to ~/silky-backups/vulkan-reset-<appid>-<timestamp>/ first.'
    );
    if (!ok) return;
    markReplayBusy(gameId, 'Resetting Vulkan state...', null);
    post({ action: 'reset-vulkan-state', gameId });
  }
  function replayFossilize(id) {
    prepareVulkan(id);
  }

  function compileGame(id) {
    markEngaged(id);
    // A new compile starts a new replay/warming session.
    delete recentReplayProgress[id];
    delete recentFossilize[id];
    updateProgress({ gameId: id, percentage: 0, currentAction: 'Starting...', progressKind: 'starting', isComplete: false });
    post({ action: 'compile', gameId: id });
    // Immediate re-render so the engagement-driven stats rows appear
    // without waiting for the next state push from the backend.
    renderGames();
  }

  let launchModalState = { gameId: null };

  function openLaunchModal(id) {
    // Defensive: if the modal somehow ended up nested inside another
    // display:none container, re-attach it to body before showing.
    const _lm = document.getElementById('launch-modal');
    if (_lm && _lm.parentElement !== document.body) {
      try { document.body.appendChild(_lm); } catch {}
    }
    const g = (currentGames || []).find(x => x.id === id);
    if (!g) return;
    // Already cached with nothing new to compile — skip the modal, just launch.
    const _isFresh = g.state === 0 || g.state === 'NeedsCompilation';
    const _isStale = g.state === 2 || g.state === 'Outdated';
    const _hasNewRec = (g.newRecordedPsos || 0) > 0;
    if (!_isFresh && !_isStale && !_hasNewRec) {
      launchGameNow(id, true);
      return;
    }
    launchModalState = { gameId: id };
    const title = document.getElementById('launch-modal-title');
    const msg = document.getElementById('launch-modal-message');
    const hint = document.getElementById('launch-modal-hint');
    const compileBtn = document.getElementById('launch-compile-btn');
    const isStale = g.state === 2 || g.state === 'Outdated';
    if (title) title.innerText = `Launch ${g.name}`;
    if (isStale) {
      if (msg) msg.innerText = 'The shader cache for this game is outdated (driver, Proton, or game updated). Preparing now prevents stutter. Or launch anyway and it will rebuild in the background.';
    if (compileBtn) compileBtn.innerText = 'Prepare & Play';
    } else {
      const est = (g.totalShadersEstimated || 5000).toLocaleString();
      if (msg) msg.innerText = `This game hasn't been prepared yet. Preparing first (~${est} shader pipelines) avoids first-launch stutter, but takes a few minutes. Or launch anyway and prepare later.`;
      if (compileBtn) compileBtn.innerText = 'Prepare & Play';
    }
    if (hint) hint.innerText = 'Recording will turn on automatically while you play, so future compiles get smoother.';
    document.getElementById('launch-modal').style.display = 'flex';
  }

  function closeLaunchModal() {
    document.getElementById('launch-modal').style.display = 'none';
    launchModalState = { gameId: null };
  }

  let launchPendingState = {};

  function getLauncherLabel(source) {
    if (source === 0 || source === 'Steam') return 'Steam';
    if (source === 1 || source === 'Heroic') return 'Heroic';
    if (source === 2 || source === 'Lutris') return 'Lutris';
    return 'launcher';
  }

  function getLaunchButtonText(pending) {
    if (!pending) return null;
    if (pending.state === 'preparing') return '⚙️ Preparing then launching...';
    if (pending.state === 'starting') return '⏳ Starting...';
    if (pending.state === 'playing') return '✓ Playing';
    return '⏳ Launching via ' + pending.sourceLabel + '...';
  }

  function launchGameNow(id, skipCompile) {
    markEngaged(id);
    closeLaunchModal();
    const g = (currentGames || []).find(x => x.id === id);
    const sourceLabel = g ? getLauncherLabel(g.source) : 'launcher';
    launchPendingState[id] = {
      state: skipCompile ? 'launching' : 'preparing',
      sourceLabel,
      at: Date.now()
    };
    post({ action: 'launch-game', gameId: id, skipCompile: !!skipCompile });
    renderGames();
  }

  function setLaunchDispatched(id, sourceLabel) {
    if (!launchPendingState[id]) return;
    launchPendingState[id].state = 'launching';
    launchPendingState[id].sourceLabel = sourceLabel || launchPendingState[id].sourceLabel;
    renderGames();
    // Backend waits 15s, then polls up to 15s (30s max), then holds
    // '✓ Playing' for 17s (47s total). Safety net at 55s: if no further
    // message arrives, revert so the button can't hang indefinitely.
    setTimeout(() => {
      if (!launchPendingState[id]) return;
      if (launchPendingState[id].state !== 'launching') return;
      delete launchPendingState[id];
      renderGames();
    }, 55000);
  }

  function setLaunchProcessDetected(id) {
    if (!launchPendingState[id]) return;
    launchPendingState[id].state = 'playing';
    renderGames();
    // Hold '✓ Playing' for 17s so the confirmation feels deliberate
    setTimeout(() => {
      if (!launchPendingState[id]) return;
      delete launchPendingState[id];
      renderGames();
    }, 17000);
  }

  function setLaunchProcessTimeout(id) {
    if (!launchPendingState[id]) return;
    // Polling didn't find game.exe or winedevice.exe. Revert silently;
    // the user can see the game window has appeared (or hasn't) on screen.
    delete launchPendingState[id];
    renderGames();
  }

  function clearLaunchState(id) {
    delete launchPendingState[id];
    renderGames();
  }

  function launchModalPrepareOnly() {
    const id = launchModalState.gameId;
    closeLaunchModal();
    if (id) compileGame(id);
  }

  function compileAll() {
    post({ action: 'compile-all' });
  }

  function toggleRecorder(id) {
    post({ action: 'toggle-recorder', gameId: id });
  }

  function clearCache() {
    if (confirm('Purge ALL compiled shaders from GPU driver and Steam game caches?\n\nThis will reset cache for all games to 0 B.')) {
      for (const k of Object.keys(recentProgress)) delete recentProgress[k];
      for (const k of Object.keys(recentReplayProgress)) delete recentReplayProgress[k];
      for (const k of Object.keys(recentFossilize)) delete recentFossilize[k];
      post({ action: 'clear-all' });
    }
  }

  function clearGameCache(id, name) {
    if (confirm(`Delete on-disk shader cache for "${name}"?\n\nThis will reset the game's shader status to Needs Pre-Compilation (0 B).`)) {
      delete recentProgress[id];
      delete recentReplayProgress[id];
      delete recentFossilize[id];
      // Un-engage: Clear means "start over", so the stats rows hide again
      // until the user re-engages with Play or Even smoother.
      delete engagedAt[id];
      post({ action: 'clear-game', gameId: id });
    }
  }

  // One manual action. Program.cs runs Backend A then Backend B when applicable.
  // Optimistic busy marker: seed recentReplayProgress with a not-yet-started
  // record so isReplayBusy() returns true before the first backend progress
  // message arrives. The seed is replaced on the first real progress message
  // (same gameId, progressKind fossilize-only) and cleaned up on completion.
  function markReplayBusy(gameId, label, backend) {
    const seed = {
      gameId,
      gameName: '',
      progressKind: 'fossilize-only',
      standaloneReplay: true,
      backend: backend || null,
      percentage: 0,
      processedShaders: 0,
      totalShaders: 0,
      isComplete: false,
      failed: false,
      currentAction: label,
      fossilize: {
        stage: 'starting',
        message: label,
        percentage: 0
      }
    };
    recentReplayProgress[gameId] = seed;
    const g = (currentGames || []).find(x => x.id === gameId);
    if (g) {
      const card = document.getElementById('game-' + gameId);
      if (card) applyProgressToCard(card, seed);
    }
    if (Array.isArray(currentGames)) renderGames();
  }
  function prepareVulkan(gameId) {
    if (isReplayBusy(gameId)) return;

    prepareVulkanPending[gameId] = true;
    clearPrepareVulkanResult(gameId);
    delete recentProgress[gameId];
    delete recentFossilize[gameId];
    delete recentReplayBackendProgressA[gameId];
    delete recentReplayBackendProgressB[gameId];

    markEngaged(gameId);
    markReplayBusy(
      gameId,
      'Preparing Vulkan: starting isolated cache...',
      null
    );

    post({ action: 'replay-fossilize', gameId });
  }
  // True if either backend is currently replaying this game. The two
  // replay buttons on a card share the compile lock on the backend, so a
  // click on one must disable the other until it finishes.
  function isReplayBusy(gameId) {
    // The aggregate operation remains busy while either backend is running,
    // including the gap between Backend A and Backend B.
    if (prepareVulkanPending[gameId] === true) return true;

    const p = recentReplayProgress[gameId];
    if (!p) return false;
    if (p.isComplete) return false;
    if (p.progressKind === 'fossilize' || p.progressKind === 'fossilize-only') {
      if (p.fossilize && ['complete', 'failed'].includes(p.fossilize.stage)) return false;
      return true;
    }
    return false;
  }

  // Which backend is currently in flight for this game? The optimistic seed
  // from markReplayBusy() tags p.backend = 'a' | 'b'. If a real progress
  // message has replaced the seed and carries no tag, return null and let
  // both pending indicators fall back to "not running by that name". This
  // means the ◐ marker only shows when we know which backend it is — never
  // guesses.
  function _bPendingLabel(gameId) {
    const p = recentReplayProgress[gameId];
    if (!p) return null;
    return p.backend === 'a' ? 'a' : (p.backend === 'b' ? 'b' : null);
  }

  function formatBytes(bytes) {
    if (!bytes || bytes === 0) return '0 B';
    const k = 1024;
    const dm = 2;
    const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
    const i = Math.floor(Math.log(bytes) / Math.log(k));
    return parseFloat((bytes / Math.pow(k, i)).toFixed(dm)) + ' ' + sizes[i];
  }

  function onMessage(raw) {
    try {
      const msg = (typeof raw === 'string') ? JSON.parse(raw) : raw;
      if (msg.type === 'state') {
        updateState(msg);
        post({ action: 'ack' });
      } else if (msg.type === 'progress') {
        updateProgress(msg);
        updateBatchFromGameProgress(msg);
      } else if (msg.type === 'recording') {
        updateRecording(msg);
      } else if (msg.type === 'batch') {
        updateBatch(msg);
      } else if (msg.type === 'log-content') {
        const lp = document.getElementById('log-path');
        const lc = document.getElementById('log-content');
        if (lp) lp.textContent = (msg.path || '') + (msg.truncated ? '  (showing last 200 lines)' : '');
        if (lc) lc.textContent = msg.content || '';
      } else if (msg.type === 'update-check-result') {
        if (msg.found) {
          showToast('Update available: ' + (msg.tagName || msg.version || ''));
        } else if (msg.error) {
          showToast('Could not check for updates: ' + msg.error, 'error');
        } else {
          showToast('You are on the latest version.');
        }
      } else if (msg.type === 'update-available') {
        _latestUpdateUrl = msg.url || '';
        const pill = document.getElementById('update-pill');
        const txt = document.getElementById('update-pill-text');
        if (txt) txt.textContent = 'Update available: ' + (msg.tagName || msg.version || '');
        if (pill) pill.style.display = 'flex';
      } else if (msg.type === 'diagnostics') {
        window._lastDiagCommunity = { exports: msg.communityExports, imports: msg.communityImports };
        renderDiagnostics(msg.report);
      } else if (msg.type === 'fossilize-scan-start') {
        // The enrichment worker sends this before DiagnoseGameCacheAsync runs.
        // The scan is 60-120 seconds for War Thunder's 1.75 GB archive; the
        // card shows "Scanning Vulkan archives…" in its progress-box (via the
        // existing markReplayBusy helper) so the user sees the card is busy
        // instead of a stale empty entry. The 'game-diagnostic' message that
        // follows the scan replaces this progress with the scan's result.
        if (msg.gameId) {
          markReplayBusy(msg.gameId, 'Scanning Vulkan archives…', null);
        }
      } else if (msg.type === 'game-diagnostic') {
        // Clear the scanning indicator for this game. The diagnostic message
        // is the scan's result; the card is no longer in progress.
        if (msg.gameId) {
          delete recentReplayProgress[msg.gameId];
        }
        const inventory = msg.report?.workloadInventory;
        const profile = inventory?.fossilizeProfile;
        const evidence = profile?.evidence;
        const pipelines = profile?.pipelines;
        const dependencies = profile?.dependencies;
        const archiveReports = inventory?.fossilizeReports || [];

        // A single archive must come from a root scoped to this game's
        // installation, prefix, or Steam AppID shader-cache directory.
        // The location is retained by GameWorkloadScanner.
        const archive = archiveReports.length >= 1
          ? (archiveReports.find(a => a?.available === true) || archiveReports[0])
          : null;
        const scanLocation = String(archive?.scanLocation || '');
        const gameScopedArchive =
          /^(Game installation|Proton prefix|Steam shader cache)\//.test(scanLocation);

        // Validate pipeline-specific evidence independently from unrelated
        // application links and non-pipeline resource edges.
        const fossilizeIsReliable =
          archive?.available === true &&
          gameScopedArchive &&
          Number(profile?.archiveCount || 0) >= 1 &&
          Number(profile?.availableArchiveCount || 0) >= 1 &&
          // (unavailableArchiveCount check removed: one unavailable archive
          //  does not invalidate the whole set when at least one archive is
          //  available and accepted.)
          // Fossilize's append-write model produces duplicate tag:hash entries
          // in healthy archives (Steam appends new records each session
          // without deduplicating existing ones). Duplicates do not invalidate
          // the archive; the scanner's own analysis comment says the same.
          // Dropping this check accepts archives that have been appended to
          // more than once, which is the normal case for actively played games.
          // Whole-archive-set integrity is not a hard requirement when at
          // least one archive is available and accepted. The per-archive
          // accepted check is in hasAcceptedArchiveSubset (renderGames)
          // and pipelines.totalRecords > 0 catches the "all archives
          // rejected" case. One accepted archive with records is enough.
          evidence?.scanLimitReached === false &&
          Number(pipelines?.totalRecords || 0) > 0;
          // Unresolved dependencies are not a hard rejection. The scanner's
          // own analysis says so: a Fossilize archive may reference pipeline
          // libraries and shader modules that live in another archive (Steam's
          // per-user cache, a sibling app cache, or a target the game pruned
          // later). Rejecting the archive throws away every structurally
          // valid pipeline record it does carry. War Thunder's 227k-pipeline
          // base archive references 1,608 modules that are not present in
          // either archive (they were pruned by the game, or live in a
          // sibling cache). The scanner marks this archive as structurally
          // trusted. The UI must agree.

        if (msg.gameId) {
          window._fossilizePipelineProfiles =
            window._fossilizePipelineProfiles || Object.create(null);

          // Precedence guard: a rejected diagnostic must not overwrite an
          // entry the estimate already accepted. The estimate's accepted:true
          // is authoritative for the archive's current state; the diagnostic's
          // fossilizeIsReliable is a stricter gate that can reject on
          // completeness fields (jsonCoverageComplete) that do not affect the
          // estimate's validity. Without this guard, the diagnostic write
          // (which carries no archives array) erases the estimate's archives
          // and accepted flag on every cycle, and the card reverts to
          // "No Accepted Vulkan Archives".
          const _existingDiag = window._fossilizePipelineProfiles[msg.gameId];
          const _existingDiagAccepted = _existingDiag && _existingDiag.accepted === true;
          if (fossilizeIsReliable || !_existingDiagAccepted) {
            window._fossilizePipelineProfiles[msg.gameId] = {
              hasProfile: !!profile,
              records: Number(pipelines?.totalRecords || 0),
              accepted: fossilizeIsReliable,
              location: scanLocation,
              detailedProfile: true
            };
          }

          if (Array.isArray(currentGames)) renderGames();
        }

        if (msg.silent !== true) renderGameDiagnostic(msg.report);
      } else if (msg.type === 'prepare-vulkan-start') {
        const id = String(msg.gameId || '');
        if (!id) return;

        prepareVulkanPending[id] = true;

        const existing = recentReplayProgress[id];
        const existingStage = existing?.fossilize?.stage;

        if (!existing || existing.isComplete ||
            ['complete', 'failed'].includes(existingStage)) {
          markReplayBusy(id, 'Preparing Vulkan...', null);
        } else if (Array.isArray(currentGames)) {
          renderGames();
        }
      } else if (msg.type === 'prepare-vulkan-complete') {
        const id = String(msg.gameId || '');
        if (!id) return;

        delete prepareVulkanPending[id];

        const backendACompleted = msg.backendACompleted === true;
        const backendBApplicable = msg.backendBApplicable === true;
        const backendBCompleted = msg.backendBCompleted === true;
        const succeeded = backendACompleted && (!backendBApplicable || backendBCompleted);

        // The aggregate result is authoritative for this run. Keep applicability
        // distinct from completion: an unavailable Steam cache is not a completed B.
        if (backendACompleted) completedFossilizeReplayA[id] = true;
        else delete completedFossilizeReplayA[id];
        prepareVulkanBackendBApplicable[id] = backendBApplicable;
        if (backendBApplicable && backendBCompleted) completedFossilizeReplayB[id] = true;
        else if (backendBApplicable) delete completedFossilizeReplayB[id];
        const tone = !succeeded
          ? 'red'
          : (backendBApplicable && backendBCompleted ? 'green' : 'orange');
        const result = {
          tone,
          message: succeeded ? 'Vulkan preparation completed' : 'Vulkan preparation failed'
        };

        clearPrepareVulkanResult(id);
        recentPrepareVulkanResult[id] = result;

        // The aggregate event is terminal for this run. Preserve a completed
        // progress record so the card can restore the result after renderGames().
        const completedProgress = recentReplayProgress[id] || {
          gameId: id,
          progressKind: 'fossilize-only',
          percentage: 100
        };
        completedProgress.progressKind = 'fossilize-only';
        completedProgress.percentage = 100;
        completedProgress.isComplete = true;
        completedProgress.failed = !succeeded;
        completedProgress.currentAction = result.message;
        recentReplayProgress[id] = completedProgress;

        delete recentReplayBackendProgressA[id];
        delete recentReplayBackendProgressB[id];

        if (succeeded) {
          prepareVulkanResultTimers[id] = setTimeout(() => {
            if (recentPrepareVulkanResult[id] !== result) return;
            delete prepareVulkanResultTimers[id];
            delete recentPrepareVulkanResult[id];
            delete recentReplayProgress[id];
            delete recentFossilize[id];
            if (Array.isArray(currentGames)) renderGames();
          }, 1500);
        }

        if (Array.isArray(currentGames)) renderGames();
      } else if (msg.type === 'fossilize-replay-state') {
        // msg.backend: "a" | "b" | null. A null backend is treated as "a"
        // for backward compatibility with an old App binary that has not
        // yet been rebuilt with the backend-tagged emitter. Once the new
        // Program.cs is in place, "b" arrives correctly and the .A map is
        // left untouched by Backend B events.
        const _backend = (msg.backend === 'b') ? 'b' : 'a';
        const _lifetimeMap = _backend === 'b'
          ? completedFossilizeReplayLifetimeCountsB
          : completedFossilizeReplayLifetimeCountsA;
        const _completedMap = _backend === 'b'
          ? completedFossilizeReplayB
          : completedFossilizeReplayA;
        const _countsMap = _backend === 'b'
          ? completedFossilizeReplayCountsB
          : completedFossilizeReplayCountsA;
        _lifetimeMap[msg.gameId] = Math.max(0, Number(msg.lifetimePipelineCount) || 0);
        if (msg.completed) {
          _completedMap[msg.gameId] = true;
          _countsMap[msg.gameId] = Math.max(0, Number(msg.pipelineCount) || 0);
        } else {
          delete _completedMap[msg.gameId];
          delete _countsMap[msg.gameId];
        }
        if (Array.isArray(currentGames)) renderGames();
      } else if (msg.type === 'fossilize-estimate') {
        // fossilize completion: read replayPipelineCount
        // The count comes from the persisted
        // fossilize-replay-pipeline-counts.json file via the backend, so the
        // 'N replayed' meta-row survives an app restart. Without this read,
        // the count was only set during the live replay session and reset to
        // 0 on the next scan.
        // Two independent completion flags from the backend. Never infer
        // one backend's state from the other's; the backend persists them
        // in separate JSON files, so the estimate must reflect both.
        if (msg.replayCompletedBackendA) {
          completedFossilizeReplayA[msg.gameId] = true;
          const _pcA = Number(msg.replayPipelineCountBackendA || 0);
          if (_pcA > 0) completedFossilizeReplayCountsA[msg.gameId] = _pcA;
        } else {
          delete completedFossilizeReplayA[msg.gameId];
          delete completedFossilizeReplayCountsA[msg.gameId];
        }
        if (typeof msg.backendBApplicable === 'boolean') {
          prepareVulkanBackendBApplicable[msg.gameId] = msg.backendBApplicable;
        }
        if (msg.replayCompletedBackendB) {
          completedFossilizeReplayB[msg.gameId] = true;
          const _pcB = Number(msg.replayPipelineCountBackendB || 0);
          if (_pcB > 0) completedFossilizeReplayCountsB[msg.gameId] = _pcB;
        } else {
          delete completedFossilizeReplayB[msg.gameId];
          delete completedFossilizeReplayCountsB[msg.gameId];
        }
        // fossilize activity label: remember the latest cumulative count
        // so applyRecorderStatusOnly can render it for anti-cheat games.
        if (msg.result && typeof msg.result.pipelineRecords === 'number') {
          currentFossilizeSnapshot[msg.gameId] = {
            count: msg.result.pipelineRecords,
            checkedAt: msg.result.checkedAtUtc || null
          };
          if (Array.isArray(currentGames)) {
            const _card = document.getElementById('game-' + msg.gameId);
            if (_card && !recentRecording[msg.gameId] && currentRunningGames[msg.gameId]) {
              applyRecorderStatusOnly(_card, msg.gameId);
            }
          }
        }
        const result = msg.result || {};
        window._fossilizePipelineProfiles =
          window._fossilizePipelineProfiles || Object.create(null);

        const existingProfile = window._fossilizePipelineProfiles[msg.gameId] || {};
        const hasDetailedProfile = existingProfile.detailedProfile === true;

        if (result.archiveFound) {
          window._fossilizePipelineProfiles[msg.gameId] = {
            ...existingProfile,
            hasProfile: hasDetailedProfile ? existingProfile.hasProfile : true,
            records: hasDetailedProfile
              ? existingProfile.records
              : Number(result.pipelineRecords || 0),
            // Estimate acceptance wins. The estimate's accepted:true means the
            // probe succeeded and the archives are valid. The diagnostic's
            // fossilizeIsReliable is a stricter gate that can reject on
            // completeness fields (jsonCoverageComplete) that do not affect
            // the estimate's validity. If either path accepted, the card
            // should show the data.
            accepted: result.accepted === true
              || (hasDetailedProfile && existingProfile.accepted === true),
            detailedProfile: hasDetailedProfile,
            probeComplete: result.probeComplete === true,
            location: hasDetailedProfile
              ? existingProfile.location
              : (result.scanLocation || ''),
            note: result.note || '',
            archiveCount: Number(result.archiveCount || 0),
            archives: Array.isArray(result.archives) ? result.archives : []
          };
        } else if (!hasDetailedProfile) {
          delete window._fossilizePipelineProfiles[msg.gameId];
        }

        if (Array.isArray(currentGames)) renderGames();
      } else if (msg.type === 'vulkan-reset-done') {
        delete recentReplayProgress[msg.gameId];
        delete recentProgress[msg.gameId];
        if (Array.isArray(currentGames)) renderGames();
        showToast(
          'Reset ' + msg.gameName + ': ' + msg.removedCount + ' item(s) cleared. ' +
          'Backup: ' + msg.backupRoot
        );
      } else if (msg.type === 'game-running-state') {
        if (msg.isRunning === true) {
          // Suppress while a recorder toggle is in flight for this game.
          // The toggle posts force-clear-running afterwards, which sends
          // an authoritative false (or refuses if genuinely running), so
          // ignoring the transient true is safe and stops the Playing
          // badge from flickering on.
          if (recorderToggleInFlight[msg.gameId]) {
            try { post({ action: 'debug-log', message: '[toggle-rec] suppressed running-state:true for ' + msg.gameId + ' (toggle in flight)' }); } catch {}
            return;
          }
          currentRunningGames[msg.gameId] = true;
        } else {
          // Explicit false from the backend means the game truly stopped.
          // Clear the recording mirror too so the card leaves "Playing"
          // even if the recording stream never sent a final message.
          delete currentRunningGames[msg.gameId];
          const _rr = recentRecording[msg.gameId];
          if (_rr && _rr.isRecording === true) _rr.isRecording = false;
        }
        if (Array.isArray(currentGames)) renderGames();
      } else if (msg.type === 'recorder-status') {
        // Phase 2: status is independent from activity; store and re-apply.
        currentRecorderStatus[msg.gameId] = {
          antiCheatDetected: msg.antiCheatDetected === true,
          antiCheatName: msg.antiCheatName || null,
          isInstalled: msg.isInstalled === true
        };
        if (Array.isArray(currentGames)) {
          const card = document.getElementById('game-' + msg.gameId);
          const rec = recentRecording[msg.gameId];
          if (card && rec) {
            applyRecordingToCard(card, rec);
          } else if (card && currentRunningGames[msg.gameId]) {
            applyRecorderStatusOnly(card, msg.gameId);
          }
        }
      } else if (msg.type === 'launch-status') {
        if (msg.phase === 'compiling') {
          const g = (currentGames || []).find(x => x.id === msg.gameId);
          if (g && !launchPendingState[msg.gameId]) {
            launchPendingState[msg.gameId] = { state: 'preparing', sourceLabel: getLauncherLabel(g.source), at: Date.now() };
            renderGames();
          }
        } else if (msg.phase === 'launched') {
          const g = (currentGames || []).find(x => x.id === msg.gameId);
          const label = g ? getLauncherLabel(g.source) : 'launcher';
    setLaunchDispatched(msg.gameId, label);
        } else if (msg.phase === 'process-detected') {
          setLaunchProcessDetected(msg.gameId);
        } else if (msg.phase === 'process-timeout') {
          setLaunchProcessTimeout(msg.gameId);
        } else if (msg.phase === 'manual-launch-needed') {
          clearLaunchState(msg.gameId);
          if (msg.message) setTimeout(() => showToast(msg.message), 100);
        }
      } else if (msg.type === 'artwork') {
        artworkCache[msg.gameId] = msg.dataUri;
        document.querySelectorAll(`img.card-artwork[data-gameid="${msg.gameId}"]`).forEach(img => {
          img.src = msg.dataUri;
          img.classList.add('loaded');
        });
      } else if (msg.type === 'export-done') {
        showToast('Exported: ' + msg.bundlePath);
      } else if (msg.type === 'bundle-picked') {
        const _pp = document.getElementById('community-bundle-path');
        if (_pp && msg.path) _pp.value = msg.path;
      } else if (msg.type === 'community-bundles') {
        if (msg.exportsRoot) window._communityExportsRoot = msg.exportsRoot;
        if (msg.importsRoot) window._communityImportsRoot = msg.importsRoot;
        const _pb = document.getElementById('community-bundle-path');
        if (_pb && !_pb.value && msg.exportsRoot) _pb.value = msg.exportsRoot + '/';
    renderCommunityBundles(msg.bundles);
      } else if (msg.type === 'bundle-inspected') {
        renderBundleInspect(msg);
      } else if (msg.type === 'import-done') {
        // COMPILE_PROMPT_V2: unwarmed-aware. If nothing to warm, offer force re-warm
        // with clear explanation. Card badge (· 📥 N) shows the import persists.
        if (msg.ok) {
          closeCommunityImport();
          const added = msg.added || 0;
          const unwarmed = (typeof msg.unwarmedAfter === 'number') ? msg.unwarmedAfter : added;
          const importedTotal = msg.importedTotal || 0;
          const gameName = msg.gameName || 'game';
    const badgeHint = importedTotal > 0
    ? '\n\nThis game now shows 📥 ' + importedTotal + ' import' + (importedTotal === 1 ? '' : 's') + ' on the card.'
    : '';
    if (unwarmed > 0) {
      const compileNow = confirm(
        'Imported ' + added + ' new pipeline' + (added === 1 ? '' : 's') + ' into ' + gameName + '.\n\n' +
      unwarmed + ' pipeline' + (unwarmed === 1 ? '' : 's') + ' pending warm.' + badgeHint + '\n\n' +
      'Compile now? This warms the imported pipelines so the game plays without stutter on first launch.\n\n' +
      'OK = compile now  ·  Cancel = compile later via ✨ Even smoother on the card.'
      );
      if (compileNow) {
        compileGame(msg.gameId);
        showToast('Compiling ' + unwarmed + ' imported pipelines for ' + gameName + '…');
      } else {
        showToast('Imported ' + added + ' pipeline' + (added === 1 ? '' : 's') + '. Click ✨ Even smoother on the card when ready.');
      }
    } else if (added > 0) {
      const force = confirm(
        'Imported ' + added + ' new record' + (added === 1 ? '' : 's') + ' into ' + gameName + '.\n\n' +
      'But all of them are already warm in the compiled cache — nothing to compile.' + badgeHint + '\n\n' +
      'Force a full re-warm anyway? This clears warmed-keys for this game and recompiles every recorded pipeline. Slow, but proves the pipeline works.'
      );
      if (force) {
        post({ action: 'force-recompile-test', gameId: msg.gameId });
        showToast('Backed up warmed-keys. Click ✨ Even smoother to recompile.');
      } else {
        showToast('Imported ' + added + ' record' + (added === 1 ? '' : 's') + ' — all already warm, nothing to compile.');
      }
    } else {
      const force = confirm(
        'Nothing new — this bundle\'s records are already in ' + gameName + '\'s recording.db.\n\n' +
      'This happens when importing your own export, or a bundle you\'ve already imported.' + badgeHint + '\n\n' +
      'Force a full re-warm anyway? This clears warmed-keys for this game and recompiles every recorded pipeline. Slow, but proves the pipeline works end to end.'
      );
      if (force) {
        post({ action: 'force-recompile-test', gameId: msg.gameId });
        showToast('Backed up warmed-keys. Click ✨ Even smoother to recompile.');
      } else {
        showToast('Import logged — nothing new to compile.');
      }
    }
        } else {
          showToast('Import failed: ' + (msg.error || 'unknown'), 'error');
        }
      } else if (msg.type === 'error') {
        showToast(msg.message, 'error');
      }
    } catch (e) {
      let messageType = 'unknown';
      let messageLength = 0;

      try {
        const parsed = JSON.parse(raw);
        messageType = parsed.type || 'unknown';
        messageLength = raw.length;
      } catch {
        messageLength = typeof raw === 'string' ? raw.length : 0;
      }

      console.error(
        '[ui] Backend message handling failed:',
        messageType,
        `(${messageLength} characters):`,
        e
      );
    }
  }

  function renderDiagnostics(report) {
    const body = document.getElementById('diag-body');
    if (!report) {
      body.innerHTML = '<div style="color: var(--red);">Failed to load diagnostics report.</div>';
    return;
    }

    const sourceNames = ['Steam', 'Heroic', 'Lutris', 'Bottles', 'Manual'];
    const sourcesHtml = (report.sources || []).map(src => {
      const sName = typeof src.source === 'number' ? (sourceNames[src.source] || 'Launcher') : src.source;
      const pathsHtml = (src.checkedPaths || []).map(p => `
      <div class="diag-item">
      <span class="${p.exists ? 'tag-found' : 'tag-missing'}">${p.exists ? '[FOUND]' : '[MISSING]'}</span>
      <strong>${p.description}:</strong> <code>${p.path}</code>
      </div>
      `).join('') || '<div class="diag-item">(none)</div>';

    const gamesHtml = (src.discoveredGames || []).map(g => `
    <div class="diag-item">
    <span class="tag-found">+ ${g.name}</span>
    <span>[ID: <code>${g.id}</code>${g.isFlatpak ? ' • Flatpak' : ''} • Engine: ${getEngineName(g.engine)} • Cache: ${formatBytes(g.cacheSizeBytes)}]</span><br/>
    <span>Install: <code>${g.installPath}</code> | Exe: <code>${g.executablePath}</code></span>
    </div>
    `).join('') || '<div class="diag-item">(none discovered)</div>';

    const skippedHtml = (src.skippedItems || []).map(s => `
    <div class="diag-item">
    <span class="tag-skipped">- ${s.nameOrId}${s.isFlatpak ? ' [Flatpak]' : ''}:</span> ${s.reason}
    <span style="opacity:0.75;">(<code>${s.path}</code>)</span>
    </div>
    `).join('') || '<div class="diag-item">(none skipped)</div>';

    return `
    <div class="diag-source-block">
    <div class="diag-source-title">${sName}</div>
    ${src.error ? `<div style="color: var(--red); font-size: 12px;">Error: ${src.error}</div>` : ''}
    <div><strong>Checked Paths (${(src.checkedPaths || []).length}):</strong></div>
    <div class="diag-list">${pathsHtml}</div>
    <div><strong>Discovered Games (${(src.discoveredGames || []).length}):</strong></div>
    <div class="diag-list">${gamesHtml}</div>
    <div><strong>Skipped Entries (${(src.skippedItems || []).length}):</strong></div>
    <div class="diag-list">${skippedHtml}</div>
    </div>
    `;
    }).join('');

    body.innerHTML = `
    <div class="diag-source-block">
    <div><strong>Active GPU Driver:</strong> ${report.activeDriverSummary || 'Unknown'}</div>
    <div><strong>Default Proton Runtime:</strong> <code>${report.defaultProtonBinary || 'Not found'}</code></div>
    </div>
    ${sourcesHtml}
    `;
    const community = window._lastDiagCommunity;
    if (community && (community.exports || community.imports)) {
      const section = document.createElement('div');
      section.className = 'diag-source-block';
    section.innerHTML =
    '<div class="diag-source-title">Community recordings</div>' +
    '<div class="diag-item">Exports folder: <code>' + escapeHtml(community.exports || '?') + '</code></div>' +
    '<div class="diag-item">Imports folder: <code>' + escapeHtml(community.imports || '?') + '</code></div>';
    body.appendChild(section);
    }
  }


  function updateOptimizationCapabilityStatuses() {
    const selectedId = (currentSettings?.selectedGpuPciId || "").toLowerCase();
    const gpu = currentGpus.find(g =>
    (g.pciId || "").toLowerCase() === selectedId
    ) || currentGpus.find(g => g.isPreferredDefault);

    function setStatus(id, state, detail) {
      const element = document.getElementById(id);
      const badge = document.getElementById(`badge-${id}`);
      if (!element || !badge) return;

      const labels = {
        available: "Available",
        unsupported: "Unsupported",
        unknown: "Unknown"
      };

      element.textContent = detail;
      badge.dataset.state = state;
      badge.textContent = labels[state] || "Unknown";
    }

    if (!gpu) {
      const ids = [
        "status-wmma-rdna3", "status-mesa-cache-stats",
        "status-radv-nir-cache", "status-radv-dma-shaders",
        "status-vkd3d-descriptor-heap", "status-vkd3d-pipeline-library"
      ];
      ids.forEach(id => setStatus(id, "unknown", "No selected GPU detected"));
      return;
    }

    const driver = gpu.userspaceDriver || "";
    const isRadv = /Mesa RADV/i.test(driver);
    const isMesa = /^Mesa /i.test(driver);

    setStatus(
      "status-mesa-cache-stats",
      isMesa ? "available" : "unsupported",
      isMesa
      ? "Mesa userspace driver detected"
      : "The selected userspace driver is not Mesa"
    );

    const radv = gpu.radvInventory;
    function radvStatus(id, optionName) {
      if (!isRadv) {
        setStatus(id, "unsupported", "Selected GPU is not using Mesa RADV");
        return;
      }

      if (!radv || !radv.scanSucceeded) {
        setStatus(id, "unknown", "RADV binary scan unavailable or incomplete");
        return;
      }

      const option = (radv.options || []).find(
        item => (item.name || "").toLowerCase() === optionName
      );

      if (option?.identifierFound) {
        setStatus(id, "available", "Flag found in selected RADV binary; driver recognizes this option");
      } else {
        setStatus(id, "unknown", "Flag not found; absence does not prove the option is unsupported");
      }
    }

    radvStatus("status-radv-nir-cache", "nircache");
    radvStatus("status-radv-dma-shaders", "dmashaders");

    if (gpu.isRdna3 === true) {
      setStatus(
        "status-wmma-rdna3",
        "available",
        "GFX11 RDNA3 GPU detected; architecture matches this workaround"
      );
    } else if (gpu.isRdna3 === false) {
      setStatus(
        "status-wmma-rdna3",
        "unsupported",
        "Selected GPU is not a confirmed GFX11 RDNA3 device"
      );
    } else {
      setStatus(
        "status-wmma-rdna3",
        "unknown",
        "GFX target version is not exposed for the selected GPU"
      );
    }
    // VKD3D capabilities come from the backend probe (state.vkd3dCapabilities).
    const caps = currentVkd3dCapabilities;
    if (caps) {
      if (caps.descriptorHeapSupported) {
        setStatus(
          "status-vkd3d-descriptor-heap",
          "available",
          caps.descriptorHeapDetail || "VKD3D and Vulkan driver both support descriptor heap — feature active when toggle is on"
        );
      } else {
        setStatus(
          "status-vkd3d-descriptor-heap",
          "unsupported",
          caps.descriptorHeapDetail || "Descriptor heap not supported by installed VKD3D or driver"
        );
      }

      if (caps.pipelineLibraryAppCacheSupported) {
        setStatus(
          "status-vkd3d-pipeline-library",
          "available",
          caps.pipelineLibraryDetail || "VKD3D build includes pipeline_library_app_cache — feature active when toggle is on"
        );
      } else {
        setStatus(
          "status-vkd3d-pipeline-library",
          "unsupported",
          caps.pipelineLibraryDetail || "pipeline_library_app_cache not available in installed VKD3D"
        );
      }
    } else {
      setStatus(
        "status-vkd3d-descriptor-heap",
        "unknown",
        "Capability probe did not return a result"
      );
      setStatus(
        "status-vkd3d-pipeline-library",
        "unknown",
        "Capability probe did not return a result"
      );
    }
  }

  function updateState(state) {
    if (Array.isArray(state.gpus)) currentGpus = state.gpus;
    if (state.vkd3dCapabilities) currentVkd3dCapabilities = state.vkd3dCapabilities;
    if (state.settings) {
      currentSettings = state.settings;
      populateGpuSelect();
    }

    updateOptimizationCapabilityStatuses();

    const gpuError = document.getElementById("gpu-selection-error");
    if (gpuError) {
      gpuError.textContent = state.gpuSelectionError || "";
      gpuError.style.display = state.gpuSelectionError ? "block" : "none";
    }
    const btn = document.getElementById('btn-rescan');
    if (btn) btn.innerText = '🔄 Rescan';

    if (state.settings) {
      currentSettings = state.settings;

      const chkRec = document.getElementById('chk-auto-record');
      const chkComp = document.getElementById('chk-auto-compile');

      if (chkRec) chkRec.checked = !!currentSettings.autoRecordAllGames;
      if (chkComp) chkComp.checked = !!currentSettings.autoCompileOnExit;
      const chkArf = document.getElementById('chk-auto-replay-fossilize');
      if (chkArf) chkArf.checked = !!currentSettings.autoReplayFossilizeOnExit;
      const _chkGd = document.getElementById('chk-global-deepbake-default');
      if (_chkGd && (Date.now() - _gdToggleUserEditedAt) > 3000) _chkGd.checked = currentSettings.globalDeepBakeDefault !== 'normal';

    const chkHeroicMesa = document.getElementById('chk-heroic-mesa-isolation');
      const chkMesaGlsl = document.getElementById('chk-mesa-glsl-isolation');
      const chkVkd3d = document.getElementById('chk-vkd3d-isolation');
      const chkDxvk = document.getElementById('chk-dxvk-isolation');
      const chkAmdVulkan = document.getElementById('chk-amd-vulkan-isolation');

      if (chkHeroicMesa) chkHeroicMesa.checked = currentSettings.heroicMesaCacheIsolation !== false;
      const chkLutrisMesa = document.getElementById('chk-lutris-mesa-isolation');
      const chkSteamMesa = document.getElementById('chk-steam-mesa-isolation');
      if (chkLutrisMesa) chkLutrisMesa.checked = currentSettings.lutrisMesaCacheIsolation !== false;
      if (chkSteamMesa) chkSteamMesa.checked = currentSettings.steamMesaCacheIsolation !== false;
      if (chkMesaGlsl) chkMesaGlsl.checked = !!currentSettings.mesaGlslCacheIsolation;
      if (chkVkd3d) chkVkd3d.checked = !!currentSettings.vkd3dCacheIsolation;
      if (chkDxvk) chkDxvk.checked = !!currentSettings.dxvkCacheIsolation;
      if (chkAmdVulkan) chkAmdVulkan.checked = !!currentSettings.amdVulkanCacheIsolation;

      const chkWmmaToggle = document.getElementById('chk-wmma-rdna3');
      const chkStatsToggle = document.getElementById('chk-mesa-cache-stats');
      const chkNirToggle = document.getElementById('chk-radv-nir-cache');
      const chkDmaToggle = document.getElementById('chk-radv-dma-shaders');
      const chkHeapToggle = document.getElementById('chk-vkd3d-descriptor-heap');
      const chkPipeLibToggle = document.getElementById('chk-vkd3d-pipeline-library');
      if (chkWmmaToggle) chkWmmaToggle.checked = currentSettings.enableWmmaRdna3Workaround !== false;
      if (chkStatsToggle) chkStatsToggle.checked = !!currentSettings.enableMesaCacheStats;
      if (chkNirToggle) chkNirToggle.checked = !!currentSettings.enableRadvNirCache;
      if (chkDmaToggle) chkDmaToggle.checked = !!currentSettings.enableRadvDmaShaders;
      if (chkHeapToggle) chkHeapToggle.checked = !!currentSettings.enableVkd3dDescriptorHeap;
      if (chkPipeLibToggle) chkPipeLibToggle.checked = !!currentSettings.enableVkd3dPipelineLibraryAppCache;

      syncMaxCacheControls(currentSettings.maxCacheSizeGb || 10);
    }

    if (state.driver) {
      const d = state.driver;
      const totalMb = formatBytes(d.totalCacheSizeBytes || (d.cacheSizeBytes + (d.steamShaderCacheSizeBytes || 0)));
      const _gpuBase = (d.deviceName || '').replace(/\s*\([^)]*\)\s*$/, '');
    document.getElementById('driver-pill').innerHTML = `
    <div class="status-dot"></div>
    <div class="driver-meta">
    GPU: <strong>${_gpuBase}</strong>
    </div>
    `;

    const _driverName = d.driverName || '';
    const _titleEl = document.getElementById('silk-badge-title');
    const _capsEl = document.getElementById('silk-badge-caps');

    if (_titleEl) {
      _titleEl.innerHTML = 'MESA loaded <span style="color: #c9b8f0; font-weight: 700; margin-left: 2px;">✓</span>';
    }
    if (_capsEl) {
      const _caps = [];
      if (_driverName) _caps.push(`Mesa name: ${_driverName}`);
      if (d.driverVersion) _caps.push(`v${d.driverVersion}`);
      if (d.deviceName) _caps.push(d.deviceName);
      _caps.push(`Cache ${totalMb}`);
      _capsEl.innerHTML = _caps.map(c => `<div class="silk-badge-cap">${escapeHtml(c)}</div>`).join('');
    }
    }

    if (state.dxApis) currentDxApis = state.dxApis;
    currentAntiCheatByGameId = state.antiCheatByGameId || {};


    if (state.artworkAvailability) currentArtworkAvailability = state.artworkAvailability;
    if (state.communityImports) currentImports = state.communityImports;
    // Backend A completion + counts. The legacy single-backend fields, if
    // present, are old App binaries reporting Backend A only; treat them
    // as Backend A so a mid-upgrade UI still displays correctly.
    const _completedAGames = Array.isArray(state.fossilizeReplayCompletedGamesBackendA)
      ? state.fossilizeReplayCompletedGamesBackendA
      : (Array.isArray(state.fossilizeReplayCompletedGames) ? state.fossilizeReplayCompletedGames : null);
    if (_completedAGames) {
      const completedIdsA = new Set(_completedAGames);
      for (const id of Object.keys(completedFossilizeReplayA)) {
        if (!completedIdsA.has(id)) {
          delete completedFossilizeReplayA[id];
          delete completedFossilizeReplayCountsA[id];
        }
      }
      for (const id of completedIdsA) completedFossilizeReplayA[id] = true;
    }
    const _countsA = state.fossilizeReplayPipelineCountsBackendA || state.fossilizeReplayPipelineCounts;
    if (_countsA) {
      for (const [id, count] of Object.entries(_countsA)) {
        completedFossilizeReplayCountsA[id] = Math.max(0, Number(count) || 0);
      }
    }
    const _lifetimeA = state.fossilizeReplayLifetimePipelineCountsBackendA || state.fossilizeReplayLifetimePipelineCounts;
    if (_lifetimeA) {
      for (const [id, count] of Object.entries(_lifetimeA)) {
        completedFossilizeReplayLifetimeCountsA[id] = Math.max(0, Number(count) || 0);
      }
    }

    // Backend B completion + counts. No legacy fallback: Backend B is new,
    // so its absence means "no Backend B completion" not "no data yet".
    if (Array.isArray(state.fossilizeReplayCompletedGamesBackendB)) {
      const completedIdsB = new Set(state.fossilizeReplayCompletedGamesBackendB);
      for (const id of Object.keys(completedFossilizeReplayB)) {
        if (!completedIdsB.has(id)) {
          delete completedFossilizeReplayB[id];
          delete completedFossilizeReplayCountsB[id];
        }
      }
      for (const id of completedIdsB) completedFossilizeReplayB[id] = true;
    }
    if (state.fossilizeReplayPipelineCountsBackendB) {
      for (const [id, count] of Object.entries(state.fossilizeReplayPipelineCountsBackendB)) {
        completedFossilizeReplayCountsB[id] = Math.max(0, Number(count) || 0);
      }
    }
    if (state.fossilizeReplayLifetimePipelineCountsBackendB) {
      for (const [id, count] of Object.entries(state.fossilizeReplayLifetimePipelineCountsBackendB)) {
        completedFossilizeReplayLifetimeCountsB[id] = Math.max(0, Number(count) || 0);
      }
    }
    if (state.fossilizeEstimates && typeof state.fossilizeEstimates === 'object') {
      window._fossilizePipelineProfiles =
        window._fossilizePipelineProfiles || Object.create(null);
      for (const [gameId, est] of Object.entries(state.fossilizeEstimates)) {
        if (!est || typeof est !== 'object') continue;
        // Persisted estimate shape (PascalCase from C# JsonSerializer):
        // { ArchiveFound, ProbeComplete, Accepted, PipelineRecords,
        //   ArchiveCount, ScanLocation, Archives[] }.
        const accepted = est.Accepted === true || est.accepted === true;
        const pipelineRecords = Number(est.PipelineRecords ?? est.pipelineRecords ?? 0);
        const archiveCount = Number(est.ArchiveCount ?? est.archiveCount ?? 0);
        const scanLocation = String(est.ScanLocation ?? est.scanLocation ?? '');
        const rawArchives = Array.isArray(est.Archives) ? est.Archives
                          : Array.isArray(est.archives) ? est.archives : [];
        const archives = rawArchives.map(a => ({
          available: a?.Available === true || a?.available === true,
          accepted: a?.Accepted === true || a?.accepted === true,
          pipelineRecords: Number(a?.PipelineRecords ?? a?.pipelineRecords ?? 0),
          fileLength: Number(a?.FileLength ?? a?.fileLength ?? 0),
          note: a?.Note ?? a?.note ?? '',
          archivePath: a?.ArchivePath ?? a?.archivePath ?? '',
          scanLocation: a?.ScanLocation ?? a?.scanLocation ?? ''
        }));
        const existing = window._fossilizePipelineProfiles[gameId];
        const existingAccepted = existing && existing.accepted === true;
        // Persisted accepted beats nothing; persisted rejected does not
        // downgrade an already-accepted entry.
        if (accepted || !existingAccepted) {
          window._fossilizePipelineProfiles[gameId] = {
            hasProfile: archiveCount > 0,
            records: pipelineRecords,
            accepted,
            location: scanLocation,
            detailedProfile: false,
            probeComplete: est.ProbeComplete === true || est.probeComplete === true,
            archiveCount,
            archives
          };
        }
      }
    }

    if (state.games) {
      currentGames = state.games;
      for (const g of currentGames) {
        const prev = recentProgress[g.id];
        const isCached = g.state === 1 || g.state === 'Cached';
    if (prev && prev.isComplete && !prev.failed && !isCached) {
      delete recentProgress[g.id];
    }
      }
      renderGames();
    }
  }

  const recentProgress = {};
  const recentReplayProgress = {};
  const recentReplayBackendProgressA = Object.create(null);
  const recentReplayBackendProgressB = Object.create(null);
  // Aggregate Prepare Vulkan result is separate from backend completion state.
  // It survives card re-renders without conflating the two replay backends.
  const recentPrepareVulkanResult = Object.create(null);
  const prepareVulkanResultTimers = Object.create(null);
  // True from unified preparation start until its aggregate completion.
  // Backend A finishing does not mean Backend B has finished.
  const prepareVulkanPending = Object.create(null);
  // null = not yet determined; false = Backend B is not applicable; true = applicable.
  const prepareVulkanBackendBApplicable = Object.create(null);
  function clearPrepareVulkanResult(gameId) {
    if (prepareVulkanResultTimers[gameId] !== undefined) {
      clearTimeout(prepareVulkanResultTimers[gameId]);
      delete prepareVulkanResultTimers[gameId];
    }
    delete recentPrepareVulkanResult[gameId];
  }
  // Backend-specific completion maps. Backend A (isolated SilkyShaders cache)
  // and Backend B (Steam shadercache) warm different destinations; one
  // completing says nothing about the other. Never union these to decide
  // whether a replay can skip. The aggregate overview in updateCacheActivity
  // computes its own combined figure for display only.
  const completedFossilizeReplayA = Object.create(null);
  const completedFossilizeReplayB = Object.create(null);
  const completedFossilizeReplayCountsA = Object.create(null);
  const completedFossilizeReplayCountsB = Object.create(null);
  const completedFossilizeReplayLifetimeCountsA = Object.create(null);
  const completedFossilizeReplayLifetimeCountsB = Object.create(null);
  const recentRecording = {};
  const recentFossilize = {};

  // Per-game "user engaged this session" flag. Ticked by ▶ Launch (any
  // path through launchGameNow, including Launch Anyway) and
  // ✨ Even smoother / Prepare & Play (compileGame). Cleared on app
  // restart by design — a fresh scan shows clean cards until the user
  // actually does something with a game. Stats rows (Entries:,
  // Recorded Pipelines:) gate on isEngaged(g).
  const engagedAt = {};
  function markEngaged(id) {
    if (!id || engagedAt[id]) return;
    engagedAt[id] = true;
  }
  // anti-cheat card: an anti-cheat game with no recorder installed cannot
  // produce recorded pipelines, so 'Recorded Pipelines: 0 / ~N 0%' and the
  // empty shaders-size-line are noise and should be hidden. If the user
  // force-installs the recorder on such a game, both stay visible so the
  // counts reflect what the recorder is actually doing.
  function shouldHideRecordedRow(g) {
    // recorded-row also hides for non-recordable APIs.
    // Non-DX12 games can't be recorded (recorder is a d3d12.dll proxy),
    // so 'Recorded Pipelines: 0 / ~N · 0%' and the Entries line are
    // permanently noise. Hide the same way the recorder button is
    // hidden by the non-DX12 recorder patch. Unknown stays visible
    // because Unknown might genuinely be D3D12 and the user can try.
    const _apiName = getGameApiLabel(g);
    const _isRecordable = _apiName === 'D3D12' || _apiName === 'Both' || _apiName === 'Unknown';
    if (!_isRecordable) return true;
    // User disabled recording on this game: the recorded-pipeline row and
    // the entry-count line communicate nothing actionable, so hide them.
    // The recorder button remains visible so the user can re-enable.
    if (g.recorderInstalled !== true) return true;
    const ac = currentAntiCheatByGameId && currentAntiCheatByGameId[g.id];
    if (!ac) return false;
    return g.recorderInstalled !== true;
  }

  function isEngaged(g) {
    // Persistent truth: a real cache on disk means the user has meaningfully
    // engaged with this game before — always show stats for it.
    if (g.cacheSizeBytes > 0 || g.lastCompiledAt) return true;
    // Session-scoped: user clicked Play or Even smoother this session.
    return !!engagedAt[g.id];
  }

  function computeEtaSeconds(p) {
    if (!p.startTime || p.isComplete || p.percentage <= 5 || p.percentage >= 98) return null;
    const elapsed = (Date.now() - p.startTime) / 1000;
    if (elapsed < 3) return null;
    const fractionDone = p.percentage / 100;
    if (fractionDone <= 0) return null;
    const totalEstimate = elapsed / fractionDone;
    const remaining = totalEstimate - elapsed;
    if (remaining < 0 || remaining > 7200) return null;
    return remaining;
  }

  function formatEta(seconds) {
    if (seconds < 60) return `~${Math.ceil(seconds)}s left`;
    if (seconds < 3600) return `~${Math.ceil(seconds / 60)}m left`;
    return `~${(seconds / 3600).toFixed(1)}h left`;
  }

  function applyProgressToCard(card, p) {
    const pBox = card.querySelector('.progress-box');
    const pFill = card.querySelector('.progress-fill');
    const pText = card.querySelector('.progress-text');
    const pStatus = card.querySelector('.status-pill');
    const btn = card.querySelector('.compile-btn');

    const prepareResult = recentPrepareVulkanResult[p.gameId];
    if (prepareResult) {
      const resultColor = prepareResult.tone === 'green'
        ? '#3fb950'
        : prepareResult.tone === 'orange' ? '#d29922' : '#f85149';
      pBox.style.display = 'flex';
      pFill.style.width = '100%';
      pFill.style.background = resultColor;
      pFill.style.boxShadow = 'none';
      pText.innerHTML = '';
      const resultSpan = document.createElement('span');
      resultSpan.style.cssText = `flex: 1; min-width: 0; color: ${resultColor}; font-weight: 650;`;
      resultSpan.textContent = prepareResult.message;
      pText.appendChild(resultSpan);
      const resultNote = card.querySelector('.fossilize-result-note');
      if (resultNote) resultNote.remove();

      if (pStatus) {
        pStatus.className = 'status-pill status-uncompiled';
        pStatus.innerText = prepareResult.tone === 'red' ? 'Action Needed' : 'Preparation Complete';
      }
      if (btn) btn.disabled = false;
      card.querySelectorAll('.bake-toggle').forEach(el => el.classList.remove('is-disabled'));
      const resultCheckbox = card.querySelector('.bake-checkbox');
      if (resultCheckbox) resultCheckbox.disabled = false;
      const resultRecorderButton = card.querySelector('button[onclick*="toggleRecorder"]');
      if (resultRecorderButton) resultRecorderButton.disabled = false;
      card.querySelectorAll('button.btn-danger').forEach(el => el.disabled = false);
      return;
    }

    pBox.style.display = 'flex';
    const fossilize = p.fossilize || recentFossilize[p.gameId];
    if (p.fossilize) recentFossilize[p.gameId] = p.fossilize;
    const fossilizeActive = p.progressKind === 'fossilize' && fossilize && !['complete', 'failed'].includes(fossilize.stage);
    const fossilizeFinished = p.progressKind === 'fossilize' && fossilize && fossilize.stage === 'complete';
    const fossilizeFailed = p.progressKind === 'fossilize' && fossilize && fossilize.stage === 'failed';
    const progressPct = fossilizeActive ? Number(fossilize.percentage || 0) : Number(p.percentage || 0);
    pFill.style.width = `${Math.max(0, Math.min(100, progressPct))}%`;
    const actionColor = p.failed || (p.progressKind === 'fossilize-only' && fossilize && fossilize.success === false)
      ? '#f85149'
      : (p.isComplete ? (p.progressKind === 'fossilize-only' ? '#3fb950' : (p.cacheVerified === false ? '#d29922' : '#3fb950')) : '');
    // Replay percentage has its own timeline; never calculate a D3D ETA from it.
    const isReplayProgress = p.progressKind === 'fossilize' || p.progressKind === 'fossilize-only';
    const isReplayRunning = isReplayProgress && !p.isComplete && !(fossilize && ['complete', 'failed'].includes(fossilize.stage));
    const eta = isReplayProgress ? null : computeEtaSeconds(p);
    const rightLabel = p.isComplete
      ? (p.progressKind === 'fossilize-only' ? (p.failed ? '✗ Preparation Failed' : '✓ Preparation Complete') : (p.failed ? '✗ Failed' : '✓ Done'))
      : (fossilizeActive ? `${Math.round(progressPct)}%`
        : fossilizeFinished ? '✓ Vulkan prepared'
        : fossilizeFailed ? '✗ Vulkan preparation failed'
        : (eta ? `${p.percentage}% · ${formatEta(eta)}` : `${p.percentage}%`));
    pText.innerHTML = '';
    const leftSpan = document.createElement('span');
    leftSpan.style.cssText = 'flex: 1; min-width: 0; overflow-wrap: anywhere;' + (actionColor ? ` color: ${actionColor};` : '');
    if (isReplayRunning) {
      leftSpan.textContent = p.backend === 'b' ? 'Steam Vulkan' : 'Preparing Vulkan';
    } else {
      leftSpan.textContent = p.currentAction || '';
    }
    const rightSpan = document.createElement('span');
    rightSpan.style.cssText = 'white-space: nowrap; flex-shrink: 0; font-weight: 600;' + (actionColor ? ` color: ${actionColor};` : '');
    rightSpan.textContent = rightLabel;
    pText.appendChild(leftSpan);
    pText.appendChild(rightSpan);

    // Keep backend diagnostics out of the game card. Remove any note left by
    // an earlier render, including after the replay reaches a terminal stage.
    const fossilizeNote = card.querySelector('.fossilize-result-note');
    if (fossilizeNote) fossilizeNote.remove();

    if (p.isComplete) {
      if (btn) btn.disabled = false;
      // Re-enable toggle, record, and clear-cache when compile finishes.
      card.querySelectorAll('.bake-toggle').forEach(el => el.classList.remove('is-disabled'));
      const _chkDone = card.querySelector('.bake-checkbox');
      if (_chkDone) _chkDone.disabled = false;
      const _recBtnDone = card.querySelector('button[onclick*="toggleRecorder"]');
      if (_recBtnDone) _recBtnDone.disabled = false;
      card.querySelectorAll('button.btn-danger').forEach(el => el.disabled = false);
      // No btn.innerText override — renderGames decides the label from
      // current game state on the next updateState. Fixes 'Smoothen'
      // sticking after successful compile while onclick already said Launch.
      if (p.progressKind === 'fossilize-only') {
        if (p.failed || (fossilize && fossilize.success === false)) {
          pStatus.className = 'status-pill status-uncompiled';
          pStatus.innerText = 'Preparation Failed';
        } else {
          // Vulkan replay creates driver pipelines, but does not verify the
          // separate D3D/Proton shader cache.
          pStatus.className = 'status-pill status-uncompiled';
          pStatus.innerText = 'Preparation Complete';
        }
      } else if (p.failed) {
        pStatus.className = 'status-pill status-uncompiled';
    pStatus.innerText = 'Action Needed';
      } else if (p.cacheVerified === false) {
        pStatus.className = 'status-pill status-uncompiled';
    pStatus.innerText = "Couldn't Confirm";
      } else {
        pStatus.className = 'status-pill status-cached';
    pStatus.innerText = 'Cache Installed';
      }
    } else {
      pStatus.className = 'status-pill status-compiling';
    pStatus.innerText = isReplayRunning ? (p.backend === 'b' ? 'Steam Vulkan' : 'Preparing Vulkan') : 'Compiling...';
    if (btn) btn.disabled = true;
    // Disable toggle, record, and clear-cache during compile.
    card.querySelectorAll('.bake-toggle').forEach(el => el.classList.add('is-disabled'));
      const _chkComp = card.querySelector('.bake-checkbox');
      if (_chkComp) _chkComp.disabled = true;
      const _recBtnComp = card.querySelector('button[onclick*="toggleRecorder"]');
      if (_recBtnComp) _recBtnComp.disabled = true;
      card.querySelectorAll('button.btn-danger').forEach(el => el.disabled = true);
    }
  }

  function updateProgress(p) {
    const id = p.gameId;
    const isReplay = p.progressKind === 'fossilize' || p.progressKind === 'fossilize-only';

    if (p.fossilize) recentFossilize[id] = p.fossilize;

    if (isReplay) {
      const previousReplay = recentReplayProgress[id];
      if (!p.startTime) p.startTime = previousReplay?.startTime || Date.now();
      // Preserve the optimistic backend tag across real progress messages.
      // The backend's progress payload has no backend field (it can't: the
      // wrapper tries B first, then A on the same token), so the tag comes
      // from whichever button the user clicked. If neither backend was
      // manually clicked (auto-exit), the tag stays null and the ◐ marker
      // is omitted — honest about not knowing.
      if (previousReplay && previousReplay.backend && !p.backend) {
        p.backend = previousReplay.backend;
      }
      if (p.backend === 'a') recentReplayBackendProgressA[id] = p;
      else if (p.backend === 'b') recentReplayBackendProgressB[id] = p;

      recentReplayProgress[id] = p;

      // Hide successful replay feedback after 1.5 seconds. Keep the
      // backend completion records and all compiled cache data untouched.
      const replaySucceeded =
        !p.failed &&
        !(p.fossilize && (
          p.fossilize.stage === 'failed' ||
          p.fossilize.success === false
        )) &&
        (p.isComplete || (p.fossilize && p.fossilize.stage === 'complete'));

      const backendStageFinished =
        p.isComplete ||
        (p.fossilize && ['complete', 'failed'].includes(p.fossilize.stage));

      if (prepareVulkanPending[id] && backendStageFinished) {
        // Backend A can finish before Backend B starts. Treat this as an
        // intermediate backend result; the aggregate event is authoritative.
        p.isComplete = false;
        p.failed = false;
        p.currentAction = 'Preparing Vulkan...';

        if (p.fossilize) {
          p.fossilize = {
            ...p.fossilize,
            stage: 'running',
            success: null,
            error: null,
            message: 'Preparing Vulkan...'
          };
        }
      }

      if (replaySucceeded && !prepareVulkanPending[id]) {
        const finishedReplay = p;
        setTimeout(() => {
          // A newer replay for this game must never be cleared by this timer.
          if (recentReplayProgress[id] !== finishedReplay) return;

          delete recentReplayProgress[id];

          const finishedCard = document.getElementById(`game-${id}`);
          if (finishedCard &&
              !recentProgress[id] &&
              !recentPrepareVulkanResult[id]) {
            const finishedBox = finishedCard.querySelector('.progress-box');
            const finishedFill = finishedCard.querySelector('.progress-fill');
            const finishedText = finishedCard.querySelector('.progress-text');

            if (finishedText) finishedText.textContent = '';
            if (finishedFill) finishedFill.style.width = '0%';
            if (finishedBox) finishedBox.style.display = 'none';
          }

          updateSectionStats();
          updateCacheActivity();
        }, 1500);
      }

      // Standalone replay shares the backend compile lock with D3D work,
      // so no D3D compilation can be active alongside this replay. Discard
      // any stale D3D progress record so it cannot suppress replay updates.
      if (recentProgress[id]) {
        delete recentProgress[id];
      }

      updateSectionStats();
      updateCacheActivity();

      const card = document.getElementById(`game-${id}`);
      if (!card) return;

      // A live or completed D3D result owns the card. Replay-only progress
      // is displayed only when there is no D3D progress record.
      if (!recentProgress[id]) {
        applyProgressToCard(card, p);
      }

      if (p.isComplete && recentRecording[id] && !recentProgress[id]) {
        applyRecordingToCard(card, recentRecording[id]);
      }
      return;
    }

    const prev = recentProgress[id];
    if (p.percentage === 0 && !p.isComplete) {
      p.startTime = Date.now();
    } else if (prev && prev.startTime) {
      p.startTime = prev.startTime;
    } else if (!p.startTime) {
      p.startTime = Date.now();
    }

    recentProgress[id] = p;
    updateSectionStats();
    updateCacheActivity();

    const card = document.getElementById(`game-${id}`);
    if (!card) return;

    applyProgressToCard(card, p);
    if (p.isComplete && recentRecording[id]) {
      applyRecordingToCard(card, recentRecording[id]);
    }
  }

  // Phase 2: minimal status shell for a running game with no recording snapshot yet.
  // Reuses the existing progress-box DOM so no new visual element is introduced.
  function applyRecorderStatusOnly(card, gameId) {
    const pBox = card.querySelector('.progress-box');
    const pFill = card.querySelector('.progress-fill');
    const pText = card.querySelector('.progress-text');
    if (!pBox || !pFill || !pText) return;
    const progress = recentProgress[gameId];
    const replay = recentReplayProgress[gameId];
    if ((progress && !progress.isComplete) ||
        (replay && replay.progressKind === 'fossilize' &&
         !replay.isComplete && replay.fossilize &&
         !['complete', 'failed'].includes(replay.fossilize.stage))) return;
    const status = currentRecorderStatus[gameId];
    if (!status) return;

    const game = (currentGames || []).find(g => g.id === gameId);
    // A d3d12.dll proxy cannot record a native ELF or a non-D3D12 game. The
    // anti-cheat flag is an additional reason not to INSTALL the recorder;
    // it is not a reason to display recorder status on a card where the
    // recorder was never applicable. Eligibility alone is the gate.
    if (!isD3D12RecorderEligible(game)) return;
    pBox.style.display = 'flex';
    pBox.classList.remove('recording-active', 'recording-finished');
    pFill.style.width = '0%';
    pText.innerHTML = '';
    const leftSpan = document.createElement('span');
    leftSpan.style.cssText = 'flex: 1; min-width: 0; overflow-wrap: anywhere; color: var(--text-muted);';
    const _fossilize = currentFossilizeSnapshot[gameId];
    let _leftLabel = 'Recorder status';
    if (status.antiCheatDetected && _fossilize && typeof _fossilize.count === 'number') {
      _leftLabel = _fossilize.count > 0
        ? _fossilize.count.toLocaleString() + ' pipelines in game cache'
        : 'No cached pipelines detected yet';
    }
    leftSpan.textContent = _leftLabel;
    const rightSpan = document.createElement('span');
    let statusLabel = '';
    let statusColor = '#bc8cff';
    if (status.antiCheatDetected) {
      statusLabel = '⚠ Recording unavailable · ' + (status.antiCheatName || 'anti-cheat') + ' detected';
      statusColor = 'var(--red)';
      if (_fossilize && _fossilize.checkedAt) {
        try {
          const _t = new Date(_fossilize.checkedAt);
          if (!isNaN(_t.getTime())) {
            const _mins = Math.max(0, Math.floor((Date.now() - _t.getTime()) / 60000));
            const _ago = _mins < 1 ? 'just now' : (_mins < 60 ? _mins + 'm ago' : Math.floor(_mins / 60) + 'h ago');
            statusTitle = 'Count from the last Steam foz probe · last checked ' + _ago + '.';
          }
        } catch (_e) { }
      }
    } else if (status.isInstalled === false) {
      statusLabel = 'Recorder not installed';
      statusColor = '#bc8cff';
    } else {
      statusLabel = '○ Waiting for new elements';
      statusColor = '#d29922';
    }
    rightSpan.style.cssText = 'white-space: nowrap; flex-shrink: 0; font-weight: 650; color: ' + statusColor + ';';
    rightSpan.textContent = statusLabel;
    pText.appendChild(leftSpan);
    pText.appendChild(rightSpan);
  }

  function applyRecordingToCard(card, r) {
    const pBox = card.querySelector('.progress-box');
    const pFill = card.querySelector('.progress-fill');
    const pText = card.querySelector('.progress-text');
    if (!pBox || !pFill || !pText) return;
    const progress = recentProgress[r.gameId];
    const replay = recentReplayProgress[r.gameId];
    if ((progress && !progress.isComplete) ||
        (replay && replay.progressKind === 'fossilize' &&
         !replay.isComplete && replay.fossilize &&
         !['complete', 'failed'].includes(replay.fossilize.stage))) return;

    const game = (currentGames || []).find(g => g.id === r.gameId);
    const recorderEligible = isD3D12RecorderEligible(game);

    pBox.style.display = 'flex';
    pBox.classList.remove('recording-active', 'recording-finished');

    if (r.captureActivity === true) {
      pBox.classList.add('recording-active');
    } else if (recorderEligible && r.isRecording === false) {
      pBox.classList.add('recording-finished');
    }
    pFill.style.width = '100%';

    pText.innerHTML = '';
    const leftSpan = document.createElement('span');
    leftSpan.style.cssText = 'flex: 1; min-width: 0; overflow-wrap: anywhere; color: var(--text-main);';
    leftSpan.textContent =
    Number(r.uniquePipelines || 0).toLocaleString() + ' unique pipelines · ' +
    Number(r.newCreationEvents || 0).toLocaleString() + ' new / ' +
    Number(r.knownCreationEvents || 0).toLocaleString() + ' known recorder events · ' +
    'Size ' + formatBytes((Number(r.databaseBytes) || 0) + (Number(r.csvBytes) || 0));

    const rightSpan = document.createElement('span');
    const captureObserved = r.captureActivity === true;
    const recorderAvailable = r.isRecording === true;
    // Phase 2: status overrides the fallback wording but never activity. A positive
    // anti-cheat detection or a missing proxy is shown before the 'waiting' state,
    // because 'waiting' implies recording is available.
    const status = currentRecorderStatus[r.gameId];
    const antiCheatDetected = status && status.antiCheatDetected === true;
    const antiCheatName = status ? status.antiCheatName : null;
    const recorderInstalled = status ? status.isInstalled === true : null;
    let statusLabel = '';
    let statusTitle = '';
    let statusColor = '#bc8cff';
    if (captureObserved) {
      statusLabel = '● NEW ELEMENTS OBSERVED';
      statusTitle = 'SilkyShaders observed the recorder event count increase since the previous update.';
      statusColor = 'var(--red)';
    } else if (antiCheatDetected) {
      statusLabel = '⚠ Recording unavailable · ' + (antiCheatName || 'anti-cheat') + ' detected';
      statusTitle = 'SilkyShaders does not install its recorder next to games with anti-cheat.';
      statusColor = 'var(--red)';
    } else if (recorderEligible && recorderInstalled === false) {
      statusLabel = 'Recorder not installed';
      statusTitle = 'The recorder is not installed in this game folder. Install it from the card to capture new pipelines.';
      statusColor = '#bc8cff';
    } else if (recorderEligible && recorderAvailable) {
      statusLabel = '○ Waiting for new elements';
      statusTitle = 'The game is running and the recorder is installed, but no new recorder events have been observed in this interval.';
      statusColor = '#d29922';
    } else if (recorderEligible && r.isRecording === false) {
      statusLabel = 'Recording session ended';
      statusTitle = 'The game recording session has ended.';
      statusColor = '#bc8cff';
    }
    rightSpan.style.cssText = 'white-space: nowrap; flex-shrink: 0; font-weight: 650; color: ' + statusColor + ';';
    rightSpan.textContent = statusLabel;
    rightSpan.title = statusTitle;
    pText.appendChild(leftSpan);
    pText.appendChild(rightSpan);
  }

  function updateRecording(r) {
    const previous = recentRecording[r.gameId];
    const previousEvents = previous
      ? Number(previous.newCreationEvents || 0)
      : null;
    const currentEvents = Number(r.newCreationEvents || 0);

    // isRecording currently means game-running + recorder-installed.
    // Confirm capture only when the external recorder's event count grows.
    const observedNewElements = previousEvents !== null
      && currentEvents > previousEvents;

    recentRecording[r.gameId] = {
      ...(previous || {}),
      ...r,
      captureActivity: observedNewElements
    };

    const card = document.getElementById('game-' + r.gameId);
    if (!card) return;
    const progress = recentProgress[r.gameId];
    const replay = recentReplayProgress[r.gameId];
    if ((progress && !progress.isComplete) ||
        (replay && replay.progressKind === 'fossilize' &&
         !replay.isComplete && replay.fossilize &&
         !['complete', 'failed'].includes(replay.fossilize.stage))) return;
    applyRecordingToCard(card, recentRecording[r.gameId]);
  }

  function formatRelativeTime(iso) {
    if (!iso) return 'Never';
    try {
      const then = new Date(iso).getTime();
      if (isNaN(then)) return 'Never';
    const diffSec = Math.max(0, Math.floor((Date.now() - then) / 1000));
      if (diffSec < 60) return 'just now';
    if (diffSec < 3600) return Math.floor(diffSec / 60) + ' min ago';
    if (diffSec < 86400) return Math.floor(diffSec / 3600) + ' hr ago';
    if (diffSec < 604800) return Math.floor(diffSec / 86400) + ' day' + (Math.floor(diffSec / 86400) === 1 ? '' : 's') + ' ago';
    if (diffSec < 2592000) return Math.floor(diffSec / 604800) + ' week' + (Math.floor(diffSec / 604800) === 1 ? '' : 's') + ' ago';
    return Math.floor(diffSec / 2592000) + ' month' + (Math.floor(diffSec / 2592000) === 1 ? '' : 's') + ' ago';
    } catch { return 'Never'; }
  }

  function estimateCompileMinutes(shaderCount, deepOn) {
    if (!shaderCount || shaderCount < 100) return null;
    const threads = Math.max(2, navigator.hardwareConcurrency || 8);
    const baseMinutes = shaderCount / 4500 * (8 / threads);
    const multiplier = deepOn ? 2.3 : 1.0;
    return Math.max(1, Math.round(baseMinutes * multiplier));
  }

  function getEngineName(code) {
    const engines = ['Unknown', 'UnrealEngine4', 'UnrealEngine5', 'Unity', 'RedEngine', 'FromSoftware', 'ReEngine', 'Northlight', 'DirectX12', 'DirectX11', 'Dagor', 'IW 9.0 Unified Engine'];
    return typeof code === 'number' ? (engines[code] || 'DirectX') : code;
  }

  function recorderButtonHtml(g, isCardPlaying) {
    // native Linux UI: a D3D12 d3d12.dll proxy cannot hook native Vulkan or
    // OpenGL. The recorder is structurally inapplicable here, not merely
    // 'unknown' — show a disabled N/A with an explanatory tooltip so the
    // user doesn't click a button that would fail at RecorderManager.Install.
    if (isNativeGame(g)) {
      const _api = getGameApiLabel(g);
      const _apiHint = _api === 'Unknown' ? '' : ' (' + _api + ')';
      return `<button class="btn-secondary" disabled style="padding: 7px 12px; font-size: 12px; opacity: 0.5; cursor: not-allowed;" title="The D3D12 recorder intercepts DirectX 12 calls under Proton. Native Linux games${_apiHint} use Vulkan or OpenGL directly and cannot be recorded by SilkyShaders.">⏺ N/A (native)</button>`;
    }
    // hide recorder button for non-DX12 APIs: the D3D12 recorder cannot
    // hook D3D11, D3D10, D3D9, or Vulkan games. Hiding the button entirely
    // is cleaner than showing a disabled one, because it removes the
    // implication that the recorder is available-but-off. The recorder
    // install guard in Program.cs (toggleApi is D3D11/D3D10/Vulkan) still
    // refuses Install for these, but a recorder installed before the game
    // was correctly classified as non-DX12 would otherwise show ⏺ Rec(On)
    // — the stale-install case that produced Rec(On) on DiRT 3.
    const apiName = getGameApiLabel(g);
    const isUnknown = apiName === 'Unknown';
    const isRecordable = apiName === 'D3D12' || apiName === 'Both' || isUnknown;
    if (!isRecordable) {
      const _acName = currentAntiCheatByGameId && currentAntiCheatByGameId[g.id];
      const _acNote = _acName
        ? `<div style="color: #f85149; font-size: 10.5px; line-height: 1.25; margin-top: 3px; font-weight: 600;" title="Anti-cheat detected. SilkyShaders refuses to install its recorder next to games with anti-cheat.">⚠ ${escapeHtml(_acName)} detected</div>`
        : '';
      return `<span style="font-size: 11px; color: var(--text-muted); padding: 4px 2px;" title="The SilkyShaders recorder hooks DirectX 12 only. This game uses ${escapeHtml(apiName)}, so recording is unavailable.">⏺ Not recordable (${escapeHtml(apiName)})</span>${_acNote}`;
    }

    const label = g.recorderInstalled ? '⏺ Rec(On)' : (isUnknown ? '⏺ ?' : '⏺ Rec');
    const borderStyle = g.recorderInstalled ? 'border-color: #3fb950; color: #3fb950; background: rgba(35, 134, 54, 0.18);'
    : isUnknown ? 'border-color: #d29922; color: #e3b341;'
    : '';
    const tooltip = isUnknown
    ? 'The D3D API could not be detected from the game files (this is common for Unity DX12 games, which only import d3d11.dll at the PE level, and for games that load d3d12.dll at runtime). Clicking will re-detect via the backend; if the game truly runs DX12, recording proceeds normally.'
    : 'Record mode: a d3d12.dll next to the game records every pipeline it creates while you play, so the next compile covers exactly what the game uses';

    const _acName = currentAntiCheatByGameId && currentAntiCheatByGameId[g.id];
    const _acWarning = _acName
      ? `<div style="color: #f85149; font-size: 10.5px; line-height: 1.25; margin-top: 3px; font-weight: 600;" title="SilkyShaders refuses to install the recorder next to games protected by anti-cheat: a d3d12.dll there would be visible to the anti-cheat and could get the account banned.">⚠ Recording disabled — ${escapeHtml(_acName)} detected. Enabling this could get your account banned.</div>`
      : '';
    return `<button class="btn-secondary" style="padding: 7px 12px; font-size: 12px; ${borderStyle}" ${isCardPlaying ? 'disabled' : ''} onclick="toggleRecorder('${g.id}')" title="${tooltip}">${label}</button>${_acWarning}`;
  }

  // Wrap toggleRecorder so the Playing badge cannot get stuck on a Rec
  // toggle. The wrapper:
  //   1. Marks the game as toggle-in-flight (T2 suppresses transient
  //      running-state:true during the toggle).
  //   2. Calls the original toggleRecorder.
  //   3. Posts force-clear-running so the backend returns the real state
  //      (a false if the game is not running, a refusal if it genuinely is).
  //   4. Clears the in-flight marker.
  // The wrapper is installed by renaming the original function if it exists.
  // If the file has no toggleRecorder yet (rare; the card always renders
  // one), the wrapper is a no-op passthrough.
  (function installToggleRecorderWrapper() {
    const _orig = window.toggleRecorder;
    if (typeof _orig !== 'function' || _orig.__wrappedBySilkyRecToggle) {
      // Fall through: no original to wrap. Card onclick will resolve to
      // window.toggleRecorder (undefined) which was already the state
      // before this script; nothing regresses.
      return;
    }
    const wrapped = function(gameId) {
      recorderToggleInFlight[gameId] = true;
      try { post({ action: 'debug-log', message: '[toggle-rec] begin ' + gameId }); } catch {}
      try {
        return _orig.apply(this, arguments);
      } finally {
        // Schedule the follow-up so the original's post() has time to reach
        // the backend and start Install/Uninstall. 150ms is enough for the
        // IPC hop; it does not wait for the toggle to finish, so the UI
        // stays responsive during the multi-second ExeDir walk.
        setTimeout(function() {
          try {
            post({ action: 'force-clear-running', gameId });
            post({ action: 'debug-log', message: '[toggle-rec] posted force-clear-running for ' + gameId });
          } catch (e) {
            try { post({ action: 'debug-log', message: '[toggle-rec] force-clear-running post failed: ' + (e && e.message ? e.message : e) }); } catch {}
          }
          // Clear the in-flight marker after a grace window. The backend's
          // reply (game-running-state:false or :true, or an error) will
          // arrive within this window in the normal case; if it does not,
          // we stop suppressing so a later genuine true is not lost.
          setTimeout(function() {
            delete recorderToggleInFlight[gameId];
            try { post({ action: 'debug-log', message: '[toggle-rec] cleared in-flight ' + gameId }); } catch {}
          }, 3000);
        }, 150);
      }
    };
    wrapped.__wrappedBySilkyRecToggle = true;
    window.toggleRecorder = wrapped;
  })();


  function loadArtworkForVisible() {
    document.querySelectorAll('img.card-artwork[data-gameid]').forEach(img => {
      const id = img.dataset.gameid;
      if (!id || img.src) return;
      if (artworkCache[id]) {
        img.src = artworkCache[id];
        img.classList.add('loaded');
        return;
      }
      post({ action: 'get-artwork', gameId: id });
    });
  }

  function updateSectionStats() {
    const el = document.getElementById('section-stats');
    if (!el) return;
    const games = currentGames || [];
    if (games.length === 0) { el.innerText = ''; return; }
    let cachedCount = 0;
    let totalBytes = 0;
    for (const g of games) {
      if (g.state === 1 || g.state === 'Cached') {
        cachedCount++;
        totalBytes += g.cacheSizeBytes || 0;
      }
    }
    const sizeLabel = totalBytes > 0 ? ' \u00b7 ' + formatBytes(totalBytes) : '';
    const countLabel = cachedCount + (cachedCount === 1 ? ' game cached' : ' games cached');
    // G: persistent status line — show any in-progress warming alongside the cached count
    const activeWarming = Object.entries(recentProgress || {}).filter(([, p]) => p && !p.isComplete);
    const activeReplay = Object.entries(recentReplayProgress || {}).filter(([id, p]) =>
      p && p.progressKind === 'fossilize' && !p.isComplete &&
      p.fossilize && !['complete', 'failed'].includes(p.fossilize.stage) &&
      !(recentProgress[id] && !recentProgress[id].isComplete)
    );
    const activeJobs = [...activeWarming, ...activeReplay];
    if (activeJobs.length > 0) {
      const [firstId, firstP] = activeJobs[0];
      const firstGame = games.find(g => g.id === firstId);
      const name = firstGame ? firstGame.name : 'game';
    const pct = Math.round((firstP.progressKind === 'fossilize' && firstP.fossilize ? firstP.fossilize.percentage : firstP.percentage) || 0);
    let warmingLabel = (firstP.progressKind === 'fossilize' ? 'Preparing Vulkan for ' : 'Warming ') + name + ' (' + pct + '%)';
    if (activeJobs.length > 1) warmingLabel += ' +' + (activeJobs.length - 1);
    el.innerText = warmingLabel + ' \u00b7 ' + countLabel + sizeLabel;
    } else {
      el.innerText = countLabel + sizeLabel;
    }
    updateOverridesCount();
    updateCacheActivity();
  }

  function updateCacheActivity() {
    const games = currentGames || [];
    const cached = games.filter(g => g.state === 1 || g.state === 'Cached');
    const needs = games.filter(g => gameNeedsAction(g));
    const bytes = cached.reduce((sum, g) => sum + (Number(g.cacheSizeBytes) || 0), 0);
    const cachedEl = document.getElementById('activity-cached-count');
    const sizeEl = document.getElementById('activity-cache-size');
    const needsEl = document.getElementById('activity-needs-count');
    const latestEl = document.getElementById('activity-latest');
    const liveDot = document.getElementById('activity-live-dot');
    const liveLabel = document.getElementById('activity-live-label');
    if (cachedEl) cachedEl.textContent = cached.length.toLocaleString();
    if (sizeEl) sizeEl.textContent = formatBytes(bytes);
    if (needsEl) needsEl.textContent = needs.length.toLocaleString();

    const activeWarming = Object.entries(recentProgress || {}).filter(([, p]) => p && !p.isComplete);
    const activeReplay = Object.entries(recentReplayProgress || {}).filter(([id, p]) =>
      p && p.progressKind === 'fossilize' && !p.isComplete &&
      p.fossilize && !['complete', 'failed'].includes(p.fossilize.stage) &&
      !(recentProgress[id] && !recentProgress[id].isComplete)
    );
    const active = [...activeWarming, ...activeReplay];
    if (batchState) {
      if (liveDot) liveDot.classList.remove('idle');
      if (liveLabel) liveLabel.textContent = 'Compilation in progress';
    if (latestEl) {
      const done = batchState.completed + batchState.failed;
      const total = batchState.total || 0;
      const name = batchState.currentGameName || 'Preparing shader cache';
    latestEl.textContent = `${name} · ${done} of ${total} games completed`;
    }
    return;
    }
    if (active.length > 0) {
      const [gameId, progress] = active[0];
      const game = games.find(g => g.id === gameId);
      if (liveDot) liveDot.classList.remove('idle');
      const isVulkanReplay = progress.progressKind === 'fossilize';
      const activePct = isVulkanReplay && progress.fossilize ? progress.fossilize.percentage : progress.percentage;
      if (liveLabel) liveLabel.textContent = isVulkanReplay ? 'Preparing Vulkan' : 'Warming shaders';
    if (latestEl) latestEl.textContent = `${game ? game.name : 'Game'} · ${Math.round(activePct || 0)}% complete${active.length > 1 ? ` · +${active.length - 1} more` : ''}`;
    return;
    }
    let latest = null;
    let latestTime = 0;
    for (const game of games) {
      const timestamp = game.lastCompiledAt ? Date.parse(game.lastCompiledAt) : NaN;
      if (Number.isFinite(timestamp) && timestamp > latestTime) { latest = game; latestTime = timestamp; }
    }
    if (liveDot) liveDot.classList.add('idle');
    if (liveLabel) liveLabel.textContent = 'Latest cache activity';
    if (latestEl) latestEl.textContent = latest
      ? `${latest.name} · compiled ${formatRelativeTime(latest.lastCompiledAt)}`
      : (games.length ? 'No completed shader compilation recorded yet' : 'Waiting for library scan…');
  }

  // Aggregate completion count for the overview metric only. Never use the
  // union to decide whether a backend can skip replay: each backend checks
  // its own completion map (via the backend, not the UI) before running.
  function aggregateCompletedGameCount() {
    const set = new Set();
    for (const id of Object.keys(completedFossilizeReplayA)) set.add(id);
    for (const id of Object.keys(completedFossilizeReplayB)) set.add(id);
    return set.size;
  }

  function renderGames() {
    try {
      localStorage.setItem('shaderless.filter.launcher', activeLauncherFilter);
      localStorage.setItem('shaderless.filter.needsCompile', onlyNeedsCompileFilter ? '1' : '0');
      localStorage.setItem('shaderless.filter.search', searchQuery);
    } catch {}
    const grid = document.getElementById('game-grid');
    if (!currentGames || currentGames.length === 0) {
      updateFilterBarUI(0);
      grid.innerHTML = '<div style="color: var(--text-muted); padding: 20px;">No games detected in Steam, Heroic, or Lutris libraries. Click <strong>🩺 Diagnose</strong> above to inspect library paths.</div>';
    return;
    }

    const filteredGames = getFilteredGames();
    updateFilterBarUI(filteredGames.length);

    if (filteredGames.length === 0) {
      grid.innerHTML = `
      <div style="grid-column: 1 / -1; background: var(--card-bg); border: 1px dashed var(--card-border); border-radius: 10px; padding: 28px; display: flex; flex-direction: column; align-items: center; gap: 12px; color: var(--text-muted);">
      <div>No installed games match your current filter${searchQuery ? ` ("<strong>${escapeHtml(searchQuery)}</strong>")` : ''}.</div>
      <button class="btn-secondary" style="font-size: 12px; padding: 6px 14px;" onclick="resetAllFilters()">✕ Reset Filters</button>
      </div>
      `;
      return;
    }

    grid.innerHTML = filteredGames.map(g => {
      const isFreshCompile = (g.state === 0 || g.state === 'NeedsCompilation');
      const explicitMode = (currentSettings.deepBakeModePerGame || {})[g.id];
      const legacyFast = (currentSettings.fastCompileGameIds || []).includes(g.id);
      const globalDefault = currentSettings.globalDeepBakeDefault || 'deep';
    const hasDeepOverride = !!explicitMode;
    const disabledAutoRecordIds = currentSettings.disabledAutoRecordGameIds || [];
    const hasRecordOverride = disabledAutoRecordIds.includes(g.id);
    const deepOn = explicitMode === 'deep' ? true
    : explicitMode === 'normal' ? false
    : legacyFast ? false
    : globalDefault !== 'normal';
    const isCached = g.state === 1 || g.state === 'Cached';
    const isStale = g.state === 2 || g.state === 'Outdated';
    const hasNewRecording = (g.newRecordedPsos || 0) > 0;
    let compileBtnVisible = false, compileBtnText = '', compileBtnEvenSmoother = false, compileBtnIsLaunch = false;
    // native Linux UI: prefer the GameInfo-level API label so a native
    // Vulkan game shows '⚡ Vulkan' instead of '⚡ Unknown'. Windows games
    // hit the same map as before via getGameApiLabel's fallback.
    const detectedApi = getGameApiLabel(g);
    // Deep Bake adds D3D12 blend-state variants only; native Vulkan/OpenGL
    // therefore show the 'no Deep variants' badge, same as D3D11-family games.
    const isD3D11Family = detectedApi === 'D3D11' || detectedApi === 'D3D10' || detectedApi === 'D3D9' || detectedApi === 'Vulkan' || detectedApi === 'OpenGL';
    if (isCached && hasNewRecording && !currentSettings.autoCompileOnExit) {
      // Recording produced new pipelines since last compile: invite recompile
      compileBtnVisible = true;
      compileBtnText = '✨ Even smoother';
    compileBtnEvenSmoother = true;
    } else if (isFreshCompile) {
      // Never compiled (or cache deleted): offer Launch with a compile prompt
      compileBtnVisible = true;
      compileBtnText = '▶ Launch';
    compileBtnIsLaunch = true;
    } else if (isStale) {
      // Cache invalid (driver / Proton update / truncated): Launch re-prompts
      compileBtnVisible = true;
      compileBtnText = '▶ Launch';
    compileBtnIsLaunch = true;
    } else {
      // Cached, nothing new to compile — still offer Launch.
      // openLaunchModal fires it immediately with no prompt.
      compileBtnVisible = true;
      compileBtnText = '▶ Launch';
    compileBtnIsLaunch = true;
    }
    // Only actual game-running/launch state controls the Play button.
    // Recorder enabled/disabled state is independent of whether the game runs.
    const launchPending = launchPendingState[g.id];
    const isCardPlaying = g.playing === true || g.isPlaying === true
    || currentRunningGames[g.id] === true
    || (launchPending && launchPending.state === 'playing');
    if (isCardPlaying) {
      compileBtnVisible = true;
      compileBtnText = '✓ Playing';
    compileBtnIsLaunch = false;
    compileBtnEvenSmoother = false;
    } else if (launchPending) {
      compileBtnVisible = true;
      compileBtnText = getLaunchButtonText(launchPending);
      compileBtnIsLaunch = false;
      compileBtnEvenSmoother = false;
    }
    let statusClass = isCached ? 'status-cached' : (isStale ? 'status-stale' : 'status-uncompiled');
    let statusLabel = isCached
    ? (g.newRecordedPsos > 0 ? `Cached (+${g.newRecordedPsos.toLocaleString()} new)` : 'Cached (Ready)')
    : (isStale
    ? (g.staleReason === 'cache truncated'
    ? 'Stale (>2 GB Truncated)'
    : (g.staleReason ? `Stale (${g.staleReason})` : 'Stale'))
    : 'Needs Pre-Compilation');
    let statusTitle = g.staleReason === 'cache truncated'
    ? 'Legacy single-file NVIDIA cache hit NVIDIA\'s ~2 GB limit. Click Re-Compile once to split into multi-part cache files.'
    : '';
    const sourceBadge = g.source === 0 || g.source === 'Steam' ? 'badge-steam' : (g.source === 1 || g.source === 'Heroic' ? 'badge-heroic' : 'badge-lutris');
    const baseSourceName = g.source === 0 || g.source === 'Steam' ? 'Steam' : (g.source === 1 || g.source === 'Heroic' ? 'Heroic' : 'Lutris');
    const sourceName = g.isFlatpak ? `${baseSourceName} (Flatpak)` : baseSourceName;
    const engineLabel = getEngineName(g.engine);
    const cacheSizeLabel = formatBytes(g.cacheSizeBytes);
    const newRecBadge = g.newRecordedPsos > 0 ? ` <span style="color: #d29922;">(+${g.newRecordedPsos.toLocaleString()} new)</span>` : '';
    const fossilizeProfileState =
      (window._fossilizePipelineProfiles || {})[g.id] || null;
    const fossilizePipelineRecords =
      Number(fossilizeProfileState?.records || 0);

    const hasAcceptedArchiveSubset =
      Array.isArray(fossilizeProfileState?.archives)
        ? fossilizeProfileState.archives.some(a =>
            a?.available === true &&
            a?.accepted === true &&
            Number(a?.pipelineRecords || 0) > 0 &&
            Number(a?.fileLength || 0) > 0)
        : fossilizeProfileState?.accepted === true;

    const hasFossilizeEstimate =
      hasAcceptedArchiveSubset && fossilizePipelineRecords > 0;

    // Native Vulkan games must not inherit DirectX cache readiness.
    // If Steam Backend B applicability has not been reported this session,
    // show an unknown state rather than incorrectly claiming ready or missing.
    if (isNativeVulkan(g)) {
      const _vkAComplete = !!completedFossilizeReplayA[g.id];
      const _vkSteamGame = g.source === 0 || g.source === 'Steam';
      const _vkBApplicability = prepareVulkanBackendBApplicable[g.id];
      const _vkBComplete =
        !_vkSteamGame
        || _vkBApplicability === false
        || !!completedFossilizeReplayB[g.id];

      if (!hasFossilizeEstimate) {
        statusClass = 'status-uncompiled';
        statusLabel = 'No Accepted Vulkan Archives';
        statusTitle = 'No accepted Fossilize archive set is currently available.';
      } else if (_vkAComplete && _vkBComplete) {
        statusClass = 'status-cached';
        statusLabel = 'Vulkan Ready';
        statusTitle = 'Vulkan pipeline preparation completed for the accepted archive set.';
      } else if (_vkAComplete && _vkSteamGame && _vkBApplicability == null
                 && !completedFossilizeReplayB[g.id]) {
        statusClass = 'status-stale';
        statusLabel = 'Vulkan Status Unknown';
        statusTitle = 'Backend B applicability has not been confirmed in this session.';
      } else {
        statusClass = 'status-uncompiled';
        statusLabel = 'Needs Vulkan Pre-Compilation';
        statusTitle = 'Accepted Vulkan archives are available but preparation is incomplete.';
      }
    }

    const fossilizeArchiveCount =
      Number(fossilizeProfileState?.archiveCount || 0);
    const fossilizeArchiveDetails = Array.isArray(fossilizeProfileState?.archives)
    ? fossilizeProfileState.archives.map((a, index) => {
        const archivePath = a.archivePath || a.scanLocation || 'unknown path';
        const archiveStatus = a.accepted === true ? 'ACCEPTED' : 'REJECTED';
        const archiveNote = a.note || 'No archive note supplied';
        return `Archive ${index + 1}: ${archiveStatus} · ${Number(a.pipelineRecords || 0).toLocaleString()} records · ${Number(a.fileLength || 0).toLocaleString()} bytes · ${archivePath} · ${archiveNote}`;
      }).join(' | ')
    : '';
  const estimatedCount = Math.max(
      g.totalShadersEstimated || 0,
      hasFossilizeEstimate ? fossilizePipelineRecords : 0
    );
    const recordedCount = g.recordedPsos || 0;
    const newRecorded = Math.max(0, (g.newRecordedPsos || 0));
    // compiledShadersCount comes from GameManager after each compile; it is
    // the count actually present in the on-disk cache. Defensive fallback to
    // PascalCase in case the JSON serializer doesn't camel-case.
    const compiledCount = g.compiledShadersCount ?? g.CompiledShadersCount ?? 0;
    // Effective total = best estimate of the game's true pipeline count.
    // - Before any compile: fall back to the static archive estimate.
    // - After a compile: use the actual planned count (compiledShadersCount)
    //   plus any new recordings not yet warmed (pipelines the last compile
    //   missed but the current scan knows exist). Never drops below the
    //   static estimate in case it was right and compiledCount is low.
    const effectiveTotal = Math.max(compiledCount + newRecorded, estimatedCount);
    // Coverage is measured against the initial Deep Bake baseline (~172k entries for
    // Witcher 3), not the current cache total (~238k). The current total includes
    // recording-expanded entries, making coverage look ~1.4x smaller than it should.
    // Back-compute the baseline from the observed Even-smoother expansion factor
    // (~1.38x observed: 172k -> 238k = 1.386). Approximate by design; when a game has
    // never had an Even smoother recompile, `compiledCount` IS the baseline and the
    // back-computed value under-estimates by ~28%, giving slightly higher coverage %.
    // Fall back to the static estimate if the back-computed value is somehow smaller.
    // Coverage is measured in the same units on both sides: pipelines / pipelines.
    // recordedCount comes from recording.db (raw pipeline records). estimatedCount
    // comes from GameEngineDetector.Detect() (per-engine pipeline estimate; e.g.
    // REDengine = 8,500, UE5 = 14,000). Comparing pipelines to pipeline-estimates
    // gives a meaningful "% of the game's pipeline space recorded" figure.
    //
    // An earlier version compared pipelines (recordedCount) to ENTRIES (compiledCount
    // adjusted by an observed expansion ratio) — mixing units produced a "1%" figure
    // that was arithmetically correct but semantically meaningless. This version
    // uses only pipeline-unit quantities for both numerator and denominator.
    const _initialCompileApprox = estimatedCount > 0 ? estimatedCount : 0;
    const coveragePct = _initialCompileApprox > 0 ? Math.min(100, Math.round(recordedCount / _initialCompileApprox * 100)) : 0;
    // Estimate-exceeded detection: recorded pipelines above the initial
    // Deep Bake baseline (static engine estimate). The bar stays capped at
    // 100%, but the "N / M+" denominator and "+X%" suffix communicate how
    // far past the estimate the recordings have gone.
    const estimateExceeded = _initialCompileApprox > 0 && recordedCount > _initialCompileApprox;
    const overflowPct = estimateExceeded
    ? Math.round((recordedCount - _initialCompileApprox) / _initialCompileApprox * 100)
    : 0;
    const compiledPct = effectiveTotal > 0 ? Math.min(100, Math.round(compiledCount / effectiveTotal * 100)) : 0;
    const coverageColor = recordedCount === 0 ? 'color: var(--text-muted);' : (coveragePct >= 75 ? 'color: #3fb950;' : (coveragePct >= 50 ? 'color: #b0cc4a;' : 'color: #d29922;'));
    const compiledColor = compiledCount === 0 ? 'color: var(--text-muted);' : (compiledPct >= 75 ? 'color: #3fb950;' : (compiledPct >= 50 ? 'color: #b0cc4a;' : 'color: #d29922;'));
    // Status suffix on the Compiled Pipelines row, aligned with the launch
    // button: "N pending" when new recordings exist that aren't in the cache
    // yet, "✓ up to date" otherwise. Clearer than a % that always rounds to
    // 100% when the game is fully compiled, or to 100% again when the
    // pending delta is <1% of total.
    const compiledStatusLabel = newRecorded > 0
    ? { text: `· ${newRecorded.toLocaleString()} pending`, color: '#d29922' }
    : compiledCount > 0
    ? { text: '· ✓ up to date', color: 'var(--text-main)' }
    : { text: '', color: 'inherit' };
    // Coverage bar reflects recording progress (recorded / effectiveTotal).
    const coverageBarGradient = coveragePct >= 75
    ? 'linear-gradient(90deg, #b7a2e8, #8d75c7)'
    : coveragePct >= 50
    ? 'linear-gradient(90deg, #b0cc4a, #c0d94a)'
    : recordedCount > 0
    ? 'linear-gradient(90deg, #d29922, #e3b341)'
    : 'linear-gradient(90deg, #388bfd, #a371f7)';
    const fileCount = g.cachedFilesCount || 0;
    const lastCompiledRelative = formatRelativeTime(g.lastCompiledAt);
    const lastCompiledColor = !g.lastCompiledAt ? 'color: var(--text-muted);' : (isCached ? 'color: #3fb950;' : (isStale ? 'color: #d29922;' : ''));
    const hasBeenCompiled = (g.cacheSizeBytes > 0) || !!g.lastCompiledAt;
    // The estimated compile time is only meaningful for the Compile button.
    // The Launch button (▶ Launch) opens the modal or launches directly, it
    // does not compile. Attaching the D3D compile estimate to it was wrong:
    // for native Vulkan games the estimate describes a D3D compile that does
    // not apply; for D3D games the Launch button asks the modal, it does not
    // itself compile. Restrict the tooltip to non-Launch buttons.
    const compileEstimateTitleAttr = (!compileBtnIsLaunch && isFreshCompile && estimatedCount > 100) ? (() => { const m = estimateCompileMinutes(estimatedCount, deepOn); return m ? ` title="Estimated compile time: ~${m} min${deepOn ? ' (Deep Bake)' : ''}"` : ''; })() : '';

    return `
    <div class="game-card" id="game-${g.id}">
    <div class="card-top">
    ${currentArtworkAvailability[g.id] === true ? `<img class="card-artwork" data-gameid="${g.id}" alt="">` : ''}
    <div class="card-top-text">
    <div class="game-title">${g.name}</div>
    <div class="badges">
    <span class="badge ${sourceBadge}">${sourceName}</span>
    <span class="badge badge-engine">${engineLabel}</span>
    </div>
    <div class="card-actions compact-top-row" style="justify-content: flex-start; margin-top: 14px; margin-bottom: 0;">
    ${recordedCount > 0 ? `<button class="btn-secondary" onclick="exportRecording('${g.id}')" title="Export this game's recording.db as a shareable .shaderless bundle (SHA-512 integrity, sidecar .sha512 written)">📤 Export</button>` : ''}
    <button class="btn-secondary" onclick="openGameDiagnostic('${g.id}')" title="Inspect this game's cache and prefix state">🔍 Check</button>
            ${g.cacheSizeBytes > 0 ? `<button class="btn-danger" ${isCardPlaying ? 'disabled' : ''} onclick="clearGameCache('${g.id}', '${g.name.replace(/'/g, "\\'")}')" title="Delete compiled shader cache on disk for this game">🗑️ Clear</button>` : ''}
    </div>
    </div>
    <div class="status-badge-group">
    <div class="status-pill ${statusClass}"${statusTitle ? ` title="${escapeHtml(statusTitle)}"` : ''}>${statusLabel}</div>
    ${(statusLabel === 'Needs Vulkan Pre-Compilation' || statusLabel === 'Vulkan Status Unknown') && hasFossilizeEstimate ? (() => {
      const _busy = isReplayBusy(g.id)
        || isCardPlaying
        || (recentProgress[g.id] && !recentProgress[g.id].isComplete);

      if (_busy) {
        return `<div style="margin-top: 7px; font-size: 11px; color: var(--text-muted); text-align: center;" role="status">⏳ Preparing Vulkan…</div>`;
      }

      return `<button class="btn-secondary" style="margin-top: 7px; padding: 7px 11px; font-size: 11px;"
         ${isCardPlaying ? 'disabled' : ''}
         onclick="prepareVulkan('${g.id}')"
         title="Run Backend A, followed by Backend B when applicable. Wait for both stages to finish.">
         ▶ Prepare Vulkan
       </button>`;
    })() : ''}
    ${(completedFossilizeReplayA[g.id] || completedFossilizeReplayB[g.id])
      && fossilizeProfileState
      && (Number(fossilizeProfileState?.records || 0) === 0
          || (Array.isArray(fossilizeProfileState?.archives)
              && fossilizeProfileState.archives.some(a => a?.available === false)))
      ? `<button class="btn-danger" style="margin-top: 7px; padding: 7px 11px; font-size: 11px;"
           ${isCardPlaying ? 'disabled' : ''}
           onclick="resetVulkanState('${g.id}', '${escapeHtml(g.name).replace(/'/g, "\\\\'")}')"
           title="Clear SilkyShaders' persisted Vulkan state for this game: completion records, estimate, profile cache, and the driver caches SilkyShaders wrote. Steam's own .foz archives are NOT deleted. Everything is backed up first.">
           ⟲ Reset Vulkan
         </button>`
      : ''}
    ${hasBeenCompiled ? `<span class="status-compiled-inline" title="${compiledCount.toLocaleString()} unique cache entries in the GPU driver cache. Each pipeline your game creates expands into ~50-70 entries here: the pipeline itself, its shader stages, bytecode blobs, blend/raster/RT variants, middleware shaders, and root signatures. Recording 1,000 pipelines typically adds ~60,000 entries. Both numbers are correct — they measure different things.">${compiledCount.toLocaleString()} entries<span style="color: ${compiledStatusLabel.color};">${compiledStatusLabel.text}</span></span>` : ''}
    </div>
    </div>


    ${(isEngaged(g) && !shouldHideRecordedRow(g)) ? `<div class="meta-row recorded-row">
      <span>Recorded Pipelines:</span>
      <div class="recorded-value-group">
      <strong>${recordedCount.toLocaleString()}${hasBeenCompiled ? ` / ~${_initialCompileApprox.toLocaleString()}${estimateExceeded ? `<span style="color: #d29922;" title="Recorded pipelines exceed the static engine estimate (~${_initialCompileApprox.toLocaleString()}). The estimate is a floor, not a ceiling.">+</span>` : ''}` : ''}${newRecBadge}</strong>
      ${hasBeenCompiled ? `<div class="coverage-bar-inline"><span class="coverage-pct" style="${coverageColor}" title="Recorded pipelines as % of the initial Deep Bake baseline (~${_initialCompileApprox.toLocaleString()} entries). Bar grows as you play and record more of the game's shaders.">${coveragePct}%${estimateExceeded && overflowPct >= 1 ? `<span style="color: #d29922; margin-left: 4px;" title="Recorded pipelines exceed the ~${_initialCompileApprox.toLocaleString()} estimate by ${overflowPct}% (${(recordedCount - _initialCompileApprox).toLocaleString()} more). The coverage bar caps at 100%.">+${overflowPct}%</span>` : ''}</span><div class="coverage-bar-track"><div class="coverage-bar-fill" style="width: ${coveragePct}%; background: ${coverageBarGradient};"></div></div></div>` : `<span style="margin-left: 6px;">· ${coveragePct}%${estimateExceeded && overflowPct >= 1 ? `<span style="color: #d29922; margin-left: 4px;" title="Recorded pipelines exceed the ~${_initialCompileApprox.toLocaleString()} estimate by ${overflowPct}%.">+${overflowPct}%</span>` : ''}</span>`}
      </div>
      </div>` : ''}

      ${fossilizeProfileState ? `<div class="meta-row"><span>Vulkan archives:</span><strong>${fossilizePipelineRecords > 0 ? `${hasFossilizeEstimate ? '~' : ''}${fossilizePipelineRecords.toLocaleString()} unique records${fossilizeArchiveCount > 1 ? ` · ${fossilizeArchiveCount} archives` : ''}${hasFossilizeEstimate ? '' : ' · not used'}${completedFossilizeReplayB[g.id] ? ` · ${Number(completedFossilizeReplayCountsB[g.id] || 0).toLocaleString()} compiled this run (Steam)` : ''}${completedFossilizeReplayB[g.id] || Number(completedFossilizeReplayLifetimeCountsB[g.id] || 0) > 0 ? ` · ${Number(completedFossilizeReplayLifetimeCountsB[g.id] || 0).toLocaleString()} total compiled (Steam)` : ''}${completedFossilizeReplayA[g.id] ? ` · ${Number(completedFossilizeReplayCountsA[g.id] || 0).toLocaleString()} compiled this run (isolated)` : ''}${completedFossilizeReplayA[g.id] || Number(completedFossilizeReplayLifetimeCountsA[g.id] || 0) > 0 ? ` · ${Number(completedFossilizeReplayLifetimeCountsA[g.id] || 0).toLocaleString()} total compiled (isolated)` : ''}` : 'No usable pipeline records'}</strong></div>` : ''}
      ${hasBeenCompiled ? `
        <div class="meta-row">
        <span>Cache:</span>
        <strong>${cacheSizeLabel}</strong>
        </div>

        <div class="meta-row">
        <span>Last compiled:</span>
        <strong>${lastCompiledRelative}</strong>
        </div>` : ''}

        ${g.compileNote && (isCached || isStale) && !currentSettings.autoCompileOnExit ? `
          <div class="meta-row" style="grid-template-columns: 1fr; color: #d29922; font-size: 12px; line-height: 1.4;" title="${escapeHtml(g.compileNote)}">
          <span>⚠ ${escapeHtml(g.compileNote)}</span>
          </div>` : ''}

          <div class="progress-box">
          <div class="progress-track"><div class="progress-fill"></div></div>
          <div class="progress-text"><span>Initializing...</span><span>0%</span></div>
          </div>

          <div class="card-actions" style="display: flex; gap: 8px; justify-content: space-between; align-items: center; flex-wrap: wrap;">
          <div style="display: flex; flex-direction: column; align-items: flex-start; gap: 6px; min-width: 0;">
          ${(isEngaged(g) && !shouldHideRecordedRow(g)) ? `<div class="shaders-size-line" style="margin-top: 0;" title="${hasFossilizeEstimate ? 'Fossilize-informed lower bound combined with the engine estimate and compiled workload.' : 'Best estimate from the engine or actual planned count after a compile.'}">
            <span>Entries:</span>
            <strong>~${(effectiveTotal || 5000).toLocaleString()}/${cacheSizeLabel}</strong>

            ${(currentImports[g.id] && currentImports[g.id].count > 0) ? `<span class="shaders-imports" style="color: #3fb950; font-size: 10.5px; font-family: ui-monospace, SFMono-Regular, \"SF Mono\", Menlo, Consolas, monospace;" title="${currentImports[g.id].count} community import${currentImports[g.id].count === 1 ? '' : 's'} (last ${formatRelativeTime(currentImports[g.id].lastAtUtc)})">· 📥 ${currentImports[g.id].count}</span>` : ''}
            </div>` : ''}
            </div>
            <div style="display: flex; gap: 6px; align-items: center; flex-wrap: wrap;">
            <span style="display: inline-flex; align-items: center; gap: 4px;">
            ${recorderButtonHtml(g, isCardPlaying)}
            ${hasRecordOverride ? `<button class="recorder-clear-override" onclick="clearRecorderOverride('${g.id}', event)" title="Pinned OFF for this game. Click × to follow the global Auto-Record default (currently ${currentSettings.autoRecordAllGames ? 'ON' : 'OFF'}).">×</button>` : ''}
            </span>
            ${compileBtnVisible ? `
              <div class="compile-controls${isD3D11Family ? ' has-badge' : ''}${launchPendingState[g.id] ? ' launch-pending' : ''}">
              <span class="bake-toggle bake-toggle-na" title="This game runs on ${escapeHtml(detectedApi)} — Deep Bake's extra shader variants only apply to DirectX 12 games. Both settings behave identically here.">
              <span>⚡ ${escapeHtml(detectedApi)}</span>
              <span style="font-size: 10.5px; opacity: 0.7; font-weight: 500;">no Deep variants</span>
              </span>
              <label class="bake-toggle ${deepOn ? 'is-on' : ''}${isCardPlaying ? ' is-disabled' : ''}" id="bake-${g.id}" title="${deepOn ? 'Deep Bake is ON. It compiles extra shader variants for maximum coverage — first compile takes about 2× longer, but drops to nearly normal speed after you record a play session.' : 'Normal mode. Compiles only what we\'re sure about: fastest compile, smallest cache. Some effects may stutter on first launch if the game uses blends we didn\'t pre-compile. Flip to Deep for maximum coverage.'}">
              <input type="checkbox" class="bake-checkbox" onchange="toggleDeepCompile('${g.id}', this.checked)" ${deepOn ? 'checked' : ''}${isCardPlaying ? ' disabled' : ''}>
              <span class="bake-label-off">⚡ normal</span>
              <span class="bake-label-on">🔥 Deep</span>
              <span class="toggle-switch toggle-switch-sm">
              <span class="toggle-slider"></span>
              </span>
              </label>
              ${hasDeepOverride ? `<button class="bake-clear-override" title="Pinned to this setting. Click to follow the global default (currently ${globalDefault === 'normal' ? 'normal' : 'Deep'})." onclick="clearDeepOverride('${g.id}', event)">×</button>` : ''}
              ${(!hasFossilizeEstimate && fossilizeProfileState && fossilizeProfileState.hasProfile) ? `<button class="btn-secondary" style="padding: 7px 10px; font-size: 11px; opacity: 0.55;" disabled title="${escapeHtml(fossilizeProfileState.note || 'The Vulkan archives are not accepted yet, so compilation is unavailable.')}">▶ Compile Vulkan</button>` : ''}
              <button class="compile-btn${compileBtnEvenSmoother ? ' is-even-smoother' : ''}"${(recentProgress[g.id] && !recentProgress[g.id].isComplete) || launchPendingState[g.id] || isCardPlaying || isReplayBusy(g.id) ? ' disabled' : ''}${compileEstimateTitleAttr} onclick="${compileBtnIsLaunch ? 'openLaunchModal' : 'compileGame'}('${g.id}')">${compileBtnText}</button>
              </div>` : ''}
              </div>
              </div>
              </div>
              `;
    }).join('');

    loadArtworkForVisible();

    for (const id of Object.keys(recentProgress)) {
      const card = document.getElementById(`game-${id}`);
      if (!card) continue;
      const _g = (currentGames || []).find(x => x.id === id);
      const _p = recentProgress[id];
      // Post-compile ready state: game is cached with no new recordings.
      // Fresh render already shows the correct action (▶ Launch). Clearing
      // recentProgress here prevents the 'Smoothen' text from sticking.
      const _isReady = _g && (_g.state === 1 || _g.state === 'Cached') && !((_g.newRecordedPsos || 0) > 0);
      if (_p.isComplete && !_p.failed && _isReady) {
        delete recentProgress[id];
        continue;
      }
      applyProgressToCard(card, _p);
    }

    // Restore replay-only progress after a card re-render. A D3D progress
    // record takes precedence and retains any Fossilize result note it carries.
    for (const id of Object.keys(recentReplayProgress)) {
      const card = document.getElementById(`game-${id}`);
      if (!card) continue;
      const d3d = recentProgress[id];
      // A stale or completed D3D record must not suppress an in-flight replay.
      if (d3d && !d3d.isComplete) continue;
      applyProgressToCard(card, recentReplayProgress[id]);
    }

    for (const id of Object.keys(recentRecording)) {
      const card = document.getElementById('game-' + id);
      if (!card) continue;
      const _rg = (currentGames || []).find(x => x.id === id);
      const _rReady = _rg && (_rg.state === 1 || _rg.state === 'Cached') && !((_rg.newRecordedPsos || 0) > 0);
      const _rProgress = recentProgress[id];
      const _rProgressDone = !_rProgress || _rProgress.isComplete;
      if (_rProgressDone && _rReady) {
        // Card is cached with nothing new to compile — hide the recording
        // metrics line. Useful during the session and right after; once
        // the compile completes the state line is cleaner.
        delete recentRecording[id];
        continue;
      }
      if (_rProgressDone) {
        applyRecordingToCard(card, recentRecording[id]);
      }
    }

    updateSectionStats();
  }

  // Set up bidirectional bridge
  let bridgeReady = false;
  let stateReceived = false;
  const origUpdateState = updateState;
  updateState = function(state) {
    stateReceived = true;
    origUpdateState(state);
  };
  function setupBridge() {
    if (window.external && window.external.receiveMessage) {
      window.external.receiveMessage(onMessage);
      bridgeReady = true;
      scanGames();
    } else {
      setTimeout(setupBridge, 30);
    }
  }
  setupBridge();

  // Safety fallback: if state hasn't arrived yet, request it again
  const retryInterval = setInterval(() => {
    if (!stateReceived) {
      scanGames();
    } else {
      clearInterval(retryInterval);
    }
  }, 1500);
  </script>
  </body>
  </html>
  """;
}
