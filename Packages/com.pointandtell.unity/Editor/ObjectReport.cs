using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PointAndTell
{
    /// Describes an object the way a coding agent needs it: which files to open and what the values are right now.
    internal static class ObjectReport
    {
        const int MaxScripts = 6, MaxFields = 24, MaxPrivate = 12;
        static readonly Regex Secret = new Regex("password|secret|token|credential|api_?key",RegexOptions.IgnoreCase);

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
            text.Append("Moment: ").Append(Show(Time.time)).Append(" s after the start");
            if (!Mathf.Approximately(Time.timeScale,1)) text.Append(", time scale ").Append(Show(Time.timeScale));
            text.AppendLine();

            foreach (var script in Scripts(clicked))
            {
                text.Append("Script: ").Append(script.GetType().Name).Append(" in ").Append(PathOf(script));
                if (script.gameObject != subject) text.Append(", on ").Append(script.name);
                if (!script.enabled) text.Append(", disabled");
                text.AppendLine();
                foreach (var line in Fields(script)) text.Append("    ").AppendLine(line);
                var hidden = Private(script);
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
            return text.ToString().TrimEnd();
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
                yield return field.propertyPath+": "+(Secret.IsMatch(field.name) ? "(hidden)" : Show(field));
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
                    found.Add(name+" = "+(Secret.IsMatch(name) ? "(hidden)" : Show(field.GetValue(script))));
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
