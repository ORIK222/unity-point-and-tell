using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace PointAndTell.Tests
{
    /// The whole way in the running game. Needs an editor with a window, so it is skipped in batch mode.
    public sealed class LiveTests
    {
        const string Temp = "Temp/PointAndTellLive";

        [UnityTest]
        public IEnumerator FreezesPicksCopiesAndGoesOn()
        {
            if (Application.isBatchMode) Assert.Ignore("There is no Game view in batch mode.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var camera = new GameObject("Eye",typeof(Camera));
            camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor = new Color32(90,120,60,255);
            camera.transform.position = new Vector3(0,0,-6);
            var barrel = new GameObject("Barrel",typeof(TestBarrel));
            GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform.parent = barrel.transform;

#if POINT_UGUI
            var canvas = new GameObject("Canvas",typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var heart = new GameObject("Heart",typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
            heart.SetParent(canvas.transform,false);
            heart.anchorMin = heart.anchorMax = heart.pivot = Vector2.one;
            heart.sizeDelta = new Vector2(60,40);
#endif

            yield return new EnterPlayMode();
            Application.runInBackground = true;
            string folder = Notes.Use(Temp), clipboard = EditorGUIUtility.systemCopyBuffer;
            Notes.Clear();
            Cursor.lockState = CursorLockMode.Locked;
            yield return null;

            // A barrel that hops to the side and loses its strength, and an error on the way.
            var moving = GameObject.Find("Barrel");
            for (int i = 0; i < 5; i++)
            {
                moving.transform.position = new Vector3(i*.05f,0,0);
                moving.GetComponent<TestBarrel>().Hurt(1);
                for (float until = Time.realtimeSinceStartup+.3f; Time.realtimeSinceStartup < until;) yield return null;
            }
            LogAssert.Expect(LogType.Error,"The barrel is empty");
            Debug.LogError("The barrel is empty");

            PointMode.Begin();
            for (int i = 0; i < 600 && (PointMode.Overlay == null || PointMode.Overlay.layout.width < 1 || float.IsNaN(PointMode.Overlay.layout.width)); i++) yield return null;
            var overlay = PointMode.Overlay;
            Assert.That(overlay,Is.Not.Null,"the frame was not captured");
            yield return null;
            Assert.That(EditorApplication.isPaused);
            Assert.That(Cursor.lockState,Is.EqualTo(CursorLockMode.None));

#if POINT_UGUI
            overlay.Hover(overlay.FromPixel(new Vector2(overlay.FrameWidth-30,overlay.FrameHeight-20)));
            Assert.That(overlay.Subject ? overlay.Subject.name : null,Is.EqualTo("Heart"));
            overlay.Hover(overlay.FromPixel(new Vector2(overlay.FrameWidth-30,20)));
            Assert.That(overlay.Subject,Is.Null);
#endif
            overlay.Hover(overlay.FromPixel(new Vector2(overlay.FrameWidth*.5f,overlay.FrameHeight*.5f)));
            bool own = ObjectReport.IsOwn(GameObject.Find("Barrel").GetComponent<TestBarrel>());
            Assert.That(overlay.Subject ? overlay.Subject.name : null,Is.EqualTo(own ? "Barrel" : "Cylinder"));
            overlay.Save("explodes too weakly");
            overlay.Hover(overlay.FromPixel(new Vector2(20,20)));
            overlay.SetPlace(true);
            overlay.Save("add clouds");
            PointMode.End();
            string text = EditorGUIUtility.systemCopyBuffer, picture = Notes.All.Count == 2 ? Notes.All[0].Picture : null, strip = Notes.All.Count == 2 ? Notes.All[1].Strip : null;
            bool saved = picture != null && File.Exists(picture), remembered = strip != null && File.Exists(strip) && Notes.All[0].Strip == strip;
            Color32 corner = default, before = default;
            if (remembered)
            {
                var image = new Texture2D(2,2);
                image.LoadImage(File.ReadAllBytes(strip));
                before = image.GetPixel(5,image.height-5);
                Object.DestroyImmediate(image);
            }
            if (saved)
            {
                var image = new Texture2D(2,2);
                image.LoadImage(File.ReadAllBytes(picture));
                corner = image.GetPixel(5,5);
                Object.DestroyImmediate(image);
            }
            EditorGUIUtility.systemCopyBuffer = clipboard;
            Notes.Clear();
            Notes.Use(folder);

            Assert.That(text,Does.Contain("1. explodes too weakly").And.Contain("TestBarrel.cs").And.Contain("m from camera \"Eye\""));
            Assert.That(saved);
            Assert.That(new[] { (int)corner.r,corner.g,corner.b },Is.EqualTo(new[] { 90,120,60 }).Within(3),"the colours of the picture");
            Assert.That(text,Does.Contain("2. add clouds").And.Contain("Place: in the background").And.Contain("the place is circled"));
            Assert.That(text,Does.Contain("Errors in the Console just before:").And.Match(@"The barrel is empty \(at Packages/com\.pointandtell\.unity/Tests/LiveTests\.cs:\d+\)"));
            Assert.That(remembered,"both notes share the pictures of the last seconds");
            Assert.That(new[] { (int)before.r,before.g,before.b },Is.EqualTo(new[] { 90,120,60 }).Within(5),"the colours of the last seconds");
            // Scripts of installed packages are not watched.
            if (own) Assert.That(text,Does.Match(@"position x: [^\n]*0\.1, [^\n]*0\.2").And.Match(@"health: [^\n]*34, [^\n]*32"));
            Assert.That(PointMode.Overlay,Is.Null);
            Assert.That(EditorApplication.isPaused,Is.False);
            yield return new ExitPlayMode();
        }
    }
}
