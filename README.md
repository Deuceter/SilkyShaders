<h1 align="center">SilkyShaders</h1>

> **Reduce shader compilation stutter in your Steam, Heroic and Lutris games on Linux.**\
> Analyse game shader data, prepare graphics pipelines and compile shader workloads ahead of gameplay.

**SilkyShaders is an independent Linux project based on [Shaderless](https://github.com/cyberps96/Shaderless), the Linux port of [SCSKiller](https://github.com/BlueHeisenberg/SCSKiller).**

The project retains the original SCSKiller and Shaderless technical foundations and attributions while developing its own Linux-focused features and workflows.

SilkyShaders is not affiliated with or endorsed by the Shaderless or SCSKiller authors, GPU manufacturers, graphics driver developers, Vulkan or Mesa developers, game developers or publishers.

<p align="center">
  <img src="assets/SilkyShadersMain.png" alt="SilkyShaders main window" width="100%">
</p>

## 🎮 Launch, Play, and Prepare

Your game session becomes part of the shader preparation workflow.

SilkyShaders lets you launch games directly from the app, automatically calling the relevant launcher — Steam, Heroic or Lutris — to start your selected title.
Once you finish playing, SilkyShaders can automatically process the pipeline data captured during your session and compile the recorded workloads, preparing them for future gameplay.
There's no need to manually revisit the game, track down recorded data or remember to start compilation yourself. Simply play as usual, finish your session, and let SilkyShaders take care of the preparation work.
Each session can contribute additional pipeline data, progressively expanding the workloads available for preparation.
Play now. Prepare automatically. Enjoy a smoother next session.

---

## What it does

Modern games can compile shaders and graphics pipelines while you play. New effects, materials, environments and other content can trigger compilation work that interrupts gameplay.

SilkyShaders helps move this work out of active gameplay. It analyses available game shader data and graphics pipeline caches, identifies workloads that can be prepared in advance, and uses supported preparation and compilation methods to build up reusable caches before you play.

Depending on the game and its graphics API, SilkyShaders can:
- **Discover your games:** Finds supported games installed through Steam, Heroic and Lutris, including their installation locations and compatibility data.
- **Analyse existing shader data:** Analyses game files using supported engine-specific readers.
- **Pipeline analysis:** Examines available pipeline data, including Steam's Fossilize archives where supported.
- **DirectX 12 recording:** Records pipeline creation during gameplay when recording is supported, capturing real pipeline-state information.
- **Compilation and replay:** Prepares shader and pipeline workloads using the available game data and Vulkan tooling.
- **AMD integration:** Designed and tested around AMD GPUs using Mesa RADV.
- **Cache management:** Tracks prepared data and manages SilkyShaders' associated cache files.

The preparation method depends on the game, engine, graphics API and available data. Some games can be analysed from their files alone; others need a recording session to capture pipeline information that cannot be reliably reconstructed.



https://github.com/user-attachments/assets/bb1b6a70-4c4e-4899-8c6b-d109b0dc5ca2





## AMD testing

SilkyShaders is developed and tested on AMD Radeon hardware using Mesa RADV.

<details>
<summary>Test environment</summary>

- GPU: AMD Radeon RX 7600 (Navi 33)
- Graphics driver: Mesa RADV
- Operating system: CachyOS / Arch Linux
- Graphics API: Vulkan
- Compatibility layer: Proton

</details>

Testing is primarily focused on Steam games. Heroic and Lutris game discovery and integration are also supported, although testing and compatibility coverage vary by launcher and game. The following examples document actual analysis and validation work, rather than assuming that every stage succeeds for every title.

| Game | Testing and observed results |
|---|---|
| **War Thunder** | Fossilize analysis identified approximately 213,122 unique records across two Vulkan archives. The game is Vulkan Ready. This run compiled 3,629 pipelines in the Steam cache and 2,022 in the isolated cache, bringing the respective totals to 392,119 and 228,153 compiled. |
| **Insurgency: Sandstorm** | Multi-archive Fossilize analysis identified 90,276 unique records across four archives. Archive 1 was accepted with 26,350 records. Archive 3 failed dependency validation, so the complete archive set was not used for replay. Recording is also blocked by Easy Anti-Cheat. |

These results demonstrate specific parts of the analysis and preparation workflow. They are not controlled benchmarks of frame-time or stutter reduction, and successful archive analysis does not automatically mean every pipeline has been compiled or reused by the game.

Testing and compatibility work are ongoing.

## System requirements

SilkyShaders is designed for Linux systems with Vulkan-capable graphics hardware. Steam and Proton provide its primary game-library workflow; Heroic and Lutris integrations are also supported, with varying compatibility and testing coverage.

- **Recommended minimum:** AMD GFX8 (GCN 3) or newer, such as Radeon RX 400/500 series or newer.
- Older GCN 1–2 GPUs may work with RADV, but are not part of the recommended hardware baseline and may require additional kernel configuration.

### Runtime requirements

- **Linux:** A supported 64-bit Linux distribution.
- **.NET 11:** Required application runtime for SilkyShaders. The planned AppImage will use a self-contained .NET deployment and include the required .NET runtime, so a separate system installation of .NET should not be necessary when using that package. System graphics drivers, Vulkan and other required platform libraries remain external dependencies.
- **AMD graphics:** Mesa with the RADV Vulkan driver is required for AMD GPUs.
- **Vulkan:** A working Vulkan installation and compatible graphics driver.
- **Steam and Proton:** Required for the primary Steam game-library workflow.

### Linux desktop dependencies

SilkyShaders is published as a self-contained .NET application, so a separate .NET runtime installation is not required.

However, its desktop interface uses [Photino](https://www.tryphotino.io/), which relies on the system's native GTK and WebKitGTK libraries on Linux. These desktop dependencies are **not bundled** with the application and must be installed through your distribution's package manager.

The primary requirements are:

- **WebKitGTK 4.1** — provides the embedded web rendering engine.
- **GTK 3** — provides the native application window and widgets.
- **GLib and related desktop libraries** — supporting components normally installed automatically as dependencies of GTK and WebKitGTK.
- **GStreamer libraries** — used by WebKitGTK for multimedia support and normally installed as package dependencies.

#### Installing the dependencies

Package names vary between distributions. The following are examples for common Linux distributions:

**Arch Linux / CachyOS**

```bash
sudo pacman -S --needed webkit2gtk-4.1 gtk3
```

**Debian / Ubuntu**

```bash
sudo apt install libwebkit2gtk-4.1-0 libgtk-3-0
```

**Fedora**

```bash
sudo dnf install webkit2gtk4.1 gtk3
```

If your distribution does not provide WebKitGTK 4.1, the required native runtime dependency may not be satisfied. Installing the older WebKitGTK 4.0 package is not a substitute.

The distribution's package manager should resolve the additional supporting libraries automatically.

> **Note:** These are runtime requirements for the published Linux application, not development dependencies. You do not need to install the .NET SDK to run the self-contained release.
### Graphics drivers

**AMD (primary development and testing target)**

- AMD Radeon graphics hardware.
- Mesa with the RADV Vulkan driver.
- A working Vulkan implementation provided by the system's Mesa installation.

SilkyShaders is primarily developed and tested using AMD GPUs with Mesa RADV.

**NVIDIA (untested)**

NVIDIA hardware may work where a compatible Vulkan driver is available, but NVIDIA support has not been comprehensively tested. Compatibility and preparation results may differ from the AMD RADV development environment.

**Other graphics hardware**

Other Vulkan-capable graphics hardware may work, but is currently outside the project's primary testing target.

> **Important:** Having a supported Vulkan driver does not guarantee that every game or preparation method will work. Compatibility also depends on the game's engine, graphics API, Proton configuration and available shader or pipeline data.

## How the pipeline preparation works

### Shader extraction

Supported engine readers inspect game files and identify shader data that can be used during preparation.

The available information varies by engine. Shader extraction does not always provide enough information to reconstruct the complete graphics pipeline.

### DirectX 12 recording

DirectX 12 games can create pipelines using state that is only known when the game requests them.

Recording captures pipeline creation information from supported games while they run. This gives SilkyShaders real pipeline-state data rather than relying entirely on reconstructed or inferred state.

Recording is particularly useful when game files contain shader data but do not expose enough information to build the corresponding pipelines.

## 🔴 IMPORTANT — ANTI-CHEAT SAFETY WARNING

Games with anti-cheat systems can impose restrictions on files and software that interact with the game process.

SilkyShaders attempts to detect games with known anti-cheat systems and disable the recording functionality when an anti-cheat-enabled game is identified. **This detection is not comprehensive and cannot guarantee that every anti-cheat system, protection mechanism or game-specific restriction will be recognised.** Recording may remain available even when its use is prohibited.

**Before launching a game, manually check its executable directory for the SilkyShaders recording DLL (`d3d12.dll`).** If you do not intend to use recording, or cannot confirm that its use is permitted by the game's rules and anti-cheat policy, **manually delete `d3d12.dll` from the game's executable directory before launching the game.** Do not rely solely on SilkyShaders' automatic anti-cheat detection or recording disablement to eliminate the risk.

SilkyShaders' recording functionality should only be used where it is explicitly permitted by the game's rules and anti-cheat policy.

**Use the recording functionality at your own risk.** You are responsible for ensuring that its use complies with the game's terms of service and anti-cheat requirements. SilkyShaders and its developers accept no responsibility for bans, suspensions, account restrictions or other penalties resulting from misuse of the recording functionality or violations of a game's rules.

**Do not use recording in online games if you are unsure whether the game's anti-cheat policy permits it.** When in doubt, do not record.

### Fossilize archive analysis

SilkyShaders can analyse Steam's Fossilize pipeline-cache archives.

Fossilize stores pipeline and shader information in archive files. SilkyShaders examines the available records and their dependencies to determine whether an archive can be used by its preparation workflow.

Multiple archives and dependency relationships matter: finding pipeline records does not guarantee that all required shader modules or related records are available.

Archive validation is therefore important. An archive that fails dependency validation must not be treated as a fully usable source.

### Vulkan and Mesa RADV

On AMD Linux systems, Vulkan work is handled through Mesa's RADV driver.

SilkyShaders prepares supported workloads for the driver's compilation and cache mechanisms. The result depends on the available pipeline information, driver behaviour and the game's own cache handling.

A prepared workload is not a guarantee that every future pipeline creation will be a cache hit. New content, different pipeline states and driver or game updates can still introduce compilation work.

## Game launcher support

Steam is the primary supported game-library integration for SilkyShaders and currently provides the most complete pipeline-analysis workflow.

In addition to locating games and their associated Proton data, Steam can provide access to **Fossilize pipeline-cache archives**. SilkyShaders can analyse these archives to identify recorded graphics and compute pipelines, inspect their dependencies and assess whether the available data is suitable for further preparation.

Fossilize archive analysis is a Steam-specific capability in the current implementation. Its availability and usefulness depend on the game, the archives it produces and whether their pipeline dependencies can be resolved successfully.

Other launchers and installation methods may support game discovery and other preparation features, but should not be assumed to provide the same Fossilize integration or have the same testing status.

## Installation

SilkyShaders is intended to be distributed as a standalone Linux AppImage, making installation straightforward without requiring users to build the project or install its development dependencies manually.

### AppImage (planned)

AppImage distribution is planned but is not yet available. When the first packaged release is published, the installation steps will be provided here. The intended package will use a self-contained .NET deployment and include the required .NET runtime. Graphics drivers, Vulkan and other required platform libraries will remain system-provided.

### Building from source

Developers can build SilkyShaders directly from the repository. The application targets **.NET 11** (`net11.0`), so the .NET 11 SDK is required.

#### Prerequisites

- **.NET 11 SDK** — verify with `dotnet --list-sdks`; you should see an `11.0.x` entry. If not, install it (see *Installing the .NET 11 SDK* below).
- **Linux build dependencies** — Photino.NET uses the system WebKitGTK control and GTK3, and the native warmer/Fossilize helpers are Linux executables.

  **Arch / CachyOS:**

  ```bash
  sudo pacman -S --needed base-devel gtk3 webkit2gtk-4.1 libnotify
  ```

  **Debian / Ubuntu:**

  ```bash
  sudo apt install build-essential libgtk-3-dev libwebkit2gtk-4.1-dev libnotify-dev
  ```
- **Git** — to clone the repository.

#### Installing the .NET 11 SDK

The SDK is available from the system package repositories on supported Arch-based distributions, from the AUR, or through Microsoft's installer script.

Arch / CachyOS (system package):

```bash
sudo pacman -S --needed dotnet-sdk
```

AUR alternatives:

```bash
yay -S dotnet-sdk-bin
```

Alternatively, use Microsoft's install script:

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 11.0
```

Confirm the SDK is visible:

```bash
dotnet --list-sdks
# Should include an 11.0.x entry.
```

#### Build

From the root of the cloned repository, run:

```bash
# Build the Core project, then the App.
dotnet build src/SilkyShaders.Core/SilkyShaders.Core.csproj --nologo
dotnet build src/SilkyShaders.App/SilkyShaders.App.csproj --nologo
```

The built application is written to `src/SilkyShaders.App/bin/Debug/net11.0/`. The native helper assets (`Native/`, `tools/`) and the Fossilize CLI binaries must be present in that output directory for the app to run. A normal build should copy them from the repository when they are included as content items. If they are missing, copy them from the repository's `src/SilkyShaders.App/` source tree.

#### Run

```bash
dotnet run --project src/SilkyShaders.App/SilkyShaders.App.csproj
```

Or launch the built binary directly:

```bash
dotnet src/SilkyShaders.App/bin/Debug/net11.0/SilkyShaders.App.dll
```

#### Release build

For a self-contained Linux build (the same shape intended for the AppImage):

```bash
dotnet publish src/SilkyShaders.App/SilkyShaders.App.csproj \
  -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=false \
  -o publish/linux-x64
```

The published output in `publish/linux-x64/` includes the .NET 11 runtime, the application and the native helpers. Graphics drivers and the Vulkan implementation remain system-provided and are not bundled.

## Getting started

After installing and launching SilkyShaders, the application scans the supported game-library locations and identifies games it can work with.

### The main window

- **Game library** — each detected game is shown as a card with its source (Steam / Heroic / Lutris), engine, graphics API and current status.
- **Status badge** — per card, shows where the game stands: `Needs Vulkan Pre-Compilation`, `Vulkan Ready`, `Vulkan Status Unknown`, `Cached`, `Compiling`, or `Stale` (Proton updated / driver updated).
- **Filter bar** — filter by launcher, or by **⚡ Needs Compile** to show only games with pending work; search by name, engine or ID.
- **Cache activity** — the header strip shows games cached, cache footprint, games needing attention, and the latest activity.
- **Log viewer** — the Settings → Basic → **📄 View log** link opens the application log.

### Card actions

Each card offers the actions that apply to its current state:

- **🔍 Check** — runs a full diagnostic scan of the game and opens the Game Diagnostic modal (archives, pipeline counts, dependency status, evidence).
- **▶ Prepare Vulkan** — runs the Vulkan preparation workflow: analyses the game's accepted Fossilize archives and replays them into the driver cache. Shown when the card is in `Needs Vulkan Pre-Compilation` or `Vulkan Status Unknown`; hidden once the card is `Vulkan Ready`.
- **⟲ Reset Vulkan** — recovery action. Clears SilkyShaders' persisted Vulkan state for the game (completion records, estimate, profile cache and the driver caches SilkyShaders wrote) after backing everything up. Steam's own `.foz` archives are never deleted. Shown only when a completed replay's archive is no longer available — i.e. the state is stale and needs clearing.
- **🗑️ Clear** — clears the game's SilkyShaders-managed cache (recorded data, analysis results) so the next run starts fresh.
- **▶ Launch** — launches the game through its normal launcher and Proton configuration. If the game still needs preparation, the launch modal offers **Prepare & Play** or **Launch Anyway**.
- **Deep Bake toggle** — per card: *Normal* (⚡) compiles only the planned pipelines; *Deep* (🔥) expands shader variants (blend states, multi-RT) for extra coverage. The global default is set in Settings.
- **● Record** — installs the DX12 pipeline recorder for supported Windows games (hidden for anti-cheat titles and non-DX12 APIs). See *Recording and shader preparation* below.

### End-to-end use flow

1. **Open SilkyShaders** and let the initial library scan complete.
2. **Find your game** in the list and read its status badge.
3. **Click 🔍 Check** if you want the full diagnostic — archives, pipeline counts, dependency status. This is optional; the card already shows the summary.
4. **If the card is `Needs Vulkan Pre-Compilation`**, click **▶ Prepare Vulkan**. The replay runs in the background; the card's progress box shows the live status and the button is disabled until it finishes.
5. **When the badge reads `Vulkan Ready`**, the preparation is complete — **▶ Launch** the game.
6. For DX12 games whose files don't expose pipeline state, **● Record** first, play the game through the areas that stutter, then return and **Prepare Vulkan** — see *Recording and shader preparation*.

## Recording and shader preparation

Some games provide enough existing shader or pipeline data for SilkyShaders to analyse and prepare workloads without recording. Other games require additional information to be captured during gameplay.

### What the recorder is

The recorder is a `d3d12.dll` proxy that SilkyShaders installs into the game's executable directory for supported DirectX 12 games. When the game creates a graphics or compute pipeline, the proxy captures the pipeline-state description (blend, raster, depth/stencil, root signature, shader stages, render targets) and records it to a local database for later preparation.

The recorder only observes pipeline creation; it does not modify how the game renders. Removing the recorder removes `d3d12.dll` from the game directory.

### Installing and removing the recorder

- **Install** — the **● Record** toggle on the card, or automatic install when *Record all games automatically* is enabled in Settings (anti-cheat games are excluded).
- **Uninstall** — the same toggle; the recorder is removed when you uninstall it from the card.
- **Where it lives** — `d3d12.dll` in the game's executable directory. If you do not intend to use recording, delete it before launching the game (see *Anti-cheat and safety*).

### Why recording may be necessary

With DirectX 12 games running through Proton, the graphics pipeline state used during gameplay may not be fully represented by the shader data available on disk.

Recording allows SilkyShaders to observe pipeline activity while the game is running. This can provide information that cannot reliably be reconstructed from shader files alone.

### Recording workflow

When recording is available for a game:

1. Start the recording process through SilkyShaders.
2. Launch the game using its normal launcher and Proton configuration.
3. Play through representative gameplay, including areas or activities where you want pipeline information to be captured.
4. Allow the recording to collect pipeline activity, then stop it through the application.
5. Return to SilkyShaders and run the available preparation or compilation operation.

A recording only captures the activity encountered during that session. Areas, effects and gameplay situations that were not encountered may still require pipeline preparation later.

**Important:** Recording is not required or suitable for every game. Its availability depends on the game, engine, graphics API and compatibility of the recording workflow.

### Exporting and sharing recorded pipelines

SilkyShaders can export recorded pipeline data into a portable .silkyshaders bundle. The bundle includes the recording database and a manifest containing information about the game and recording.

To share a recording, export it from SilkyShaders and send the resulting .silkyshaders file to another user. You can distribute it through a file-sharing service, community forum, Discord or another suitable platform. If an accompanying .sha512 checksum file is provided, share that alongside the bundle.

Before importing, recipients can inspect the bundle to review its metadata, integrity status, recording contents and any warnings. Importing merges the recorded pipelines into the selected game's recording database without replacing existing recordings. Re-importing the same data does not add duplicate records.

Compatibility and safety: Recorded pipelines are not guaranteed to work across every game version, GPU, graphics driver or Proton configuration. The checksum can help detect file corruption or changes, but does not verify the identity of the creator. Only import recordings from sources you trust.

### Compilation and replay

Where supported, SilkyShaders uses the available pipeline and shader information to prepare workloads ahead of gameplay. This can reduce the amount of compilation work that would otherwise occur during play.

Successful analysis does not automatically mean that every pipeline can be replayed or compiled. Dependency validation and the capabilities of the underlying graphics stack determine what can be prepared.

## Cache management

SilkyShaders works with several types of data, including application data, analysis results, isolated Mesa cache data and game-managed shader or pipeline caches.

### Cache locations

SilkyShaders keeps its own data separate from the game's original installation.

| Data | Location |
|---|---|
| Application data and persistent analysis information | `~/.local/share/silkshaders/` |
| Application cache | `~/.cache/silkshaders/` |
| Settings | `~/.local/share/silkshaders/settings.json` |
| Application log | `~/.local/share/silkshaders/silkshaders.log` |
| Isolated Mesa caches | `~/.cache/silkshaders/` under launcher-specific cache directories |

Steam and other launchers may also maintain their own shader and pipeline caches outside these SilkyShaders directories.

### Clearing cached data

Use the application's cache-management controls when you want to clear SilkyShaders-managed cache data for a game.

SilkyShaders maintains isolated Mesa cache directories for supported launcher integrations. Clearing these application-managed caches is separate from deleting the game's original Steam shader cache or Proton compatibility data.

**Do not manually delete Steam shader-cache or Proton compatibility directories as a routine cleanup step.** These directories may contain data managed by Steam or Proton and are not interchangeable with SilkyShaders' own caches.

Cache contents may need to be rebuilt after clearing them. The next preparation or gameplay session can therefore take longer.

## Settings

SilkyShaders stores its application settings in:

```text
~/.local/share/silkshaders/settings.json
```

The settings file is maintained separately from the application cache. Clearing cached data should not be treated as a settings reset.

Settings and available options may change between releases. Use the settings interface provided by the installed version rather than copying configuration values from older Shaderless documentation.

Before manually editing the settings file, close SilkyShaders and make a backup. Invalid or unsupported values may prevent settings from loading correctly.

### Basic tab

- **GPU selection** — which GPU's driver and caches SilkyShaders manages.
- **Record all games automatically** — default ON; installs the recorder on eligible games at scan (anti-cheat games excluded).
- **Automatically compile new pipelines after game exit** — default OFF.
- **Compile Vulkan pipelines after game exit** — default OFF; replays the game's accepted Vulkan archives after exit.
- **Default new games to Deep Bake** — default ON.
- **Max shader cache size** — 10 / 25 / 50 / 100 GB or custom; raises the driver cache cap.
- **Enable logging** — default ON; writes diagnostics to `~/.local/share/silkshaders/silkshaders.log`. **📄 View log** opens the log viewer.

### Advanced tab

Driver and Direct3D 12 runtime optimisations (RADV / VKD3D-Proton), with a capability check against the selected GPU, and per-game cache isolation for Heroic / Lutris / Steam Mesa caches, Mesa GLSL, VKD3D, DXVK and AMD Vulkan. Isolation keeps a game's cache in a separate per-game location instead of the shared default; it changes cache paths, it does not disable caching.

## Engine and API compatibility

SilkyShaders' preparation depends on the game's engine and graphics API.

| API / engine | Support status |
|---|---|
| **Vulkan (native Linux)** | Vulkan preparation via Fossilize replay where archives exist. |
| **DirectX 12 → VKD3D-Proton** | Pipeline preparation via recording and compilation; Steam Fossilize archives where available. |
| **DirectX 11 → DXVK** | Detection. |
| **DirectX 9** | Detection only; not a primary preparation target. |
| **OpenGL (native Linux)** | No pre-compilation path — Mesa builds the GLSL cache on first launch. |

Engine readers are used for Unreal (UE4/UE5), Unity, Dagor and a set of specific engines; a game whose engine is not recognised can still be discovered and launched, but may not expose shader data for preparation.

A game's detected API and engine are shown on its card and in the Game Diagnostic modal.

## Troubleshooting

- **A game doesn't appear** — check the source launcher's data directory (native and Flatpak paths), that the game's executable exists, and that the drive holding the game is mounted. Click **🔍 Check** to see which paths were checked.
- **`Prepare Vulkan` is hidden / the card says `Vulkan Ready`** — the card is already prepared. Use **🔍 Check** for the diagnostic detail.
- **A replay reports "no preparable cache files"** — an auxiliary archive contained no pipelines; that is not a failure.
- **Recording is not offered** — the game has an anti-cheat system SilkyShaders recognises, or is not a DirectX 12 game. Recording is never installed for anti-cheat titles.
- **The log is empty or not written** — Enable logging must be on (Settings → Basic); the log lives at `~/.local/share/silkshaders/silkshaders.log` and is viewable from the Settings **📄 View log** link.
- **A game fails to launch after a Proton update** — the card's status may read `Stale (Proton updated)`; re-run the preparation.

## Known limitations

- Not every engine exposes enough shader or pipeline information for complete preparation from game files alone.
- Some DirectX 12 games need recording to capture pipeline state that cannot be reconstructed reliably.
- Fossilize archives can contain unresolved dependencies and may be rejected by validation.
- A successful analysis does not necessarily mean every pipeline can be replayed or compiled.
- New game content and previously unvisited areas can still introduce shader or pipeline compilation.
- Game, Proton, Vulkan and Mesa updates can affect cache compatibility.
- Anti-cheat restrictions can prevent recording or other integration steps. Do not assume that a game is safe to use with recording simply because it launches successfully.

## Project history and credits

SilkyShaders builds on the work of two earlier projects:

- **[SCSKiller](https://github.com/BlueHeisenberg/SCSKiller)** — the original Windows project and its engine readers, shader and pipeline analysis foundations.
- **Shaderless** — the Linux port that introduced the Proton integration and Linux-specific application work.

SilkyShaders continues this work with its own AMD/Linux development, cache handling, pipeline-analysis and application improvements.

Original copyright notices, licences and third-party attributions are retained. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for bundled components and their notices.

## Differences from Shaderless and SCSKiller

SilkyShaders builds on both projects but is developed independently for AMD/Linux. The main differences:

- **Steam Fossilize pipeline preparation** — analyses Steam's `fozpipelinesv6` archives and replays accepted archives into the driver cache; this is a SilkyShaders addition.
- **AMD RADV focus** — developed and tested on AMD Mesa RADV; NVIDIA and other GPUs are outside the primary target.
- **AppImage distribution** — a self-contained package is planned.
- **Recorder and pipeline recording** — retained from the upstream work, with SilkyShaders-specific anti-cheat detection and toggle handling.
- **Cache management** — per-game isolated Mesa cache directories for Heroic, Lutris and Steam.
- **Logging and diagnostics** — a settings-controlled application log and a built-in log viewer.

It retains the original SCSKiller/Shaderless technical foundations and attribution (see *Project history and credits* and *License*).

## Reporting issues

When reporting a problem, include:

- SilkyShaders version.
- Game title, launcher and App ID where applicable (for example, the Steam App ID).
- GPU and Mesa version.
- Proton version.
- Whether the issue occurred during discovery, analysis, recording, compilation, replay or cache installation.
- Relevant diagnostic output, with personal paths or other private information removed.
- The application log (`~/.local/share/silkshaders/silkshaders.log`, viewable from Settings → Basic → 📄 View log).

Please distinguish between an archive being detected, analysed, accepted, replayed and successfully compiled. These are separate stages and the distinction helps identify problems accurately.

## 💜 Support SilkyShaders

SilkyShaders is free and will remain free — **no paid features, ever.**

If you find the project useful and would like to support its continued development, donations are greatly appreciated.

### Cryptocurrency donations

| Cryptocurrency | Network | Wallet address |
|---|---|---|
| **Bitcoin (BTC)** | Bitcoin | `1ECNoY9osMRvUjVn8cGgQwX2kRtnLcDxDS` |
| **Solana (SOL)** | Solana | `EizUQUiTNyHK9qKVNCv1r3zPQEoBFhyh7G2ZQLbTJsf6` |
| **Dogecoin (DOGE)** | Dogecoin | `DEkeG33Dgu6Ue6fCGdJAzfT1shurAWsWBB` |
| **Litecoin (LTC)** | Litecoin | `LUqVyzQQU9SFMuAkiBHuivMBCnYpw3N65A` |
| **Bitcoin Gold (BTG)** | Bitcoin Gold | `GTTU8uRXNLoVBZmtTyxisfdJujyPmws4yf` |
| **Bitcoin Cash (BCH)** | Bitcoin Cash | `bitcoincash:qp5hy2mrezpf58hyha7dlqut53rv7u5xssjn3ku5kv` |
| **Ripple (XRP)** | XRP Ledger | `rGVuGER1sSJ3eeeg6S5apFjWDZgGerKPXY` |
| **Zcash (ZEC)** | Zcash | `t1PcqDHQz9SfGt4FbRtQvR466qkdhCFktY7` |
| **Dash (DASH)** | Dash | `XkJPZ2kUMCQnG35BPvcqJRyCpumEs5NiWA` |

Choose a cryptocurrency and send your donation to its corresponding wallet address. Make sure you select the correct cryptocurrency network before sending.

### Other ways to help

- ⭐ Star the SilkyShaders repository on GitHub.
- 🐛 Report bugs and issues.
- 💬 Share feedback and help other Linux gamers discover the project.

Every contribution, whether financial or through community involvement, is appreciated.

**Thank you for supporting independent open-source development!**

## License

SilkyShaders modifications and original contributions are Copyright (C) 2026 SilkyShaders project and are licensed under GPL-3.0-or-later.

The project retains the original SCSKiller GPL-3.0-or-later licence and [LICENSE-EXCEPTION.txt](LICENSE-EXCEPTION.txt), including the additional permissions granted by the original SCSKiller copyright holders. Shaderless Linux port contributions and their original copyright notices are also retained.

The Linux application and SilkyShaders-specific modifications are maintained in `src/`. Imported upstream material is retained in [`upstream/`](upstream/README.md).

Third-party components and their licences are documented in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
