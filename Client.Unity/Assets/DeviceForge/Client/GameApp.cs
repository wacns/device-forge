using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// Entry point: builds the shell and screens from code, runs the clock, turns game events into
    /// toasts and modals, handles keys, and starts the scripted run when asked (-smoke &lt;dir&gt;).
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public UIDocument Document;
        public StyleSheet Style;
        public Material BodyMaterial, GlassMaterial, ScreenMaterial;

        public static GameApp I { get; private set; }
        public Shell Shell { get; private set; }
        public DevicePreview Preview { get; private set; }
        public string SmokeDir { get; private set; }

        private void Awake() { I = this; }

        private void Start()
        {
            Application.targetFrameRate = 60;
            SmokeDir = Arg("-smoke") ?? SmokeRunner.PlatformSmokeDir();
#if UNITY_EDITOR
            // play mode: scale a copy, so the Panel asset on disk keeps its settings
            Document.panelSettings = Instantiate(Document.panelSettings);
#endif
            if (SmokeDir == null) Prefs.Load();
            // the panel scale, size class, input profile and safe area must be known before anything is built
            Layout.Init(Document.panelSettings);
            if (SmokeDir != null)
            {
                SmokeRunner.EnableHeadlessHudIfNoDisplay(Document.panelSettings);
                Session.OverrideSaveDir = System.IO.Path.Combine(SmokeDir, "saves");
            }
            string killTest = SmokeDir == null ? KillTest.Prepare(Document.panelSettings) : null;   // tools/kill-test.ps1 only
            string touchRun = SmokeDir == null && killTest == null ? TouchDriver.Prepare(Document.panelSettings) : null;   // tools/shot.ps1 -Touch only
            var root = Document.rootVisualElement;
            Layout.Track(root);
            Finger.Install(root);   // first of all listeners: it decides what counts as a press
            root.styleSheets.Add(Style);
            root.style.flexGrow = 1;

            ScreenMaterial.SetTexture("_BaseMap", DevicePreview.Wallpaper(256, 512, new Color(0.10f, 0.12f, 0.35f), new Color(0.02f, 0.02f, 0.06f)));
            Preview = DevicePreview.Create(BodyMaterial, ScreenMaterial, GlassMaterial, 512, 512);   // a starting hint: the texture sizes itself to the largest preview

            var audio = gameObject.AddComponent<AudioSource>();
            Sfx.Source = audio;
            Synth.Attach();

            Shell = new Shell(root);
            Shell.Register(ScreenId.Home, new HomeScreen());
            Shell.Register(ScreenId.Bench, Make("BenchScreen"));
            Shell.Register(ScreenId.Research, Make("ResearchScreen"));
            Shell.Register(ScreenId.Market, Make("MarketScreen"));
            Shell.Register(ScreenId.Products, Make("ProductsScreen"));
            Shell.Register(ScreenId.Offers, Make("OffersScreen"));
            Shell.Register(ScreenId.Company, Make("CompanyScreen"));
            Shell.Register(ScreenId.Finance, Make("FinanceScreen"));
            Shell.MenuRequested += () => Flows.OpenMenu(Shell);
            AppInits.RunAll(Shell);

            Session.OnChanged += () => Shell.RefreshAll();
            Session.OnWeek += OnWeek;
            Session.Hold = () => Shell.ModalOpen;

            if (SmokeDir != null) ResumeState.OverrideDir = SmokeDir;
            Flows.BackFirst = Lesson.HandleBack;
            if (SmokeDir != null)
            {
                Session.NewGame(42, "Pip & Co.", 0);
                Shell.Show(ScreenId.Home);
                Shell.RefreshAll();
            }
            else Open(killTest != null);

            if (SmokeDir != null)
            {
                var runner = gameObject.AddComponent<SmokeRunner>();
                runner.OutputDir = SmokeDir;
            }
            KillTest.Attach(gameObject, killTest);
            TouchDriver.Attach(gameObject, touchRun);
        }

        /// <summary>
        /// What the player sees first (docs/VISUAL.md §3.9, §4.1). The very first time: no title and no form, straight to the
        /// unfinished phone on the bench. A lesson, a bankrupt company, or play that the system cut off a short while ago
        /// goes on where it was. Otherwise the title, over the loaded game.
        /// </summary>
        private void Open(bool scripted)
        {
            bool loaded = Session.LoadLatest();
            if (!loaded && ShelfStore.Load().Entries.Count == 0)
            {
                ulong seed = (ulong)UnityEngine.Random.Range(1000, 99999);
                Session.NewGame(new NewGameOptions { Seed = seed, Tutorial = true, RunId = Session.NewRunId() });
                Flows.Enter(Shell);
                return;
            }
            if (loaded && (scripted || Session.G.S.Bankrupt || Session.G.TutorialOn || ResumeState.Interrupted())) Flows.Enter(Shell, true);
            else
            {
                Shell.Show(ScreenId.Home);
                Shell.RefreshAll();
                TitleScreen.Open(Shell, () => Flows.Enter(Shell, true));
            }
            if (loaded && Session.LoadedFallback) Shell.Toast(Session.FallbackNote, Theme.Lime, "icons/act_save");
        }

        /// <summary>Screens are found by name so a screen file can be added without touching this one.</summary>
        private static App.Instrument Make(string typeName)
        {
            var t = Type.GetType("DeviceForge.Client.Screens." + typeName);
            if (t != null) return (App.Instrument)Activator.CreateInstance(t);
            // a missing screen type is an error (so a smoke run fails): on IL2CPP it can mean the linker stripped it
            Debug.LogError("[DeviceForge] Screen type not found: " + typeName + " (stripped by the linker, or not written yet)");
            return new PlaceholderScreen(typeName.Replace("Screen", ""));
        }

        private void OnWeek(List<GameEvent> evs)
        {
            Shell.OnWeek(evs);
            Flows.HandleEvents(Shell, evs);
        }

        private void Update()
        {
            Layout.Poll();
            Tween.Update();
            Session.Update(Time.unscaledDeltaTime);
            Shell?.UpdateScreen();
            if (Shell != null) Flows.PumpCards(Shell);
            HandleKeys();
        }

        private void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || Shell == null) return;
            if (kb.anyKey.wasPressedThisFrame) Shell.HideResumeLine();
            if (Document.rootVisualElement.panel?.focusController?.focusedElement is TextField) return;
            if (kb.escapeKey.wasPressedThisFrame) Back();
            if (Tutorial.Lesson.Locked) return;   // the lesson lights one control: no shortcut goes round it
            if (Shell.ModalOpen) return;
            if (kb.spaceKey.wasPressedThisFrame) Session.TogglePause();
            if (kb.digit1Key.wasPressedThisFrame) Session.SetSpeed(1);
            if (kb.digit2Key.wasPressedThisFrame) Session.SetSpeed(2);
            if (kb.digit3Key.wasPressedThisFrame) Session.SetSpeed(3);
            if (kb.digit4Key.wasPressedThisFrame) Session.SetSpeed(4);
            Key[] fk = { Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9 };
            for (int i = 0; i < fk.Length; i++) if (kb[fk[i]].wasPressedThisFrame) Shell.Show((ScreenId)i);
        }

        /// <summary>
        /// Esc on Windows, the system Back button/gesture on Android (the Input System reports it as Escape).
        /// Same order on every platform (docs/LAYOUT.md §5.6, Shell.Back): gesture, tip, set piece, top modal, drawer /
        /// selection, then the Lab, then the menu. The game never exits on Back.
        /// </summary>
        public void Back()
        {
            if (Shell == null) return;
            Shell.Back();
        }

        private void OnApplicationQuit()
        {
            if (Session.G != null && SmokeDir == null && Session.Save("auto_latest")) ResumeState.Write(Shell, true);
        }

        // Mobile OSes kill backgrounded apps without a quit message: save whenever the app is suspended or loses focus.
        private void OnApplicationPause(bool paused)
        {
            if (paused) Suspend(); else Session.Resumed();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Suspend(); else Session.Resumed();
        }

        private void Suspend()
        {
            Finger.CancelAll();   // a finger that was down when the app lost the screen presses nothing
            if (SmokeDir != null) return;
            PlayerPrefs.Save();
            if (Session.G == null) return;
            if (Session.SaveOnSuspend("auto_latest")) ResumeState.Write(Shell);
        }

        public static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        public static bool Flag(string name)
        {
            foreach (var a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }
    }
}
