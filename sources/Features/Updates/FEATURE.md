# Updates

## Scope

The Updates feature exists only for the native Android app. The web app is not affected: it runs in Docker and is updated by redeploying the container image, so it has no update check, background service, or update UI.

On Android, the feature compares the installed APK version code with a signed GitHub Release and offers a download only when the release is newer. It is shown on its own **Updates** screen, opened from the header overflow menu (⋮) between **Account** and **Uitloggen**; the bottom navigation only contains the feature tabs and the account screen has no update section. When a newer APK is available, a small green dot appears on the overflow menu button.

## Configuration

The Android client registers the feature with `AddAndroidUpdatesFeature`. Configuration lives under `Features:Updates`:

- `Owner` and `Repository` identify the GitHub repository whose releases are checked.
- `CacheDurationMinutes` controls how long a successful manifest result is cached. The minimum effective duration is one minute.
## Android APK releases

The [Android release workflow](../../../.github/workflows/android-release.yml) publishes `boodschap.apk` and `android-update.json` together in a stable GitHub Release. Like the Docker workflow, it runs on pushes to `main`, `v*` tags, and pull requests targeting `main`. Pull requests build an APK without release signing secrets or publication. Pushes to `main` and `v*` tags automatically publish a signed release, provided the commit is still the current `main` tip when the build starts and when publication begins. A `v*` tag on the current tip triggers its own new Android release, even if that commit was already released.

Automatic releases start at `1.0.0`, or increment the highest existing Android release or `android-v*` tag by one patch, carrying into the minor and major components as needed. This avoids reusing a tag even if its release was deleted or is not stable. You can also trigger a release with a tag such as `android-v1.0.1`, or run **Publish Android Release APK** manually with version `1.0.1`. The workflow never overwrites an existing published version, refuses a version older than any published Android release, and requires the release tag to point to the commit that was built. Release runs are serialized; a newer pending run can replace an older pending run.

CI installs .NET 10, the Android MAUI workload, Microsoft OpenJDK 21, and the project's required Android SDK components rather than relying on the runner's default Java/SDK versions.

Version codes are deterministic: `major * 1000000 + minor * 1000 + patch`. For example `1.2.3` is Android code `1002003`; `1.10.0` correctly sorts after `1.9.9`. Major is at most 2099, minor and patch at most 999, leading zeroes/prerelease suffixes are disallowed, and the code must exceed the original locally installed code `1`. Rebuilding the same version requires a new patch version, not replacing an APK.

Configure these repository **Actions secrets** before the first run:

- `ANDROID_KEYSTORE_BASE64`: Base64 bytes of the existing Release signing keystore.
- `ANDROID_KEYSTORE_PASSWORD`: Keystore password.
- `ANDROID_KEY_ALIAS`: Signing alias.
- `ANDROID_KEY_PASSWORD`: Alias password.

Set the repository **Actions variable** `ANDROID_SIGNING_CERT_SHA256` to the SHA-256 certificate fingerprint (with or without colons) of the currently installed Release APK. CI verifies the resulting APK against this fingerprint and reads the APK's actual package/version with `aapt` before creating the manifest. Do not generate a different signing key if existing installs must upgrade in place. If previous local Release builds used the default development key, the CI signing key must match that certificate to update those installs; plan a separate explicit migration to a production signing key rather than uninstalling the app and losing its local state.

Keep the keystore and its backup private. Never commit it, its Base64 content, passwords, or a token to the repository or mobile binary. The workflow removes its temporary keystore even on failure. Only the release publication job has repository-write permission.

### Device behavior

- The public repository's `releases/latest` API supplies the latest stable release. Keep **Latest** assigned to the Android release; unrelated releases must use `--latest=false`. Before the first release, or if Latest is not an Android release, the check explicitly reports unavailable.
- A manifest contains `schemaVersion`, `packageId`, `versionName`, `versionCode`, `apkUrl`, and `sha256`. The checker validates these against the release tag and the expected assets/HTTPS GitHub repository URLs. Drafts, prereleases, missing assets and malformed metadata cannot produce an update link.
- `AppInfo.Current.BuildString` is the installed Android version code. Offer an update only when the remote numeric code is strictly greater. Equal and older releases never offer a downgrade. Version names are display-only.
- Release checks at startup and when the user opens **Updates** from the overflow menu, with successful manifests cached for 15 minutes. The native Updates screen displays installed and available version/code, a download button when newer, and a button to check again.
- Accepting the localized offer opens the APK download in the system browser. The user must open the downloaded APK and approve installation; Android may request permission to install from that browser. There is no silent install and the app does not request broad file or package-install permissions.
- Android verifies package identity and signing-certificate compatibility when installing. The manifest includes a SHA-256 checksum for independent download verification; the app does not claim to verify a file downloaded by the external browser.
- Debug has package ID `nl.andregeuze.boodschap.debug` and explicitly disables Release-APK updates, so accepting an update can never replace Dev with production.
- Network errors, rate limits, no release, and bad responses show unavailable, not "up to date"; failed checks are not cached. GitHub access needs no token because the repository/releases are public.

### Verification

Run the Updates test project with the repository's temporary `OutputPath` convention. Focused cases cover newer/equal/older codes, cross-package rejection, invalid manifests, missing assets, drafts/prereleases, network errors, caching, and cancellation.

For a real installation test, publish a lower version signed with the same key, install it, then publish a higher patch version. Launch the older app and confirm its offer, cancel once, then use **Updates** and accept. Download/open the APK, approve Android's prompt, and confirm the installed `versionCode` increased and the login/data survived. Launch again and verify it no longer offers the same version. Never overwrite a published APK to simulate this. This final test requires the signing secrets and two actual GitHub releases; local mocked HTTP tests are not a substitute for it.