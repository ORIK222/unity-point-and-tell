using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PointAndTell
{
    /// The button in the corner of the Game view, for those who do not want to remember a key.
    internal static class PointButton
    {
        const string Menu = "Tools/Point and Tell/Show Button in Game View", Hidden = "PointAndTell.ButtonHidden";

        static Button button;
        static double next;

        internal static void Show()
        {
            EditorApplication.update -= Place;
            EditorApplication.update += Place;
        }

        /// The Game view can be closed, opened and swapped for the simulator while the game runs.
        static void Place()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup+.25;
            var window = EditorApplication.isPlaying && !EditorPrefs.GetBool(Hidden) ? PointMode.GameView() : null;
            if (!window)
            {
                button?.RemoveFromHierarchy();
                if (!EditorApplication.isPlaying) EditorApplication.update -= Place;
                return;
            }
            button ??= Create();
            if (button.parent != window.rootVisualElement) window.rootVisualElement.Insert(0,button);
            button.text = PointMode.KeyName.Length > 0 ? "Point ("+PointMode.KeyName+")" : "Point";
        }

        static Button Create()
        {
            var made = new Button(PointMode.Begin) { name = "point-and-tell",tooltip = "Freeze the game, click an object and tell your agent what is wrong",focusable = false };
            var s = made.style;
            s.position = Position.Absolute;
            s.right = 10;
            s.top = 30;
            s.height = 26;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = 12;
            s.backgroundColor = new Color(1,.62f,.1f);
            s.color = Color.black;
            s.unityFontStyleAndWeight = FontStyle.Bold;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 0;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 13;
            return made;
        }

        [MenuItem(Menu,priority = 40)]
        static void Switch()
        {
            EditorPrefs.SetBool(Hidden,!EditorPrefs.GetBool(Hidden));
            next = 0;
        }

        [MenuItem(Menu,true)]
        static bool Check()
        {
            UnityEditor.Menu.SetChecked(Menu,!EditorPrefs.GetBool(Hidden));
            return true;
        }
    }
}
