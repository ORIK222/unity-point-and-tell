using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PointAndTell
{
    /// Remembers the last seconds of the game: small pictures and the values of the scripts nearby. A single frame cannot show a jerky jump.
    internal sealed class LastSeconds : MonoBehaviour
    {
        internal const int Count = 12, Columns = 4;
        internal const float Step = .25f;
        const int PictureWidth = 384, MaxScripts = 150, MaxFields = 24;

        internal static readonly Regex Secret = new Regex("password|secret|token|credential|api_?key",RegexOptions.IgnoreCase);

        /// Tells the scripts of the project from those of packages. Set by the editor.
        internal static Func<MonoBehaviour,bool> Worth = _ => false;
        internal static bool On = true;
        internal static LastSeconds Instance { get; private set; }

        /// One script and what it held at every moment.
        sealed class Track
        {
            public FieldInfo[] Fields;
            public object[,] Values;
            public Vector3[] Places, Turns;
            public bool[] Known;
        }

        readonly Dictionary<MonoBehaviour,Track> tracks = new Dictionary<MonoBehaviour,Track>();
        readonly Dictionary<Type,FieldInfo[]> fieldsOf = new Dictionary<Type,FieldInfo[]>();
        readonly RenderTexture[] pictures = new RenderTexture[Count];
        readonly float[] times = new float[Count];
        int taken;
        float next;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            foreach (var picture in pictures) if (picture) picture.Release();
        }

        IEnumerator Start()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (On && Time.realtimeSinceStartup >= next) Take();
            }
        }

        /// Called at the end of a frame, when the picture is complete.
        internal void Take()
        {
            if (!On) return;
            next = Time.realtimeSinceStartup+Step;
            if (taken%4 == 0) FindScripts();
            int slot = taken++%Count;
            times[slot] = Time.realtimeSinceStartup;
            Photograph(slot);
            foreach (var (script,track) in tracks)
            {
                track.Known[slot] = script;
                if (!script) continue;
                track.Places[slot] = script.transform.position;
                track.Turns[slot] = script.transform.eulerAngles;
                for (int i = 0; i < track.Fields.Length; i++) track.Values[i,slot] = track.Fields[i].GetValue(script);
            }
        }

        void Photograph(int slot)
        {
            int width = Mathf.Min(PictureWidth,Screen.width), height = Mathf.Max(1,Mathf.RoundToInt(width*Screen.height/(float)Screen.width));
            var picture = pictures[slot];
            if (!picture || picture.width != width || picture.height != height)
            {
                if (picture) picture.Release();
                pictures[slot] = picture = new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB) { hideFlags = HideFlags.HideAndDontSave };
            }
            // The smaller copies of the frame that the graphics card makes keep thin lines from flickering away.
            var whole = RenderTexture.GetTemporary(new RenderTextureDescriptor(Screen.width,Screen.height,RenderTextureFormat.ARGB32,0) { sRGB = true,useMipMap = true,autoGenerateMips = false });
            whole.filterMode = FilterMode.Trilinear;
            ScreenCapture.CaptureScreenshotIntoRenderTexture(whole);
            whole.GenerateMips();
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(whole,picture,new Vector2(1,-1),new Vector2(0,1));
            else Graphics.Blit(whole,picture);
            RenderTexture.ReleaseTemporary(whole);
        }

        void FindScripts()
        {
            foreach (var gone in tracks.Keys.Where(s => !s).ToList()) tracks.Remove(gone);
            var eye = Camera.main;
            var near = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(Worth);
            if (eye)
            {
                var from = eye.transform.position;
                near = near.OrderBy(s => (s.transform.position-from).sqrMagnitude);
            }
            var chosen = new HashSet<MonoBehaviour>(near.Take(MaxScripts));
            foreach (var far in tracks.Keys.Where(s => !chosen.Contains(s)).ToList()) tracks.Remove(far);
            foreach (var script in chosen)
            {
                if (tracks.ContainsKey(script)) continue;
                var fields = FieldsOf(script.GetType());
                tracks[script] = new Track { Fields = fields,Values = new object[fields.Length,Count],Places = new Vector3[Count],Turns = new Vector3[Count],Known = new bool[Count] };
            }
        }

        FieldInfo[] FieldsOf(Type type)
        {
            if (fieldsOf.TryGetValue(type,out var known)) return known;
            var found = new List<FieldInfo>();
            for (var t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                found.AddRange(t.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly).Where(f =>
                    (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType == typeof(Vector2) || f.FieldType == typeof(Vector3)) && !Secret.IsMatch(f.Name)));
            return fieldsOf[type] = found.Take(MaxFields).ToArray();
        }

        // Reading

        /// Places in the ring from the oldest moment to the newest.
        IEnumerable<int> Slots()
        {
            for (int i = Mathf.Max(0,taken-Count); i < taken; i++) yield return i%Count;
        }

        /// From the oldest picture to the newest.
        internal float Length => taken < 2 ? 0 : times[(taken-1)%Count]-times[Slots().First()];

        internal int Pictures => Mathf.Min(taken,Count);

        /// What changed, with one value for every moment. Empty if the script is not known or stood still.
        internal List<(string name, object[] values)> Changes(MonoBehaviour script)
        {
            var found = new List<(string,object[])>();
            if (!script || !tracks.TryGetValue(script,out var track)) return found;
            var slots = Slots().Where(s => track.Known[s]).ToArray();
            if (slots.Length < 3) return found;
            for (int axis = 0; axis < 3; axis++) Moved("position ",track.Places,axis,.01f);
            for (int axis = 0; axis < 3; axis++) Moved("rotation ",track.Turns,axis,.5f);
            for (int i = 0; i < track.Fields.Length; i++)
            {
                var values = slots.Select(s => track.Values[i,s]).ToArray();
                if (values.Distinct().Count() < 2) continue;
                string name = track.Fields[i].Name;
                found.Add((name.StartsWith("<") ? name.Substring(1,name.IndexOf('>')-1) : name,values));
            }
            return found;

            void Moved(string name, Vector3[] places, int axis, float least)
            {
                var values = slots.Select(s => places[s][axis]).ToArray();
                if (values.Max()-values.Min() >= least) found.Add((name+"xyz"[axis],values.Cast<object>().ToArray()));
            }
        }

        /// All pictures in one, oldest first, from left to right and from top to bottom.
        internal Texture2D Strip()
        {
            var slots = Slots().Where(s => pictures[s]).ToArray();
            if (slots.Length < 2) return null;
            const int Gap = 4;
            int w = pictures[slots[slots.Length-1]].width, h = pictures[slots[slots.Length-1]].height, rows = (slots.Length+Columns-1)/Columns;
            var all = new Texture2D(Columns*w+(Columns-1)*Gap,rows*h+(rows-1)*Gap,TextureFormat.RGB24,false) { hideFlags = HideFlags.HideAndDontSave };
            all.SetPixels32(new Color32[all.width*all.height]);
            var active = RenderTexture.active;
            for (int i = 0; i < slots.Length; i++)
            {
                var picture = pictures[slots[i]];
                // The window changed its size in the meantime.
                if (picture.width != w || picture.height != h) continue;
                RenderTexture.active = picture;
                all.ReadPixels(new Rect(0,0,w,h),i%Columns*(w+Gap),(rows-1-i/Columns)*(h+Gap),false);
            }
            RenderTexture.active = active;
            return all;
        }
    }
}
