# Building Solderline (DeviceForge)

Read this before changing code. The game design is `research/GAME_DESIGN.md` (sections are cited as §N).

## Layout

```
Client.Unity/Assets/DeviceForge/
  Core/      Game rules. Pure C# (no UnityEngine), deterministic, seeded. Tested by Tests/DeviceForge.Core.Tests.
             Defs.cs (data), State.cs (save state), Bench.cs (board/heat/power/cost/axes), Rating.cs, Market.cs,
             Game*.cs (Game: queries, Tick, Sales, Rivals, Offers/dilemmas, Verbs).
  Client/    Unity side.
    GameApp.cs        entry point, clock, keys
    App/Session.cs    the running Game, speeds, auto-pause, saves, cross-screen selection
    App/Shell.cs      rail, top bar, ticker, router, modals, toasts; base class Instrument (a screen)
    App/Flows.cs      events -> toasts; menu, new game, save/load, settings. Flows.Handlers[EventKind] overrides.
                      Flows.WhenClear(shell, action) queues a card until no sheet or set piece is open
    App/ResumeState.cs  the screen, design, product and bench tab to reopen (resume.json, beside saves/)
    App/AppInit.cs    [AppInit] static void X(Shell) methods run once at startup: register handlers from your own file
    UI/Theme.cs       design tokens (colours, sizes). Every colour comes from here.
    UI/Kit.cs         element builders (partial: add Kit.YourThing.cs files, never edit Kit.cs)
    UI/Charts.cs      Painter2D: Drawn base, LineChart, BarChart, Ring, Scatter, AxisStack
    UI/Icons.cs       Painter2D icon family (IconKind)
    UI/Motion.cs      class Tween: unscaled tweens, easings, FadeIn/SlideIn/PopIn/Pulse/Shake/Count
    UI/Sfx.cs         sound entry points (Sfx.Click(), Stamp(), ...); UI/Synth.cs renders clips (partial AttachBank)
    DevicePreview.cs  3D turntable rendered into a RenderTexture (GameApp.I.Preview; ShowDesign(design, colour))
    Screens/*.cs      one file (or more) per screen; class XScreen : Instrument, found by name by GameApp
    SmokeRunner.cs    scripted run (-smoke dir): plays the opening and screenshots every screen
  Editor/ProjectBuild.cs   builds the scene, materials and the Windows player from code
  UI/Main.uss       interaction states (df-btn, df-card, df-tab, df-row, df-slider, df-scroll, df-tip)
```

## Rules

- **Core stays pure**: no UnityEngine in Core. Add to its public API; do not rename or remove public members other code uses.
- **All UI is built in C#** with UI Toolkit. No UXML, no hand-made scenes or prefabs.
- **Use the kit**: Kit.Card/Text/Display/Caps/Button/Chip/Bar/Tabs/Slider/Stat/Tip, Theme colours, Tween motion. Add new reusable
  widgets in your own `UI/Kit.<Name>.cs` (Kit is `static partial`) or your own file; do not edit shared files you do not own.
