using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PointAndTell
{
    /// The list of notes: what is still to be done, and what the agent has done and a person should check in the game.
    internal sealed class NotesWindow : EditorWindow
    {
        const int ThumbWidth = 112, ThumbHeight = 64;
        static readonly Color Accent = new Color(1,.62f,.1f), Quiet = new Color(.6f,.6f,.6f);

        readonly Dictionary<string,Texture2D> thumbs = new Dictionary<string,Texture2D>();
        Label summary;
        Button copy, clean;
        ScrollView list;
        int shown = -1;

        internal static void Open()
        {
            var window = GetWindow<NotesWindow>("Notes");
            window.minSize = new Vector2(320,200);
            window.Show();
        }

        void CreateGUI()
        {
            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.flexShrink = 0;
            bar.style.paddingLeft = 6;
            bar.style.paddingTop = bar.style.paddingBottom = 3;
            summary = new Label();
            summary.style.flexGrow = 1;
            bar.Add(summary);
            copy = new Button(() =>
            {
                Notes.Copy();
                ShowNotification(new GUIContent(Notes.Open == 1 ? "Note copied" : Notes.Open+" notes copied"),1);
            }) { text = "Copy",tooltip = "Copy what is still to be done, for your agent" };
            clean = new Button(() => Notes.Delete(Notes.All.Where(n => n.Done).ToArray())) { text = "Delete Done",tooltip = "Delete the notes that are ticked" };
            bar.Add(copy);
            bar.Add(clean);
            rootVisualElement.Add(bar);
            list = new ScrollView();
            list.style.flexGrow = 1;
            rootVisualElement.Add(list);
            shown = -1;
            Refresh();
            // The agent ticks notes in a file, nobody tells the window about it.
            rootVisualElement.schedule.Execute(Refresh).Every(500);
        }

        void OnDisable()
        {
            foreach (var thumb in thumbs.Values) DestroyImmediate(thumb);
            thumbs.Clear();
        }

        void Refresh()
        {
            var all = Notes.All;
            if (shown == Notes.Revision) return;
            // Do not pull the text field away from under the person.
            if (shown >= 0 && rootVisualElement.panel?.focusController?.focusedElement is VisualElement focused && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null)) return;
            shown = Notes.Revision;
            var open = all.Where(n => !n.Done).ToList();
            var done = all.Where(n => n.Done).ToList();
            summary.text = all.Count == 0 ? "" : open.Count+" to do"+(done.Count > 0 ? ", "+done.Count+" to check" : "");
            copy.SetEnabled(open.Count > 0);
            clean.SetEnabled(done.Count > 0);
            foreach (string gone in thumbs.Keys.Where(p => all.All(n => n.Picture != p)).ToList())
            {
                DestroyImmediate(thumbs[gone]);
                thumbs.Remove(gone);
            }
            list.Clear();
            if (all.Count == 0)
            {
                var empty = new Label("No notes yet.\n\nPress Play, then "+(PointMode.KeyName.Length > 0 ? PointMode.KeyName+" or " : "")+"the Point button in the Game view, and click what is wrong.");
                empty.style.whiteSpace = WhiteSpace.Normal;
                empty.style.color = Quiet;
                empty.style.marginLeft = empty.style.marginRight = empty.style.marginTop = 14;
                list.Add(empty);
                return;
            }
            foreach (var note in open) list.Add(Row(note));
            if (done.Count == 0) return;
            var title = new Label("Done, check it in the game");
            title.style.color = Accent;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginLeft = 8;
            title.style.marginTop = 10;
            title.style.marginBottom = 4;
            list.Add(title);
            foreach (var note in done) list.Add(Row(note));
        }

        VisualElement Row(Notes.Note note)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingLeft = 6;
            row.style.paddingRight = 4;
            row.style.paddingTop = row.style.paddingBottom = 5;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new Color(0,0,0,.25f);

            var tick = new Toggle { value = note.Done,tooltip = note.Done ? "Still wrong? Untick it and it goes to your agent again" : "Tick it when it is done" };
            tick.RegisterValueChangedCallback(e => Notes.Tick(note,e.newValue));
            row.Add(tick);

            var picture = new Button(() =>
            {
                if (File.Exists(note.Picture)) EditorUtility.OpenWithDefaultApp(note.Picture);
            }) { tooltip = "Open the picture" };
            picture.style.width = ThumbWidth;
            picture.style.height = ThumbHeight;
            picture.style.flexShrink = 0;
            picture.style.backgroundImage = Thumb(note);
            picture.style.backgroundColor = Color.black;
            picture.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            picture.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat,Repeat.NoRepeat);
            picture.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            picture.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            if (note.Done) picture.style.opacity = .55f;
            row.Add(picture);

            var words = new VisualElement();
            words.style.flexGrow = words.style.flexShrink = 1;
            var about = new Label(note.Number+".  "+(string.IsNullOrEmpty(note.About) ? note.Place ? "a place" : "an object" : note.About));
            about.style.color = Quiet;
            about.style.marginLeft = 4;
            about.style.overflow = Overflow.Hidden;
            words.Add(about);
            var comment = new TextField { value = note.Comment,multiline = true,isDelayed = true,tooltip = "Click to change the note" };
            comment.style.whiteSpace = WhiteSpace.Normal;
            comment.RegisterValueChangedCallback(e => Notes.Edit(note,e.newValue));
            words.Add(comment);
            row.Add(words);

            row.Add(new Button(() => Notes.Delete(note)) { text = "×",tooltip = "Delete this note" });
            return row;
        }

        /// The part of the picture around the click, or else all thumbnails look the same.
        Texture2D Thumb(Notes.Note note)
        {
            string path = note.Picture;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            if (thumbs.TryGetValue(path,out var known) && known) return known;
            var whole = new Texture2D(2,2) { hideFlags = HideFlags.HideAndDontSave };
            whole.LoadImage(File.ReadAllBytes(path));
            int w = ThumbWidth*2, h = ThumbHeight*2;
            float wide = Mathf.Min(1,whole.height*w/(float)(h*whole.width)), part = note.Spot == Vector2.zero ? 1 : .45f;
            var size = new Vector2(wide*part,wide*part*whole.width*h/(w*whole.height));
            var from = note.Spot == Vector2.zero ? (Vector2.one-size)*.5f : Vector2.Max(Vector2.zero,Vector2.Min(Vector2.one-size,note.Spot-size*.5f));
            var target = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var active = RenderTexture.active;
            Graphics.Blit(whole,target,size,from);
            RenderTexture.active = target;
            var small = new Texture2D(w,h,TextureFormat.RGB24,false) { hideFlags = HideFlags.HideAndDontSave };
            small.ReadPixels(new Rect(0,0,w,h),0,0,false);
            small.Apply(false);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            DestroyImmediate(whole);
            return thumbs[path] = small;
        }
    }
}
