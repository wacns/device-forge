# Releasing DeviceForge

A release is one GitHub pre-release `vX.Y.Z` with three files and their checksums:

| File | For |
|---|---|
| `DeviceForge-X.Y.Z-win-x64.zip` | Windows 64-bit: unzip and run `DeviceForge\DeviceForge.exe` |
| `DeviceForge-X.Y.Z-android-debug.apk` | Android 8.0+ phones (ARM64), installed directly |
| `DeviceForge-X.Y.Z-ios-unsigned.ipa` | iPhone/iPad, iOS 16+, installed with a sideloading tool (docs/IOS.md) |
| `SHA256SUMS.txt` | the checksums of the three |

For a quick iPhone test build without a release, use `.\tools\ios.ps1 -Wait` instead (docs/IOS.md).

## Making a release

1. Raise the number in `VERSION` (for example `0.0.2`). Minor and patch must stay below 100: the
   Android version code and iOS build number are `major*10000 + minor*100 + patch`.
2. Add a `## v0.0.2` entry at the top of `CHANGELOG.md`. It becomes the release notes.
3. Commit and push `main`.
4. Run:

```powershell
python tools\release.py
```

It then:

1. Checks the tree is clean, on `main`, pushed, that the changelog entry exists and that the tag and
   release are free.
2. Runs `tools\verify.ps1 -NoSetup` here: the rules tests, a Windows build from the committed scene
   and the scripted smoke run of it. These need a graphics card, which GitHub's machines lack.
3. Tags the commit `vX.Y.Z` and pushes the tag. That starts the **Release** workflow
   (`.github/workflows/release.yml`), which on GitHub's machines:
   - builds Windows, Android and the iOS Xcode project with Unity (GameCI, on Linux), all at once;
   - compiles the iPhone app on a GitHub Mac (`ios-unsigned.yml`);
   - re-signs the APK with the project's Android key;
   - checks every file (bundle id, version, build number, ARM64, signing key, size, and that none
     contains a private string such as the Windows account name);
   - publishes the pre-release, then downloads each file back to confirm the checksums;
   - on a **public** repository only, refreshes the iOS source feed `source/device-forge.json` on `main`.
4. Follows the run and prints the release link.

Options:

| Option | What it does |
|---|---|
| `--dry-run` | A full GitHub build of `main` that publishes nothing. The files stay as workflow artifacts for a week. Do this first, and after changing the workflows. |
| `--no-watch` | Stops once the GitHub run has started. |
| `--skip-local-checks` | Leaves out step 2. Emergencies only. |
| `--local` | Builds Windows and Android on this PC, exports iOS here and compiles it on the GitHub Mac, then publishes from here. Needs Unity's Android and iOS modules. `--skip-ios`, `--skip-android` and `--resume` apply to it. Set `ANDROID_SIGNER_SHA256` in the shell first (see below). |

In the browser, **Actions > Release > Run workflow** starts a dry run of any branch. Publishing by hand
needs the `vX.Y.Z` tag as the ref and *dry run* unticked; that is also how a release whose run failed
is finished (fix the cause, then **Re-run failed jobs**, or run the workflow on the tag).

The workflow refuses to publish when: the tag does not match `VERSION`; the changelog entry is
missing; the tagged commit is not on `main`; the release is already published; a file has the wrong
id, version or build number or is too big; the APK is signed with another key than
`ANDROID_SIGNER_SHA256`; or a file contains a private string.

## Private or public repository

`wacns/device-forge` is **private** now. Everything above works on a private repository, with these
differences:

- Nobody can download the release files without a GitHub sign-in. The workflow and `release.py`
  check the downloads signed in instead of anonymously.
- The **source feed is skipped**: an iPhone installer (AltStore, SideStore...) cannot sign in to
  GitHub, so it could read neither the feed nor the `.ipa` links in it. The release notes then say to
  sideload the `.ipa` instead of naming the feed.
- To play a release on the iPhone: `.\tools\ios.ps1 -FromRelease latest` (or
  `gh release download vX.Y.Z --repo wacns/device-forge --pattern '*.ipa'`), then install it from the
  PC with a sideloading tool (docs/IOS.md).
- GitHub Actions time on a private repository counts against the account's monthly allowance, and the
  Mac job uses it fastest. A full release runs three Unity builds on Linux and one Mac build.

If the repository is made **public**:

- Release files download anonymously, and the workflow checks them that way.
- After each release the workflow writes `source/device-forge.json` and commits it to `main`. Players
  add `https://raw.githubusercontent.com/wacns/device-forge/main/source/device-forge.json` once in
  AltStore/SideStore and get each new version as an update.