- **Layout** (docs/LAYOUT.md): mobile first, landscape only, one adaptive UI. Sizes are in units of about 1 pt
  (scale = dpi / 160 on phones and tablets, dpi / 96 on desktops, times the player's UI size). Size classes from the
  canvas: `Layout.Class` Compact (phone, under ~500 u tall), Regular (tablet, laptop), Wide (desktop, 1920 x 1080 is today's
  layout); `Layout.Touch` is separate. Pick the frame inside `Instrument.Build` (it runs again on a class or input change);
  `Layout.UseCompactFrame(Shell.ContentSize)` applies the 1000 x 600 rule; `OnLayout()` re-measures or rebuilds within a class.
  Everything interactive sits inside `Shell.SafeRoot` (safe area); backgrounds may bleed. Touch targets are at least
  `Layout.MinTarget` (44 u, 24 u with a mouse on Wide), text at least 12 u. Pass Wide font constants (`Theme.Fs`, `FsSmall`,
  `FsTiny`, ...) to the Kit text builders, which map them per class; a raw `style.fontSize` uses `Theme.T.*`, spacing
  `Theme.T.Pad/Gap` or `Theme.Sp(wide)`. Modals on Compact are sheets (`Shell.OpenSheet`, commit button in the header);
  confirms are `Shell.Alert`. Precise values use `Kit.Stepper`, on/off uses `Kit.ToggleRow`.
  UI Toolkit has no flex gap: use Kit.Row(gap)/Kit.Col(gap) or margins.
- **Fonts**: Kit.Display (Chakra Petch) for titles, numbers, buttons; Kit.Text/Strong (Noto Sans) for body.
- **Look** (§14): "instrument panel on a warm night bench". Graphite surfaces, 1 px hairlines, 12 px radii, amber for the player's
  actions, the five axis colours for data only, rivals in their fixed colours, the player's company colour for their series.
  Dense but calm, every number readable. Never a placeholder rectangle where a real visual belongs.
- **Explain every number** (pillar 2): a tip (Kit.Tip) on any figure that has a cause. With a mouse it opens on hover; on
  touch a tap opens it (a long-press when the element has its own action), so never put information only in a hover.
  Elements with their own click use `Kit.Click(e, action)` or `Kit.Hit(e)` so a tap does not also open the tip; a tip on a
  container that holds buttons opens when those buttons are tapped, so attach tips to whole rows or cards instead.
  Bench widgets: `Kit.BenchTapTip`, `Kit.BenchTabs`. Every mouse or keyboard action (hover preview, right-click, Del,
  hotkeys) needs an on-screen control; `Kit.Haptic(HapticKind)` is felt on Android only; Android Back goes through `Shell.Back()` (LAYOUT §5.6).
- **Original**: no names, text, layouts or art from other games. Fictional brands only.
- **Local only**: no network calls, no accounts.
- Unity's C# is version 9: no file-scoped namespaces, no records with `init`-only quirks, no raw string literals.

## Checking your work

- Core: `dotnet test Tests/DeviceForge.Core.Tests`
- Balance, after any change to numbers in Core: `pwsh tools/balance.ps1 -Quick` (about a minute, no Unity); without `-Quick` to tune. Targets and results: `research/TUNING.md`
- Client compile check (fast, no Unity): `dotnet build Tests/ClientCheck --artifacts-path <your own scratch folder>`
  (use your own artifacts path when several people build at once). Errors in files you do not own may be someone else's work in progress.
- Full build and screenshots (one at a time, it opens Unity): `pwsh tools/shot.ps1 -Profiles` builds once and runs the phone,
  tablet and desktop presets into `Logs/smoke_phone|_tablet|_desktop` (`-Presets phone-min,tablet-small,regular-min,laptop`
  for more, `-SkipBuild` to reuse the player). Look at every PNG and at `layout` / `layoutCounts` / `layoutViolations`
  in each `smoke_result.json` (R5 = something off screen fails the run). `-Args '-only','Bench'` limits the shots to one screen.
  The smoke also shoots the Compact tabs (Bench, Company, Finance, Market) and Bench states as `state_*`.
- Saves and resume: `pwsh tools/kill-test.ps1` kills the built player at many points, also in the middle of saving, and checks
  what the next normal start brings back (`Logs/kill`). Its files stay out of the player's own save folder.
- By touch: `pwsh tools/shot.ps1 -SkipBuild -Touch lesson,hostile,sloppy,pause,rush,year,monkey,ending` (`-Presets iphone,phone-min,tablet`)
  plays `tools/touch/<name>.txt` from a real first launch with a virtual touch screen (Client/TouchDriver.cs; the commands are in `Do()`).
  Touches go in as touch states at screen positions and are judged by what received them; `Logs/touch_<name>_<preset>/touch.log` has every
  event. The smoke run and LessonDriver send events straight to elements and prove nothing about touch. Pause is simulated (Unity's messages);
  the iOS keyboard, turning the phone and the notch changing sides while it runs are not covered here.
- Android: `pwsh tools/android.ps1` builds the APK and, with a device on adb, installs it and runs the same smoke.
