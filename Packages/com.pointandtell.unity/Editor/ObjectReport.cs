using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PointAndTell
{
    /// Describes an object the way a coding agent needs it: which files to open and what the values are right now.
    internal static class ObjectReport
    {
        const int MaxScripts = 6, MaxFields = 24, MaxPrivate = 12, MaxChanges = 10, MaxNearby = 5;
        const float NearbyReach = 6;
        static readonly Dictionary<Type,bool> own = new Dictionary<Type,bool>();

        // Choosing the object

        /// People click a lid and mean the barrel: the nearest parent with a script of the project, unless it holds half the level.
        internal static GameObject Subject(GameObject target)
        {
            var node = target.transform;
            for (int up = 0; up < 4 && node; up++, node = node.parent)
                if (node.GetComponents<MonoBehaviour>().Any(IsOwn))
                    return up == 0 || node.GetComponentsInChildren<Renderer>().Length <= 64 ? node.gameObject : target;
            return target;
        }

        /// Scripts from the clicked object up to the root. The scripts of the project come first, packages only fill in for them.
        internal static List<MonoBehaviour> Scripts(GameObject clicked)
        {
            var all = new List<MonoBehaviour>();
            for (var node = clicked.transform; node; node = node.parent) all.AddRange(node.GetComponents<MonoBehaviour>().Where(s => s));
            var own = all.Where(IsOwn).ToList();
            return (own.Count > 0 ? own : all).Take(MaxScripts).ToList();
        }

        internal static bool IsOwn(MonoBehaviour script)
        {
            if (!script) return false;
            var type = script.GetType();
            return own.TryGetValue(type,out bool known) ? known : own[type] = Belongs(script);
        }

        static bool Belongs(MonoBehaviour script)
        {
            string path = PathOf(script);
            if (path.StartsWith("Assets/")) return true;
            if (!path.StartsWith("Packages/")) return false;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            return package != null && (package.source == UnityEditor.PackageManager.PackageSource.Embedded || package.source == UnityEditor.PackageManager.PackageSource.Local);
        }

        static string PathOf(MonoBehaviour script) => script ? AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(script)) : "";

        internal static string Label(GameObject subject, GameObject clicked)
        {
            var script = Scripts(clicked).FirstOrDefault(IsOwn);
            return script ? subject.name+"  ·  "+script.GetType().Name : subject.name;
        }

        // Writing

        internal static string Write(GameObject subject, ObjectPicker.Hit hit)
        {
            var clicked = hit.Target;
            var text = new StringBuilder();
            text.Append("Object: ").Append(HierarchyPath(subject.transform));
            string prefab = PrefabFinder.Describe(subject);
            if (prefab != null) text.Append(" (").Append(prefab).Append(')');
            text.AppendLine();
            if (clicked != subject) text.Append("Clicked part: ").AppendLine(HierarchyPath(clicked.transform));
            if (subject.scene.IsValid() && !string.IsNullOrEmpty(subject.scene.path)) text.Append("Scene: ").AppendLine(subject.scene.path);
            var t = subject.transform;
            text.Append("Transform: position ").Append(Show(t.position)).Append(", rotation ").Append(Show(t.eulerAngles)).Append(", scale ").AppendLine(Show(t.lossyScale));
            if (hit.Point.HasValue)
                text.Append("Click: at ").Append(Show(hit.Point.Value)).Append(", ").Append(Show(hit.FromCamera)).Append(" m from camera \"").Append(hit.Camera.name).AppendLine("\"");
            Moment(text);

            var scripts = Scripts(clicked);
            foreach (var script in scripts)
            {
                text.Append("Script: ").Append(script.GetType().Name).Append(" in ").Append(PathOf(script));
                if (script.gameObject != subject) text.Append(", on ").Append(script.name);
                if (!script.enabled) text.Append(", disabled");
                text.AppendLine();
                foreach (var line in Fields(script)) text.Append("    ").AppendLine(line);
                // The inner workings of Unity's own scripts explain nothing.
                var hidden = PathOf(script).StartsWith("Packages/com.unity.") ? new List<string>() : Private(script);
                if (hidden.Count > 0) text.Append("    not in the Inspector: ").AppendLine(string.Join(", ",hidden));
            }

            var others = clicked.GetComponents<Component>().Concat(clicked == subject ? Enumerable.Empty<Component>() : subject.GetComponents<Component>())
                .Where(c => c && !(c is Transform) && !(c is MonoBehaviour)).Select(Short).Distinct().ToList();
            if (others.Count > 0) text.Append("Components: ").AppendLine(string.Join(", ",others));
            if (clicked.TryGetComponent<Renderer>(out var renderer))
            {
                var materials = renderer.sharedMaterials.Where(m => m).Select(Name).Distinct().ToList();
                if (materials.Count > 0) text.Append("Materials: ").AppendLine(string.Join(", ",materials));
            }
            Changes(text,scripts);
            Errors(text);
            return text.ToString().TrimEnd();
        }

        /// For notes about a spot in the world and not about an object: what is missing here, where nobody can walk.
        internal static string WritePlace(ObjectPicker.Hit hit, ObjectPicker.View view)
        {
            var text = new StringBuilder();
            var on = hit.Target ? Subject(hit.Target) : null;
            if (hit.Point.HasValue)
            {
                text.Append("Place: ").Append(Show(hit.Point.Value));
                if (hit.Normal.HasValue) text.Append(", the surface faces ").Append(Facing(hit.Normal.Value));
                text.AppendLine();
            }
            else if (on) text.Append("Place: on the interface, ").Append(Show(new Vector2(view.At.x*100,view.At.y*100),"0")).AppendLine(" % of the screen from the lower left corner");
            else text.AppendLine("Place: in the background, no object is there");
            if (on)
            {
                text.Append("On: ").Append(HierarchyPath(on.transform));
                string prefab = PrefabFinder.Describe(on);
                if (prefab != null) text.Append(" (").Append(prefab).Append(')');
                text.AppendLine();
            }
            if (hit.Point.HasValue)
            {
                var near = Nearby(hit.Point.Value,on);
                if (near.Count > 0) text.Append("Nearby: ").AppendLine(string.Join(", ",near.Select(n => HierarchyPath(n.node.transform)+" "+Show(n.away,"0.0")+" m")));
            }
            var scene = on ? on.scene : UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.IsValid() && !string.IsNullOrEmpty(scene.path)) text.Append("Scene: ").AppendLine(scene.path);
            if (view.Camera)
            {
                text.Append("Camera: \"").Append(view.Camera.name).Append("\" at ").Append(Show(view.Camera.transform.position)).Append(", looks to the place along ").Append(Show(view.Ray.direction));
                if (hit.Point.HasValue) text.Append(", ").Append(Show(hit.FromCamera)).Append(" m away");
                text.AppendLine();
            }
            Moment(text);
            Errors(text);
            return text.ToString().TrimEnd();
        }

        static string Facing(Vector3 n) => Show(n,"0.##")+(n.y > .8f ? ", up" : n.y < -.8f ? ", down" : Mathf.Abs(n.y) < .3f ? ", a wall" : ", a slope");

        /// The objects around a place, so that the agent can say "left of the crate".
        static List<(GameObject node, float away)> Nearby(Vector3 point, GameObject except)
        {
            var found = new Dictionary<GameObject,float>();
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!renderer.enabled || !renderer.isVisible || renderer is ParticleSystemRenderer) continue;
                float away = Mathf.Sqrt(renderer.bounds.SqrDistance(point));
                // Bounds that reach around the place belong to floors and rooms.
                if (away > NearbyReach || away < .001f && renderer.bounds.extents.magnitude > 3) continue;
                var node = Subject(renderer.gameObject);
                if (node == except || found.TryGetValue(node,out float known) && known <= away) continue;
                found[node] = away;
            }
            // Many objects can have the same name, the nearest one is enough.
            return found.OrderBy(p => p.Value).GroupBy(p => HierarchyPath(p.Key.transform)).Take(MaxNearby).Select(g => (g.First().Key,g.First().Value)).ToList();
        }

        static void Moment(StringBuilder text)
        {
            text.Append("Moment: ").Append(Show(Time.time)).Append(" s after the start");
            if (!Mathf.Approximately(Time.timeScale,1)) text.Append(", time scale ").Append(Show(Time.timeScale));
            text.AppendLine();
        }

        static void Changes(StringBuilder text, List<MonoBehaviour> scripts)
        {
            var memory = LastSeconds.Instance;
            if (!memory) return;
            var lines = new List<string>();
            var moved = new HashSet<GameObject>();
            foreach (var script in scripts)
            {
                bool first = moved.Add(script.gameObject);
                foreach (var (name, values) in memory.Changes(script))
                {
                    bool place = name.StartsWith("position ") || name.StartsWith("rotation ");
                    if (place && !first) continue;
                    lines.Add((scripts.Count == 1 ? "" : place ? script.name+" " : script.GetType().Name+".")+name+": "+string.Join(", ",values.Select(v => v is float f ? Show(f,"0.##") : Show(v))));
                }
            }
            if (lines.Count == 0) return;
            text.Append("Changed in the last ").Append(Show(memory.Length,"0.#")).AppendLine(" s, oldest first, the last value is now:");
            foreach (var line in lines.Take(MaxChanges)) text.Append("    ").AppendLine(line);
            if (lines.Count > MaxChanges) text.Append("    ... and ").Append(lines.Count-MaxChanges).AppendLine(" more values");
        }

        static void Errors(StringBuilder text)
        {
            var errors = ErrorLog.Recent();
            if (errors.Count == 0) return;
            text.AppendLine("Errors in the Console just before:");
            foreach (var error in errors) text.Append("    ").AppendLine(error);
        }

        static string Short(Component component)
        {
            string name = component.GetType().Name;
            switch (component)
            {
                case Rigidbody body: return name+" (mass "+Show(body.mass)+(body.isKinematic ? ", kinematic" : ", speed "+Show(body.linearVelocity.magnitude))+")";
                case Animator animator when animator.runtimeAnimatorController: return name+" ("+Name(animator.runtimeAnimatorController)+")";
                case AudioSource audio when audio.clip: return name+" ("+Name(audio.clip)+")";
                case MeshFilter filter when filter.sharedMesh: return name+" ("+Name(filter.sharedMesh)+")";
                default: return name;
            }
        }

        internal static IEnumerable<string> Fields(MonoBehaviour script)
        {
            using var data = new SerializedObject(script);
            var field = data.GetIterator();
            int count = 0;
            bool enter = true;
            while (field.NextVisible(enter))
            {
                enter = field.propertyType == SerializedPropertyType.Generic && !field.isArray && field.depth < 2;
                if (field.name == "m_Script" || enter) continue;
                if (++count > MaxFields)
                {
                    yield return "... more fields in the Inspector";
                    yield break;
                }
                yield return field.propertyPath+": "+(LastSeconds.Secret.IsMatch(field.name) ? "(hidden)" : Show(field));
            }
        }

        /// Simple private values, such as the health that is left. They are often what explains the problem.
        internal static List<string> Private(MonoBehaviour script)
        {
            var found = new List<string>();
            for (var type = script.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                foreach (var field in type.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
                {
                    if (found.Count >= MaxPrivate) return found;
                    bool shown = field.IsPublic ? !field.IsNotSerialized && !field.IsInitOnly : field.IsDefined(typeof(SerializeField));
                    var kind = field.FieldType;
                    if (shown && !field.IsDefined(typeof(HideInInspector)) || !(kind.IsPrimitive || kind.IsEnum || kind == typeof(string) || kind == typeof(Vector2) || kind == typeof(Vector3))) continue;
                    string name = field.Name.StartsWith("<") ? field.Name.Substring(1,field.Name.IndexOf('>')-1) : field.Name;
                    found.Add(name+" = "+(LastSeconds.Secret.IsMatch(name) ? "(hidden)" : Show(field.GetValue(script))));
                }
            return found;
        }

        static string Show(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask: return p.longValue.ToString(CultureInfo.InvariantCulture);
                case SerializedPropertyType.Boolean: return Show(p.boolValue);
                case SerializedPropertyType.Float: return Show(p.doubleValue);
                case SerializedPropertyType.String: return Show(p.stringValue);
                case SerializedPropertyType.Enum: return p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length ? p.enumNames[p.enumValueIndex] : p.intValue.ToString();
                case SerializedPropertyType.Color: return "#"+ColorUtility.ToHtmlStringRGBA(p.colorValue);
                case SerializedPropertyType.Vector2: return Show(p.vector2Value);
                case SerializedPropertyType.Vector3: return Show(p.vector3Value);
                case SerializedPropertyType.Quaternion: return Show(p.quaternionValue.eulerAngles);
                case SerializedPropertyType.ObjectReference: return Name(p.objectReferenceValue);
                case SerializedPropertyType.AnimationCurve: return "curve with "+p.animationCurveValue.length+" keys";
                default: return p.isArray ? p.arraySize+" items" : p.propertyType.ToString();
            }
        }

        internal static string Show(float value, string format) => value.ToString(format,CultureInfo.InvariantCulture);
        static string Show(Vector2 v, string format) => "("+Show(v.x,format)+", "+Show(v.y,format)+")";
        static string Show(Vector3 v, string format) => "("+Show(v.x,format)+", "+Show(v.y,format)+", "+Show(v.z,format)+")";

        static string Show(object value)
        {
            switch (value)
            {
                case null: return "null";
                case bool b: return b ? "true" : "false";
                case float f: return f.ToString("0.###",CultureInfo.InvariantCulture);
                case double d: return d.ToString("0.###",CultureInfo.InvariantCulture);
                case string s: return "\""+(s.Length > 80 ? s.Substring(0,80)+"..." : s).Replace("\n"," ")+"\"";
                case Vector2 v: return "("+Show(v.x)+", "+Show(v.y)+")";
                case Vector3 v: return "("+Show(v.x)+", "+Show(v.y)+", "+Show(v.z)+")";
                default: return Convert.ToString(value,CultureInfo.InvariantCulture);
            }
        }

        static string Name(Object target)
        {
            if (!target) return "none";
            string path = AssetDatabase.GetAssetPath(target);
            if (path.StartsWith("Assets/") || path.StartsWith("Packages/")) return path;
            return target is Component c ? HierarchyPath(c.transform) : target is GameObject g ? HierarchyPath(g.transform) : target.name;
        }

        internal static string HierarchyPath(Transform node)
        {
            string path = node.name;
            for (node = node.parent; node; node = node.parent) path = node.name+"/"+path;
            return path;
        }
    }
}
