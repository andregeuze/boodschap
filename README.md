# Boodschap

Boodschap is a small Blazor Server grocery list app with local username/password authentication.

It lets you:
- sign in with a local account and bootstrap the first administrator
- create and open shopping lists
- add, remove, check off, and reorder grocery items
- switch between active and archived lists
- keep multiple open browser sessions synchronized in real time through Blazor Server updates

Data is stored in SQLite, so the app is easy to run locally and in Docker.

## Sessions

Authentication uses a persistent cookie with a 90-day sliding expiration window. Active use refreshes that window, while inactive sessions expire once the window is exceeded.

ASP.NET Core data-protection keys are stored in the same SQLite database as the authentication feature, in the `DataProtectionKeys` table. That means existing valid auth cookies can survive app restarts and redeployments as long as the same SQLite database is retained.

If a deployment replaces or loses the database file, users will need to sign in again because the app can no longer decrypt previously issued cookies.

## Architecture

The canonical architecture reference lives in [docs/architecture/README.md](docs/architecture/README.md).

That document covers the current repository shape, feature boundaries, shared-code rules, host composition, and SQLite persistence conventions. Feature-specific routes, ownership, and invariants live in:

- [sources/Features/Authentication/FEATURE.md](sources/Features/Authentication/FEATURE.md)
- [sources/Features/Nutrition/FEATURE.md](sources/Features/Nutrition/FEATURE.md)
- [sources/Features/Recipes/FEATURE.md](sources/Features/Recipes/FEATURE.md)
- [sources/Features/ShoppingLists/FEATURE.md](sources/Features/ShoppingLists/FEATURE.md)
- [sources/Features/Updates/FEATURE.md](sources/Features/Updates/FEATURE.md)

