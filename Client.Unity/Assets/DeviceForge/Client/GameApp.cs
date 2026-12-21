using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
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
            SmokeDir = Arg("-smoke");
            if (SmokeDir != null)
            {
                SmokeRunner.EnableHeadlessHudIfNoDisplay(Document.panelSettings);
                Session.OverrideSaveDir = System.IO.Path.Combine(SmokeDir, "saves");
            }
            var root = Document.rootVisualElement;
            root.styleSheets.Add(Style);
            root.style.flexGrow = 1;

            ScreenMaterial.SetTexture("_BaseMap", DevicePreview.Wallpaper(256, 512, new Color(0.10f, 0.12f, 0.35f), new Color(0.02f, 0.02f, 0.06f)));
            Preview = DevicePreview.Create(BodyMaterial, ScreenMaterial, GlassMaterial, 1024, 1024);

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

            if (SmokeDir == null && !Session.Load("auto_latest")) Flows.OpenNewGame(Shell, true);
            else if (SmokeDir != null) Session.NewGame(42, "Pip & Co.", 0);
            Shell.Show(ScreenId.Home);
            Shell.RefreshAll();

            if (SmokeDir != null)
            {
                var runner = gameObject.AddComponent<SmokeRunner>();
                runner.OutputDir = SmokeDir;
            }
        }

        /// <summary>Screens are found by name so a screen file can be added without touching this one.</summary>
        private static App.Instrument Make(string typeName)
        {
            var t = Type.GetType("DeviceForge.Client.Screens." + typeName);
            if (t != null) return (App.Instrument)Activator.CreateInstance(t);
            return new PlaceholderScreen(typeName.Replace("Screen", ""));
        }

        private void OnWeek(List<GameEvent> evs)
        {
            Shell.OnWeek(evs);
            Flows.HandleEvents(Shell, evs);
        }

        private void Update()
        {
            Tween.Update();
            Session.Update(Time.unscaledDeltaTime);
            Shell?.CurrentScreen?.Update();
            HandleKeys();
        }

        private void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || Shell == null) return;
            if (Document.rootVisualElement.panel?.focusController?.focusedElement is TextField) return;
            if (kb.escapeKey.wasPressedThisFrame) { if (Shell.ModalOpen) Shell.CloseTopModal(); else if (Shell.Current != ScreenId.Home) Shell.Show(ScreenId.Home); else Flows.OpenMenu(Shell); }
            if (Shell.ModalOpen) return;
            if (kb.spaceKey.wasPressedThisFrame) Session.TogglePause();
            if (kb.digit1Key.wasPressedThisFrame) Session.SetSpeed(1);
            if (kb.digit2Key.wasPressedThisFrame) Session.SetSpeed(2);
            if (kb.digit3Key.wasPressedThisFrame) Session.SetSpeed(3);
            if (kb.digit4Key.wasPressedThisFrame) Session.SetSpeed(4);
            Key[] fk = { Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9 };
            for (int i = 0; i < fk.Length; i++) if (kb[fk[i]].wasPressedThisFrame) Shell.Show((ScreenId)i);
        }

        private void OnApplicationQuit()
        {
            if (Session.G != null && SmokeDir == null) Session.Save("auto_latest");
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
