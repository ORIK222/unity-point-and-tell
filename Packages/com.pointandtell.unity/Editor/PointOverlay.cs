using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace PointAndTell
{
    /// The frozen frame with everything that is drawn on top of it.
    internal sealed class PointOverlay : VisualElement
    {
        const float BarHeight = 26;
        const int PictureSize = 1568;
        static readonly Color Accent = new Color(1,.62f,.1f), Dark = new Color(.11f,.11f,.12f,.94f);

        internal event Action Closed;
        /// Notes left since the game was frozen.
        internal int Added { get; private set; }
        internal bool Writing => writing;
        internal GameObject Subject => subject;
        internal int FrameWidth => frame.width;
        internal int FrameHeight => frame.height;

        readonly Texture2D frame, glow;
        readonly ObjectPicker picker;
        readonly VisualElement picture = new VisualElement(), shine = new VisualElement(), pins = new VisualElement();
        readonly Label tag = new Label(), count = new Label();
        readonly VisualElement box = new VisualElement();
        readonly TextField comment = new TextField();
        Rect area;
        ObjectPicker.Hit hit;
        GameObject subject;
        Vector2 clicked;
        bool[] mask;
        bool writing;

        internal PointOverlay(Texture2D frame)
        {
            this.frame = frame;
            picker = new ObjectPicker(frame.width,frame.height);
            glow = new Texture2D(picker.Width,picker.Height,TextureFormat.RGBA32,false) { hideFlags = HideFlags.HideAndDontSave,filterMode = FilterMode.Bilinear };

            focusable = true;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0;
            style.backgroundColor = Color.black;

            foreach (var layer in new[] { picture,shine,pins })
            {
                layer.style.position = Position.Absolute;
                layer.pickingMode = PickingMode.Ignore;
                Add(layer);
            }
            picture.style.backgroundImage = frame;
            shine.style.backgroundImage = glow;
            shine.visible = false;

            Add(Bar());
            Tag(tag);
            tag.visible = false;
            Add(tag);
            Add(Box());

            RegisterCallback<GeometryChangedEvent>(_ => Arrange());
            RegisterCallback<PointerMoveEvent>(e => { if (!writing) Hover(e.localPosition); });
            RegisterCallback<PointerDownEvent>(Down);
            RegisterCallback<WheelEvent>(e =>
            {
                Climb(e.delta.y < 0);
                e.StopPropagation();
            });
            RegisterCallback<KeyDownEvent>(KeyDown,TrickleDown.TrickleDown);
            ShowCount();
        }

        internal void Release()
        {
            Object.DestroyImmediate(frame);
            Object.DestroyImmediate(glow);
        }

        // Building

        VisualElement Bar()
        {
            var bar = new VisualElement();
            bar.style.position = Position.Absolute;
            bar.style.left = bar.style.right = bar.style.top = 0;
            bar.style.height = BarHeight;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.backgroundColor = new Color(.16f,.16f,.17f);
            bar.style.paddingLeft = 8;
            bar.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            var help = new Label("Click an object and say what is wrong.  Wheel: parent.  Right click: behind.");
            help.style.color = new Color(.85f,.85f,.85f);
            help.style.flexGrow = help.style.flexShrink = 1;
            help.style.overflow = Overflow.Hidden;
            bar.Add(help);
            count.style.color = Accent;
            count.style.marginLeft = 10;
            count.style.marginRight = 6;
            bar.Add(count);
            bar.Add(new Button(() =>
            {
                Notes.Clear();
                Added = 0;
                pins.Clear();
                ShowCount();
            }) { text = "Start Over",tooltip = "Delete all notes" });
            bar.Add(new Button(() => Closed?.Invoke()) { text = "Back to the Game",tooltip = "Copy the notes and go on playing (Esc)" });
            return bar;
        }

        VisualElement Box()
        {
            box.style.position = Position.Absolute;
            box.style.width = 320;
            box.style.backgroundColor = Dark;
            box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = box.style.paddingBottom = 6;
            Round(box);
            box.visible = false;
            box.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            comment.style.marginBottom = 4;
            box.Add(comment);
            var hint = new Label("Enter saves, Esc cancels");
            hint.style.color = new Color(.7f,.7f,.7f);
            hint.style.fontSize = 10;
            hint.style.marginLeft = 4;
            box.Add(hint);
            return box;
        }

        static void Tag(Label label)
        {
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.backgroundColor = Dark;
            label.style.color = Color.white;
            label.style.paddingLeft = label.style.paddingRight = 7;
            label.style.paddingTop = label.style.paddingBottom = 3;
            Round(label);
        }

        static void Round(VisualElement element) => element.style.borderTopLeftRadius = element.style.borderTopRightRadius =
            element.style.borderBottomLeftRadius = element.style.borderBottomRightRadius = 5;

        void Arrange()
        {
            var room = new Rect(0,BarHeight,layout.width,Mathf.Max(1,layout.height-BarHeight));
            float scale = Mathf.Min(room.width/frame.width,room.height/frame.height);
            area = new Rect(0,0,frame.width*scale,frame.height*scale) { center = room.center };
            foreach (var layer in new[] { picture,shine,pins })
            {
                layer.style.left = area.x;
                layer.style.top = area.y;
                layer.style.width = area.width;
                layer.style.height = area.height;
            }
        }

        void ShowCount() => count.text = Notes.All.Count == 0 ? "" : Notes.All.Count == 1 ? "1 note" : Notes.All.Count+" notes";

        // Pointing

        /// From a place in the overlay to a pixel of the game.
        Vector2 ToPixel(Vector2 at) => new Vector2((at.x-area.x)/area.width*frame.width,(1-(at.y-area.y)/area.height)*frame.height);

        internal Vector2 FromPixel(Vector2 pixel) => new Vector2(area.x+pixel.x/frame.width*area.width,area.y+(1-pixel.y/frame.height)*area.height);

        internal void Hover(Vector2 at)
        {
            clicked = ToPixel(at);
            if (picker.TryPick(clicked,out hit)) Choose(ObjectReport.Subject(hit.Target));
            else Choose(null);
            tag.style.left = Mathf.Min(at.x+14,Mathf.Max(0,layout.width-tag.layout.width-4));
            tag.style.top = Mathf.Min(at.y+16,Mathf.Max(0,layout.height-tag.layout.height-4));
        }

        void Choose(GameObject next)
        {
            if (next == subject) return;
            subject = next;
            tag.visible = shine.visible = subject;
            if (!subject) return;
            tag.text = ObjectReport.Label(subject,hit.Target);
            mask = picker.Mask(subject);
            var colors = new Color32[mask.Length];
            Color32 fill = new Color(Accent.r,Accent.g,Accent.b,.22f), edge = Accent;
            int w = picker.Width;
            for (int i = 0; i < mask.Length; i++) if (mask[i]) colors[i] = Edge(mask,i,w,1) ? edge : fill;
            glow.SetPixels32(colors);
            glow.Apply(false);
        }

        /// Up to the parent or back down towards the clicked part.
        void Climb(bool up)
        {
            if (!subject) return;
            if (up)
            {
                if (subject.transform.parent) Choose(subject.transform.parent.gameObject);
                return;
            }
            var node = hit.Target.transform;
            while (node && node.parent != subject.transform) node = node.parent;
            if (node) Choose(node.gameObject);
        }

        void Down(PointerDownEvent e)
        {
            Hover(e.localPosition);
            if (e.button == 1)
            {
                if (hit.Target) picker.Hide(hit.Target);
                else picker.ShowAll();
                subject = null;
                Hover(e.localPosition);
            }
            else if (e.button == 0 && subject) Open(e.localPosition);
            e.StopPropagation();
        }

        internal void Open(Vector2 at)
        {
            writing = true;
            box.visible = true;
            box.style.left = Mathf.Clamp(at.x+14,4,Mathf.Max(4,layout.width-326));
            box.style.top = Mathf.Clamp(at.y+44,BarHeight+4,Mathf.Max(BarHeight+4,layout.height-64));
            comment.schedule.Execute(() => comment.Focus());
        }

        void CloseBox()
        {
            writing = false;
            box.visible = false;
            comment.value = "";
            Focus();
        }

        void KeyDown(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Escape)
            {
                if (writing) CloseBox();
                else Closed?.Invoke();
            }
            else if (!writing && e.keyCode == GameWatcher.Key && e.keyCode != KeyCode.None) Closed?.Invoke();
            else if (writing && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)) Save(comment.value);
            else if (e.character != '\n' && e.character != '\r') return;
            e.StopImmediatePropagation();
        }

        internal void Save(string text)
        {
            if (!subject) return;
            Notes.Add(text,ObjectReport.Write(subject,hit),Picture());
            Added++;
            Notes.Copy();
            var pin = new Label(Notes.All.Count.ToString());
            Tag(pin);
            pin.style.backgroundColor = Accent;
            pin.style.color = Color.black;
            pin.style.left = clicked.x/frame.width*area.width-9;
            pin.style.top = (1-clicked.y/frame.height)*area.height-10;
            pins.Add(pin);
            ShowCount();
            CloseBox();
        }

        // The picture for the agent

        static bool Edge(bool[] mask, int i, int width, int reach)
        {
            int x = i%width;
            return x < reach || x >= width-reach || i < width*reach || i >= mask.Length-width*reach ||
                !mask[i-reach] || !mask[i+reach] || !mask[i-width*reach] || !mask[i+width*reach];
        }

        /// The frame with the object outlined, small enough for any agent to read.
        byte[] Picture()
        {
            float scale = Mathf.Min(1,PictureSize/(float)Mathf.Max(frame.width,frame.height));
            int w = Mathf.RoundToInt(frame.width*scale), h = Mathf.RoundToInt(frame.height*scale);
            var target = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            Graphics.Blit(frame,target);
            var active = RenderTexture.active;
            RenderTexture.active = target;
            var small = new Texture2D(w,h,TextureFormat.RGB24,false);
            small.ReadPixels(new Rect(0,0,w,h),0,0,false);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);

            var large = new bool[w*h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) large[y*w+x] = mask[y*picker.Height/h*picker.Width+x*picker.Width/w];
            var colors = small.GetPixels32();
            Color32 line = Accent;
            for (int i = 0; i < large.Length; i++) if (large[i] && Edge(large,i,w,3)) colors[i] = line;
            small.SetPixels32(colors);
            byte[] png = small.EncodeToPNG();
            Object.DestroyImmediate(small);
            return png;
        }
    }
}
