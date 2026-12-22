using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PointAndTell
{
    /// Unity forgets which prefab an object came from once the game runs. The id of the object still tells:
    /// it is the id inside the prefab, XORed with the id of the prefab instance in the scene file.
    internal static class PrefabFinder
    {
        const ulong Positive = 0x7fffffffffffffff;

        sealed class Content
        {
            public DateTime Written;
            public readonly HashSet<ulong> Objects = new HashSet<ulong>();
            public readonly List<(ulong Id, string Source)> Instances = new List<(ulong,string)>();
        }

        static readonly Dictionary<string,Content> read = new Dictionary<string,Content>();

        internal static string Describe(GameObject target)
        {
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(target);
            if (!string.IsNullOrEmpty(path)) return "from "+path;
            string scene = target.scene.IsValid() ? target.scene.path : null;
            if (!string.IsNullOrEmpty(scene))
            {
                var chain = Find(scene,GlobalObjectId.GetGlobalObjectIdSlow(target).targetObjectId);
                if (chain.Count > 0) return "from "+string.Join(", which is built on ",chain);
            }
            for (var node = target.transform; node; node = node.parent)
            {
                int end = node.name.IndexOf("(Clone)",StringComparison.Ordinal);
                if (end <= 0) continue;
                string name = node.name.Substring(0,end);
                var same = AssetDatabase.FindAssets("t:Prefab "+name).Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileNameWithoutExtension(p) == name).ToList();
                return same.Count == 0 ? null : "spawned while playing, probably from "+string.Join(" or ",same.Take(3));
            }
            return null;
        }

        /// The prefab in the scene or prefab file that holds the object, then the nested prefab or the base of the variant, and so on.
        internal static List<string> Find(string file, ulong id)
        {
            var chain = new List<string>();
            id &= Positive;
            while (id != 0 && chain.Count < 8)
            {
                var next = Read(file).Instances.FirstOrDefault(i => Contains(i.Source,(i.Id^id)&Positive,0));
                if (next.Source == null) break;
                chain.Add(next.Source);
                file = next.Source;
                id = (next.Id^id)&Positive;
            }
            return chain;
        }

        static bool Contains(string file, ulong id, int depth)
        {
            var content = Read(file);
            return content.Objects.Contains(id) || depth < 8 && content.Instances.Any(i => Contains(i.Source,(i.Id^id)&Positive,depth+1));
        }

        static Content Read(string file)
        {
            var written = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : default;
            if (read.TryGetValue(file,out var content) && content.Written == written) return content;
            read[file] = content = new Content { Written = written };
            if (written == default) return content;
            if (!file.EndsWith(".prefab") && !file.EndsWith(".unity"))
            {
                // Models are not text, their ids come from the importer.
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(file);
                if (model)
                    foreach (var part in model.GetComponentsInChildren<Transform>(true))
                        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(part.gameObject,out _,out long id)) content.Objects.Add((ulong)id&Positive);
                return content;
            }
            ulong instance = 0;
            foreach (string line in File.ReadLines(file))
            {
                if (line.StartsWith("--- !u!",StringComparison.Ordinal))
                {
                    var words = line.Split(' ');
                    ulong id = words.Length > 2 && long.TryParse(words[2].TrimStart('&'),NumberStyles.Integer,CultureInfo.InvariantCulture,out long number) ? (ulong)number&Positive : 0;
                    instance = words[1] == "!u!1001" ? id : 0;
                    if (words[1] == "!u!1" && words.Length == 3) content.Objects.Add(id);
                }
                else if (instance != 0 && line.StartsWith("  m_SourcePrefab:",StringComparison.Ordinal))
                {
                    int guid = line.IndexOf("guid: ",StringComparison.Ordinal);
                    string source = guid < 0 ? "" : AssetDatabase.GUIDToAssetPath(line.Substring(guid+6,32));
                    if (source.Length > 0) content.Instances.Add((instance,source));
                }
            }
            return content;
        }
    }
}