- Before that, add a 1024 x 1024 app icon as `source/icon.png` (and optionally landscape screenshots
  as `source/screenshots/*.png`): the feed points at them.
- Set the repository variable `SOURCE_FEED` to `false` if you want a public repository without a feed.
- Everything in the repository and its releases becomes visible to everyone: check that first.

## One-time setup (the repository owner only)

Secrets: *github.com/wacns/device-forge > Settings > Secrets and variables > Actions > New repository
secret*, or `gh secret set NAME --repo wacns/device-forge`, which asks for the value without showing it.

| Secret | Value | State |
|---|---|---|
| `UNITY_EMAIL` | The Unity ID e-mail the builds sign in with. | **missing**: runs stop at once with "Add the UNITY_EMAIL and UNITY_PASSWORD repository secrets" |
| `UNITY_PASSWORD` | Its password (see the notes below). | **missing** |
| `UNITY_SERIAL` | Only for a paid Unity Plus/Pro seat; leave it out for Unity Personal. | optional |
| `ANDROID_KEYSTORE_BASE64` | The Android key every APK is signed with, base64-encoded. | set |
| `ANDROID_KEYSTORE_PASS`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASS` | Its passwords and alias. | set |
| `PRIVATE_STRINGS` | Text that must never appear inside a published file, one per line (for example the Windows account name). Dry runs only warn without it; real releases refuse. | set |

Notes on the Unity account:
- It needs a real Unity ID password; a Google, Apple or Facebook sign-in does not work.
- It must not ask for two-factor or new-device codes: a build machine cannot answer them. A separate
  Unity ID just for builds avoids turning that off on the main account.
- Unity Personal is enough. No `UNITY_LICENSE` file is needed.

Variables (*Variables* tab, or `gh variable set NAME --repo wacns/device-forge`):

| Variable | Effect |
|---|---|
| `ANDROID_SIGNER_SHA256` | **Needed before the first real release.** The SHA-256 of the certificate in `ANDROID_KEYSTORE_BASE64`. Android only installs an update over an app signed with the same key, so every release is checked against it. Dry runs only warn (and print the digest they found). |
| `SOURCE_FEED` = `false` | Skips the source feed even on a public repository. |
| `UNITY_SERIAL_BUILDS` = `true` | Runs the three Unity builds one after another. Use it if runs fail with "no available Personal seats". |
| `WINDOWS_SMOKE` = `true` | Also runs the packaged Windows build's scripted smoke run on a GitHub Windows machine. Off until a dry run shows the game starts there without a graphics card. |

To get `ANDROID_SIGNER_SHA256`, list the keystore the secret was made from (for the usual Android
debug keystore the passwords are `android`):

```powershell
keytool -list -v -keystore $env:USERPROFILE\.android\debug.keystore -storepass android
```

Take the `SHA256:` line, and set it with or without the colons:
`gh variable set ANDROID_SIGNER_SHA256 --repo wacns/device-forge --body "<digest>"`. A dry run also
prints the digest of the key it used. Keep a backup of the keystore: without it no future APK can
update an installed copy. For `release.py --local`, set the same value in the shell first:
`$env:ANDROID_SIGNER_SHA256 = '<digest>'`.

Unity, GameCI and the editor images are set in one place: the `env:` block at the top of `release.yml`.

## When a release run fails

- **"Add the UNITY_EMAIL and UNITY_PASSWORD repository secrets"**: see One-time setup.
- **"No available Personal seats"**: a cancelled or killed run can keep its licence seat. Release the
  stale activations at https://id.unity.com, then re-run the failed jobs. If it keeps happening, set
  `UNITY_SERIAL_BUILDS=true`.
- **Credentials rejected or a verification code asked for**: see the Unity account notes.
- **APK signed with the wrong key / not pinned**: `ANDROID_SIGNER_SHA256` does not match the
  keystore in `ANDROID_KEYSTORE_BASE64`, or is not set.
- **Source feed job failed** (public repository): the release itself is out. Run
  `python tools\source_feed.py --write`, then commit and push `source/device-forge.json`.
- **Slow first builds**: each Unity build starts from an empty Library cache unless a run on `main`
  saved one; a dry run on `main` (`python tools\release.py --dry-run`) fills it.

Differences from the PC builds: Windows and Android are built by Unity on Linux, which compiles those
two targets without Burst (the release notes say so). The iOS export keeps Burst.
