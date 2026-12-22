using System;
using System.Collections;
using UnityEngine;
#if POINT_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PointAndTell
{
    /// Hidden object in the running game. Waits for the key and hands over the finished frame, interface included.
    /// This assembly exists in the editor only, so nothing of it gets into a build.
    [AddComponentMenu("")]
    internal sealed class GameWatcher : MonoBehaviour
    {
        /// The editor keeps these equal to the shortcut in Edit > Shortcuts.
        internal static KeyCode Key = KeyCode.Tab;
        internal static bool Control, Alt, Shift, Command;
        internal static Action Pressed;

        static GameWatcher instance;

        internal static GameWatcher Instance
        {
            get
            {
                if (instance) return instance;
                var node = new GameObject("Point and Tell") { hideFlags = HideFlags.HideAndDontSave };
                DontDestroyOnLoad(node);
                node.AddComponent<LastSeconds>();
                return instance = node.AddComponent<GameWatcher>();
            }
        }

        void Update()
        {
            if (KeyDown()) Pressed?.Invoke();
        }

        internal void Grab(Action<Texture2D> done) => StartCoroutine(AtEndOfFrame(done));

        static IEnumerator AtEndOfFrame(Action<Texture2D> done)
        {
            yield return new WaitForEndOfFrame();
            if (LastSeconds.Instance) LastSeconds.Instance.Take();
            done(Clean(ScreenCapture.CaptureScreenshotAsTexture()));
        }

        /// The screenshot holds sRGB colours but is not marked so, which washes it out in linear projects. Its alpha means nothing.
        static Texture2D Clean(Texture2D shot)
        {
            var frame = new Texture2D(shot.width,shot.height,TextureFormat.RGB24,false) { hideFlags = HideFlags.HideAndDontSave };
            frame.SetPixels32(shot.GetPixels32());
            frame.Apply(false);
            Destroy(shot);
            return frame;
        }

#if POINT_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        static KeyCode known;
        static Key key;

        static bool KeyDown()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            if (known != Key)
            {
                known = Key;
                key = Translate(Key);
            }
            return key != UnityEngine.InputSystem.Key.None && keyboard[key].wasPressedThisFrame &&
                keyboard.ctrlKey.isPressed == Control && keyboard.altKey.isPressed == Alt && keyboard.shiftKey.isPressed == Shift &&
                (keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed) == Command;
        }

        internal static Key Translate(KeyCode code)
        {
            string name = code.ToString();
            if (name.StartsWith("Alpha")) name = "Digit"+name.Substring(5);
            else if (name.StartsWith("Keypad")) name = "Numpad"+name.Substring(6);
            else if (code == KeyCode.BackQuote) name = "Backquote";
            else if (code == KeyCode.Return) name = "Enter";
            return Enum.TryParse(name,out Key found) ? found : UnityEngine.InputSystem.Key.None;
        }
#else
        static bool KeyDown() => Input.GetKeyDown(Key) && Held(KeyCode.LeftControl,KeyCode.RightControl) == Control &&
            Held(KeyCode.LeftAlt,KeyCode.RightAlt) == Alt && Held(KeyCode.LeftShift,KeyCode.RightShift) == Shift &&
            Held(KeyCode.LeftCommand,KeyCode.RightCommand) == Command;

        static bool Held(KeyCode left, KeyCode right) => Input.GetKey(left) || Input.GetKey(right);
#endif
    }
}
