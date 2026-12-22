using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PointAndTell
{
    /// The notes left so far. They are kept in the Library folder, so they outlive Play Mode and stay out of version control.
    internal static class Notes
    {
        [Serializable]
        internal sealed class Note
        {
            public string Comment, Report, Picture;
        }

        [Serializable]
        sealed class Store
        {
            public List<Note> Items = new List<Note>();
        }

        static string folder = "Library/PointAndTell";
        static string File => folder+"/notes.json";
        static Store store;

        /// Another folder, so that the tests leave the real notes alone.
        internal static string Use(string other)
        {
            string before = folder;
            folder = other;
            store = null;
            return before;
        }

        static Store Loaded
        {
            get
            {
                if (store != null) return store;
                store = System.IO.File.Exists(File) ? JsonUtility.FromJson<Store>(System.IO.File.ReadAllText(File)) : null;
                return store ??= new Store();
            }
        }

        internal static IReadOnlyList<Note> All => Loaded.Items;

        internal static Note Add(string comment, string report, byte[] png)
        {
            Directory.CreateDirectory(folder);
            var note = new Note { Comment = comment.Trim(), Report = report };
            if (png != null)
            {
                note.Picture = folder+"/"+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff").Replace(' ','_')+".png";
                System.IO.File.WriteAllBytes(note.Picture,png);
            }
            Loaded.Items.Add(note);
            Save();
            return note;
        }

        /// Forgets the notes and deletes their pictures.
        internal static void Clear()
        {
            foreach (var note in Loaded.Items.Where(n => !string.IsNullOrEmpty(n.Picture))) System.IO.File.Delete(note.Picture);
            Loaded.Items.Clear();
            Save();
        }

        static void Save()
        {
            Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(File,JsonUtility.ToJson(Loaded,true));
            // The same text as in the clipboard, for agents that can read files.
            if (All.Count > 0) System.IO.File.WriteAllText(folder+"/notes.md",Text());
            else System.IO.File.Delete(folder+"/notes.md");
        }

        internal static void Copy() => EditorGUIUtility.systemCopyBuffer = Text();

        internal static string Text()
        {
            var text = new StringBuilder();
            text.AppendLine("Notes from the running Unity game. Each one was left by clicking an object in the Game view.");
            text.AppendLine("The values are live and are lost when Play Mode stops, so change the script, the prefab or the scene file. Paths start at the project folder.");
            for (int i = 0; i < All.Count; i++)
            {
                var note = All[i];
                text.AppendLine().Append(i+1).Append(". ").AppendLine(note.Comment.Length > 0 ? note.Comment : "(no comment, look at this object)");
                foreach (var line in note.Report.Split('\n')) text.Append("   ").AppendLine(line.TrimEnd());
                if (!string.IsNullOrEmpty(note.Picture)) text.Append("   Picture, the object is outlined: ").AppendLine(note.Picture);
            }
            return text.ToString();
        }
    }
}