The [style guide](https://andregeuze.github.io/boodschap/) is published to GitHub Pages when the guide, its assets, or the Pages workflow changes on `main`. The [Publish Style Guide workflow](https://github.com/andregeuze/boodschap/actions/workflows/pages.yml) uploads the site in the `build` job before the `deploy` job starts. If only deployment fails, re-run the `deploy` job to reuse the uploaded artifact. If the artifact has expired, start a new workflow run on `main`.

The [Android Release workflow](.github/workflows/android-release.yml) automatically publishes signed APKs on `main` for changes under `sources/` outside the web host, to `global.json`, or to `Directory.Packages.props`. It builds pull requests without publishing and also supports explicit `android-v*` tags and manually supplied versions. See the [Updates feature](sources/Features/Updates/FEATURE.md#android-apk-releases) for release and update behavior.

## Local Run

Install Node.js/npm and a .NET 11 SDK that satisfies [global.json](global.json). Local username/password authentication is required before the shopping-list routes render.

NuGet package versions for the web app, Android app, and tests are managed in [Directory.Packages.props](Directory.Packages.props). Declare package references without versions in project files and add or update the versions in that central file.

From the repository root:

```powershell
# Terminal 1
npm --prefix sources/Boodschap run watch:css

# Terminal 2
dotnet run --project sources/Boodschap/Boodschap.csproj --launch-profile http
```

The app will be available at `http://localhost:5091`.

When you open the app, Boodschap will prompt for a local username and password before any shopping list content becomes available.
If no accounts exist yet, use the register form on the sign-in page to create the first account. That first account becomes the administrator. After that, self-service registration closes and administrators create additional accounts from the authenticated account page. Passwords are stored in SQLite as secure password hashes rather than plaintext.

Authenticated users can open `/account` to change their password. Administrators also use `/account` to create additional users and optionally mark them as administrators.

### Android Dev Website and USB Tunnel

Boodschap for Android uses .NET MAUI 11 and requires Android 7.0 (API 24) or later. To build the APK, install the .NET MAUI Android workload (`dotnet workload install maui-android`), JDK 21, and Android SDK platform 37. On Windows, the equivalent workload is also available through Visual Studio Installer.

On Windows, install Android SDK Platform-Tools, connect an Android device over USB, enable USB debugging, and accept the device's authorization prompt. If Tailwind dependencies are not installed yet, run `npm --prefix sources\Boodschap ci`.

Run from the repository root:

```powershell
.\scripts\Start-AndroidDev.ps1
```

In VS Code Copilot Chat, you can also select the workspace **Android Dev Starter** agent and ask it to start the dev website and Android tunnel. It runs the same script, opens the installed Debug app, and signs in automatically when needed. An existing login is preserved; otherwise it uses your supplied credentials or the seeded local development credentials. If sign-in fails, it asks for help instead of resetting your account. The agent leaves the app and website terminal open; passwords are never stored in its instructions.

The script selects the first authorized USB device, builds Tailwind CSS, and starts the Development website with the `http` launch profile in a separate PowerShell terminal. It waits for Boodschap at `http://127.0.0.1:5091`, configures and verifies `adb reverse tcp:5091 tcp:5091`, then returns. If port `5091` already has a listener, it verifies and reuses the website without rebuilding or stopping it.

The installed Android **Debug** app uses `http://127.0.0.1:5091/` and can now reach the website through USB. The script does not install or launch the app. Release builds still use the hosted website.

To select a specific device or SDK installation:

```powershell
.\scripts\Start-AndroidDev.ps1 -DeviceId 'your-device-serial' -AdbPath 'C:\path\to\platform-tools\adb.exe'
```

`adb` is resolved from `PATH`, `ANDROID_HOME`, `ANDROID_SDK_ROOT`, or the usual Windows Android SDK locations. Use `-StartupTimeoutSeconds 300` for a slower first build.

Leave the website terminal open while using the app; stop the website with **Ctrl+C in that terminal** and then close it. Startup failures remain visible in that terminal. The script uses the normal local database and never deletes it; an existing `ConnectionStrings__Boodschap` environment override is inherited. For live styling changes, run the Tailwind watcher from the Local Run instructions in another terminal.

Rerun the script after reconnecting or restarting the device to restore the tunnel. To remove only this tunnel manually:

```powershell
adb -s 'your-device-serial' reverse --remove tcp:5091
```

## Workspace Review and Test Agents

Select these agents in VS Code Copilot Chat:

- **[Web–Mobile Parity Reviewer](.github/agents/web-mobile-parity-reviewer.agent.md)** compares the Blazor and MAUI implementations for matching behavior, exact design values, Dutch localization, and accessibility. It reports differences without changing application code and distinguishes source review from visual verification. Example: "Check web and Android parity for the shopping-list screen."
- **[Android Smoke Tester](.github/agents/android-smoke-tester.agent.md)** exercises the installed Debug app on an authorized USB device using a fresh disposable SQLite backend and captures screenshots. Example: "Smoke-test Android shopping lists and feature navigation." It has standing permission to switch to disposable local data and sign in automatically when needed, even if a later sign-in is required for the normal database. It still asks before interrupting an existing dev host and never clears app data or installs builds by default.

Use **Android Dev Starter** for normal startup and automatic sign-in, and **Smoke Tester** for the existing web smoke flow. Creating or selecting an agent does not itself run a test.

For web checks, start a new VS Code Copilot Chat session in this workspace and select **[Smoke Tester](.github/agents/smoke-tester.agent.md)** or **[Web–Mobile Parity Reviewer](.github/agents/web-mobile-parity-reviewer.agent.md)**. The workspace enables the Integrated Browser tools; the agents open the visible tab with `browser/openBrowserPage`. If a delegated session does not expose the browser tool, run the web agent directly in VS Code Chat. Do not substitute an external or headless browser.

## GitHub Copilot MCP

The hosted app exposes an authenticated Streamable HTTP MCP server at `/mcp`. It lets GitHub Copilot list existing shopping lists and create a new list with optional initial grocery items.

Generate a dedicated 256-bit access key once:

```powershell
$keyBytes = [byte[]]::new(32)
[Security.Cryptography.RandomNumberGenerator]::Fill($keyBytes)
[Convert]::ToBase64String($keyBytes)
```

Provide that value to the hosted process as `Mcp__AccessKey`. For Docker Compose, keep the value in the deployment environment or an untracked `.env` file:

```yaml
services:
  boodschap:
    environment:
      Mcp__AccessKey: ${BOODSCHAP_MCP_ACCESS_KEY}
```

The workspace MCP configuration in `.vscode/mcp.json` points Copilot at `https://boodschap.geuze.dev/mcp` and securely prompts for the same key. The endpoint returns `401 Unauthorized` when the key is missing, incorrect, or not configured on the server.

## Docker

By default, the container uses SQLite at `/app/App_Data/boodschap.db`.

### Option 1: Build Locally

Build the image from this repository:

```powershell
docker build -t boodschap .
```

Run the locally built image:

```powershell
docker run -p 8080:8080 boodschap
```

### Option 2: Use the Prebuilt GitHub Image

Pull and run the published image from GitHub Container Registry:

```powershell
docker pull ghcr.io/andregeuze/boodschap:latest
docker run -p 8080:8080 ghcr.io/andregeuze/boodschap:latest
```

## Docker Compose

### Option 1: Build Locally

Use this when you want Docker Compose to build the image from the local source code in this repository.

```yaml
services:
  boodschap:
    build: .
    container_name: boodschap
    ports:
      - "8080:8080"
    volumes:
      - /srv/boodschap/appdata:/app/App_Data
    restart: unless-stopped
```

In this example:
- the SQLite database file inside the container stays at the default path: `/app/App_Data/boodschap.db`
- the host folder `/srv/boodschap/appdata` is mounted directly to `/app/App_Data`
- everything written to `App_Data` is persisted on the host filesystem
- that persisted folder now includes both app data and the data-protection key ring used to keep auth cookies valid across container restarts and redeploys

You can replace `/srv/boodschap/appdata` with any path you want to use on your server, NAS, or external storage.

### Option 2: Use the Prebuilt GitHub Image

Use this when you want Docker Compose to pull the published image directly from GitHub Container Registry instead of building it yourself.

```yaml
services:
  boodschap:
    image: ghcr.io/andregeuze/boodschap:latest
    container_name: boodschap
    ports:
      - "8080:8080"
    volumes:
      - /srv/boodschap/appdata:/app/App_Data
    restart: unless-stopped
```

  This uses the same persistent `App_Data` mapping as the local-build example, but skips the local build step and pulls `ghcr.io/andregeuze/boodschap:latest` directly.