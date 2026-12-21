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
- **Layout**: 1920 x 1080 reference. The instrument area is about 1800 x 960 after the rail (72), top bar (60) and ticker (32).
  UI Toolkit has no flex gap: use Kit.Row(gap)/Kit.Col(gap) or margins.
- **Fonts**: Kit.Display (Chakra Petch) for titles, numbers, buttons; Kit.Text/Strong (Noto Sans) for body.
- **Look** (§14): "instrument panel on a warm night bench". Graphite surfaces, 1 px hairlines, 12 px radii, amber for the player's
  actions, the five axis colours for data only, rivals in their fixed colours, the player's company colour for their series.
  Dense but calm, every number readable. Never a placeholder rectangle where a real visual belongs.
- **Explain every number** (pillar 2): a hover tip (Kit.Tip) on any figure that has a cause.
- **Original**: no names, text, layouts or art from other games. Fictional brands only.
- **Local only**: no network calls, no accounts.
- Unity's C# is version 9: no file-scoped namespaces, no records with `init`-only quirks, no raw string literals.

## Checking your work

- Core: `dotnet test Tests/DeviceForge.Core.Tests`
- Client compile check (fast, no Unity): `dotnet build Tests/ClientCheck --artifacts-path <your own scratch folder>`
  (use your own artifacts path when several people build at once). Errors in files you do not own may be someone else's work in progress.
- Full build and screenshots (one at a time, it opens Unity): `pwsh tools/shot.ps1 -Width 1920 -Height 1080`
  then look at `Logs/smoke/*.png`. `-Args '-only','Bench'` limits the shots to one screen.
