using System.Linq;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace PointAndTell
{
    /// Freezes the running game, shows the frozen frame over the Game view and lets the game go on afterwards.
    [InitializeOnLoad]
    internal static class PointMode
    {
        const string Id = "Point and Tell/Point at Something", Menu = "Tools/Point and Tell/", Forgetful = "PointAndTell.ForgetLastSeconds";

        /// The key belongs to the running game only, so that it stays free for everything else in the editor.
        sealed class WhilePlaying : IShortcutContext
        {
            public bool active => EditorApplication.isPlaying && (overlay == null || !overlay.Writing) && EditorWindow.focusedWindow is EditorWindow w && IsGame(w);
        }

        static PointOverlay overlay;
        static EditorWindow window;
        static bool starting, wasPaused, wasVisible;
        static CursorLockMode wasLocked;
        static double closedAt;

        internal static PointOverlay Overlay => overlay;

        static PointMode()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) ErrorLog.Forget();
                else if (state == PlayModeStateChange.EnteredPlayMode) Watch();
                else if (state == PlayModeStateChange.ExitingPlayMode) End();
            };
            EditorApplication.pauseStateChanged += state =>
            {
                if (state == PauseState.Unpaused) End();
            };
            ErrorLog.Watch();
            ShortcutManager.RegisterContext(new WhilePlaying());
            ShortcutManager.instance.shortcutBindingChanged += _ => ReadKey();
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlaying) Watch();
            };
        }

        static void Watch()
        {
            starting = false;
            ReadKey();
            LastSeconds.Worth = ObjectReport.IsOwn;
            LastSeconds.On = !EditorPrefs.GetBool(Forgetful);
            GameWatcher.Pressed = () =>
            {
                // The key that closed the frozen picture reaches the game a moment later.
                if (EditorApplication.timeSinceStartup-closedAt > .3) Begin();
            };
            _ = GameWatcher.Instance;
            PointButton.Show();
        }

        /// The Game view keeps shortcuts from the editor while it plays, so the game listens for the same key itself.
        static void ReadKey()
        {
            var keys = ShortcutManager.instance.GetShortcutBinding(Id).keyCombinationSequence.ToArray();
            GameWatcher.Key = keys.Length == 1 ? keys[0].keyCode : KeyCode.None;
            var held = keys.Length == 1 ? keys[0].modifiers : ShortcutModifiers.None;
            bool mac = Application.platform == RuntimePlatform.OSXEditor, action = (held & ShortcutModifiers.Action) != 0;
            GameWatcher.Alt = (held & ShortcutModifiers.Alt) != 0;
            GameWatcher.Shift = (held & ShortcutModifiers.Shift) != 0;
            GameWatcher.Command = mac && action;
            GameWatcher.Control = !mac && action || (held & ShortcutModifiers.Control) != 0;
            KeyName = keys.Length != 1 ? "" : (GameWatcher.Control ? "Ctrl+" : "")+(GameWatcher.Command ? "Cmd+" : "")+
                (GameWatcher.Alt ? mac ? "Option+" : "Alt+" : "")+(GameWatcher.Shift ? "Shift+" : "")+keys[0].keyCode;
        }

        /// For people, "Tab" or "Ctrl+P". Empty if the shortcut was removed.
        internal static string KeyName { get; private set; } = "";

        [Shortcut(Id,typeof(WhilePlaying),KeyCode.Tab)]
        static void Toggle()
        {
            if (overlay != null) End();
            else Begin();
        }

        [MenuItem(Menu+"Point at Something",priority = 1)]
        static void PointItem() => Toggle();

        [MenuItem(Menu+"Point at Something",true)]
        static bool CanPoint() => EditorApplication.isPlaying;

        [MenuItem(Menu+"Notes",priority = 2)]
        static void ListItem() => NotesWindow.Open();

        [MenuItem(Menu+"Copy Notes",priority = 20)]
        static void CopyItem() => Notes.Copy();

        [MenuItem(Menu+"Copy Notes",true)]
        static bool CanCopy() => Notes.Open > 0;

        [MenuItem(Menu+"Delete Notes",priority = 21)]
        static void ClearItem() => Notes.Clear();

        [MenuItem(Menu+"Delete Notes",true)]
        static bool CanClear() => Notes.All.Count > 0;

        const string Remember = Menu+"Remember the Last Seconds";

        [MenuItem(Remember,priority = 41)]
        static void RememberItem()
        {
            bool on = EditorPrefs.GetBool(Forgetful);
            EditorPrefs.SetBool(Forgetful,!on);
            LastSeconds.On = on;
        }

        [MenuItem(Remember,true)]
        static bool CanRemember()
        {
            UnityEditor.Menu.SetChecked(Remember,!EditorPrefs.GetBool(Forgetful));
            return true;
        }

        internal static void Begin()
        {
            if (!EditorApplication.isPlaying || overlay != null || starting) return;
            if (!GameView()) EditorApplication.ExecuteMenuItem("Window/General/Game");
            starting = true;
            wasPaused = EditorApplication.isPaused;
            GameWatcher.Instance.Grab(Freeze);
            // A paused game draws no frame on its own.
            if (wasPaused) EditorApplication.Step();
        }

        static void Freeze(Texture2D frame)
        {
            starting = false;
            window = GameView();
            if (!window)
            {
                Object.Destroy(frame);
                return;
            }
            EditorApplication.isPaused = true;
            ErrorLog.Freeze();
            wasLocked = Cursor.lockState;
            wasVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            overlay = new PointOverlay(frame);
            overlay.Closed += End;
            window.rootVisualElement.Add(overlay);
            window.Focus();
            overlay.Focus();
        }

        internal static void End()
        {
            starting = false;
            if (overlay == null) return;
            var closing = overlay;
            overlay = null;
            closedAt = EditorApplication.timeSinceStartup;
            closing.RemoveFromHierarchy();
            closing.Release();
            Cursor.lockState = wasLocked;
            Cursor.visible = wasVisible;
            if (closing.Added > 0)
            {
                Notes.Copy();
                if (window) window.ShowNotification(new GUIContent(Notes.Open == 1 ? "Note copied.\nPaste it to your agent." : Notes.Open+" notes copied.\nPaste them to your agent."),2);
            }
            if (EditorApplication.isPlaying && EditorApplication.isPaused && !wasPaused) EditorApplication.isPaused = false;
        }

        static bool IsGame(EditorWindow w) => w.GetType().FullName == "UnityEditor.GameView" || w.GetType().FullName == "UnityEditor.DeviceSimulation.SimulatorWindow";

        internal static EditorWindow GameView()
        {
            var views = Resources.FindObjectsOfTypeAll<EditorWindow>().Where(IsGame).ToList();
            // A tab behind another one has no size on screen that can be trusted, the focused one certainly does.
            return views.FirstOrDefault(w => w.hasFocus) ?? views.FirstOrDefault();
        }
    }
}
