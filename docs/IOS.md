# Playing DeviceForge on an iPhone

Apple only lets a Mac compile iPhone apps. This project gets round that without owning a Mac:

1. Unity, on this Windows PC, writes the game out as an **Xcode project** and zips it.
2. The zip goes up to GitHub, and a **GitHub-hosted Mac** compiles it into an `.ipa` (the iPhone
   app file). Nothing is signed with an Apple developer account: the app only gets a placeholder
   ("ad-hoc") signature.
3. You install the `.ipa` on your iPhone with a **sideloading tool** that signs it with **your own
   Apple ID**. A free Apple ID is enough.

The game is landscape only and needs iOS 16 or later.

## A. Make an iPhone build from this PC

You need: Unity 6000.7.0f1 with **iOS Build Support** (Unity Hub > Installs > the gear icon > Add
modules), and the GitHub CLI signed in to an account that can write to `wacns/device-forge`
(`winget install GitHub.cli`, then `gh auth login`). Close the Unity editor first: the export runs
Unity in the background on the same project.

In PowerShell, from the repository folder:

```powershell
.\tools\ios.ps1 -Wait
```

That one command:

1. Runs **DeviceForge > Setup Project** and exports the Xcode project to `Build\iOS\Xcode`, then zips
   it to `Build\iOS\DeviceForgeXcode.zip` (log: `Logs\ios_export.log`). Your Windows account name,
   which Unity writes into some build paths, is replaced in the zip before it leaves the PC.
2. Uploads the zip to a GitHub release called `ios-export` (it makes the release the first time and
   replaces the file after that). That release is only a parking place for the zip; it is not a
   game release.
3. Starts the **iOS unsigned IPA** workflow on GitHub and waits for it (Long Orbit's identical Mac builds take about 7 to 30 minutes;
   later builds are faster thanks to a compiler cache).
4. Downloads the result to `Build\iOS\DeviceForge-<version>-unsigned.ipa`.

Other ways to run it:

| Command | What it does |
|---|---|
| `.\tools\ios.ps1` | The same, but stops once the Mac has started; it prints the command to fetch the `.ipa` later. |
| `.\tools\ios.ps1 -RunId <number>` | Only downloads the `.ipa` of a finished Mac build. |
| `.\tools\ios.ps1 -SkipExport -Wait` | Re-uses the last zip (for example after a failed upload or Mac build). |
| `.\tools\ios.ps1 -NoSetup -Wait` | Exports the committed scene as it is, without running Setup first. |
| `.\tools\ios.ps1 -FromRelease v0.0.1` | Downloads the `.ipa` of a published release instead (`latest` for the newest). |
| `.\tools\ios.ps1 -NoCcache -Wait` | Builds on the Mac without the compiler cache (if a cached build misbehaves). |

In the Unity editor the same export is **DeviceForge > Export iOS Xcode Project**; then upload the
zip and start the workflow with `.\tools\ios.ps1 -SkipExport -Wait`.

Before the first run, `.github/workflows/ios-unsigned.yml` must be committed and pushed to `main`:
GitHub only offers workflows that are on the default branch.

**Cost:** the repository is private, and GitHub bills Actions time on private repositories against
the account's monthly allowance. Mac machines use that allowance much faster than Linux ones. Check
*github.com > Settings > Billing and plans* before building often.

## B. Install it on the iPhone (free Apple ID)

Use one sideloading tool. They all do the same job: sign the `.ipa` with your Apple ID and put it
on the phone.

- **Sideloadly** (Windows app, iPhone on a USB cable): the simplest start. Open it, plug the iPhone
  in, drag the `.ipa` in, enter your Apple ID, press Start.
- **AltStore** (AltServer on Windows + the AltStore app on the iPhone) or **SideStore** (after a
  one-time setup with the PC, it re-signs on the phone itself): better for keeping the app alive
  without the cable, see below.

Follow the tool's own setup guide; some need Apple's iTunes and iCloud for Windows installed from
Apple's website (not the Microsoft Store versions).

Then, on the iPhone, the first time only:

1. **Settings > Privacy & Security > Developer Mode**: turn it on and let the phone restart
   (iOS 16 and later ask for this before running a sideloaded app).
2. **Settings > General > VPN & Device Management**: tap your Apple ID under *Developer App* and
   **Trust** it.
3. Open DeviceForge from the home screen.

Things to know with a **free** Apple ID:

- **The app stops opening after 7 days.** Re-sign it before then: run the sideloading tool again
  (Sideloadly: install the same `.ipa` again; AltStore: *Refresh* with AltServer running on the PC
  on the same Wi-Fi; SideStore: *Refresh* on the phone itself). Your save stays as long as you do
  not delete the app.
- At most 3 sideloaded apps can be active at once on a free Apple ID.
- The tool needs your Apple ID password to sign. If you would rather not give it your main one, make
  a second Apple ID just for sideloading.
- A paid Apple Developer account (yearly fee) raises the limit to a year, but is not needed.

A new build installs over the old one (same bundle id `com.wacns.deviceforge`), so the save is kept.

## C. Released builds

Full releases (Windows, Android and iPhone together) are made by `python tools\release.py`; see
`docs/RELEASING.md`. Each release has a `DeviceForge-<version>-ios-unsigned.ipa`. While the repository
is private, download it with `.\tools\ios.ps1 -FromRelease latest` (or `gh release download`) and
install it as in part B. If the repository is made public, the release also publishes a **source
feed**: add `https://raw.githubusercontent.com/wacns/device-forge/main/source/device-forge.json` once
in AltStore or SideStore (*Sources > +*) and new versions then show up there as updates.

## When something fails

- **"iOS Build Support is not installed"**: add the module in Unity Hub.
- **Unity already has this project open**: close the editor (or the other build) and run again.
- **Export failed**: read `Logs\ios_export.log`; search for `error CS` or `[DeviceForge]`.
- **`gh workflow run` says the workflow was not found**: `ios-unsigned.yml` is not on `main` yet.
- **Mac build failed**: open the run link the script printed; the `xcodebuild-log` artifact has the
  full Xcode log.
- **The tool says the app is not signed / cannot install**: make sure you use the `.ipa` from
  `Build\iOS` (not the Xcode zip), that Developer Mode is on, and that the iPhone runs iOS 16+.
