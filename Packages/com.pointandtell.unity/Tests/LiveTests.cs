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
            PointMode.End();
            string text = EditorGUIUtility.systemCopyBuffer, picture = Notes.All.Count == 1 ? Notes.All[0].Picture : null;
            bool saved = picture != null && File.Exists(picture);
            Color32 corner = default;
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
            Assert.That(PointMode.Overlay,Is.Null);
            Assert.That(EditorApplication.isPaused,Is.False);
            yield return new ExitPlayMode();
        }
    }
}
