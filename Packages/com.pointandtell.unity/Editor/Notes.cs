using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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
            /// Stays the same when other notes are deleted, because the agent may already be working with it.
            public int Number;
            public string Comment, About, Report, Picture, Strip;
            public bool Place, Done;
            /// Where the click was in the picture, from 0 to 1 from the lower left corner.
            public Vector2 Spot;
        }

        [Serializable]
        sealed class Store
        {
            public List<Note> Items = new List<Note>();
        }

        static readonly Regex Mark = new Regex(@"^\s*(?:[-*]\s*)?\[([ xX])\]\s*(\d+)\.",RegexOptions.Multiline);

        static string folder = "Library/PointAndTell";
        static string Data => folder+"/notes.json";
        static string Readable => folder+"/notes.md";
        static Store store;
        static DateTime seen;

        /// Grows with every change, so that windows know when to draw themselves again.
        internal static int Revision { get; private set; }

        /// Another folder, so that the tests leave the real notes alone.
        internal static string Use(string other)
        {
            string before = folder;
            folder = other;
            store = null;
            Revision++;
            return before;
        }

        static Store Loaded
        {
            get
            {
                if (store == null)
                {
                    store = File.Exists(Data) ? JsonUtility.FromJson<Store>(File.ReadAllText(Data)) : null;
                    store ??= new Store();
                    // Version 0.1 had no numbers.
                    foreach (var note in store.Items) if (note.Number == 0) note.Number = Next(store);
                    seen = default;
                }
                ReadMarks();
                return store;
            }
        }

        static int Next(Store from) => from.Items.Count == 0 ? 1 : from.Items.Max(n => n.Number)+1;

        /// Agents tick off what they have done in the readable file.
        static void ReadMarks()
        {
            var changed = File.Exists(Readable) ? File.GetLastWriteTimeUtc(Readable) : default;
            if (changed == seen) return;
            string text = "";
            try
            {
                if (changed != default) text = File.ReadAllText(Readable);
            }
            catch (IOException)
            {
                // The agent is writing right now. There will be another look soon.
                return;
            }
            seen = changed;
            bool any = false;
            foreach (Match mark in Mark.Matches(text))
            {
                var note = store.Items.Find(n => n.Number.ToString() == mark.Groups[2].Value);
                bool done = mark.Groups[1].Value != " ";
                if (note == null || note.Done == done) continue;
                note.Done = done;
                any = true;
            }
            if (!any) return;
            File.WriteAllText(Data,JsonUtility.ToJson(store,true));
            Revision++;
        }

        internal static IReadOnlyList<Note> All => Loaded.Items;
        internal static int Open => All.Count(n => !n.Done);

        internal static Note Add(string comment, string report, byte[] png, string about = "", bool place = false, string strip = null, Vector2 spot = default)
        {
            var note = new Note { Number = Next(Loaded),Comment = comment.Trim(),About = about,Report = report,Place = place,Strip = strip,Spot = spot };
            if (png != null) note.Picture = Keep(png,".png");
            Loaded.Items.Add(note);
            Save();
            return note;
        }

        /// Saves a picture next to the notes and returns its path.
        internal static string Keep(byte[] picture, string ending)
        {
            Directory.CreateDirectory(folder);
            string name = folder+"/"+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff").Replace(' ','_'), path = name+ending;
            for (int i = 2; File.Exists(path); i++) path = name+"_"+i+ending;
            File.WriteAllBytes(path,picture);
            return path;
        }

        internal static void Edit(Note note, string comment)
        {
            if (note.Comment == comment.Trim()) return;
            note.Comment = comment.Trim();
            Save();
        }

        internal static void Tick(Note note, bool done)
        {
            ReadMarks();
            note.Done = done;
            Save();
        }

        internal static void Delete(params Note[] gone)
        {
            ReadMarks();
            store.Items.RemoveAll(gone.Contains);
            // Notes of the same moment share the pictures of the last seconds.
            foreach (string path in gone.SelectMany(n => new[] { n.Picture,n.Strip }).Distinct())
                if (!string.IsNullOrEmpty(path) && !store.Items.Any(n => n.Picture == path || n.Strip == path)) File.Delete(path);
            Save();
        }

        /// Forgets the notes and deletes their pictures.
        internal static void Clear() => Delete(Loaded.Items.ToArray());

        static void Save()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Data,JsonUtility.ToJson(store,true));
            // For agents that can read files.
            if (store.Items.Count > 0) File.WriteAllText(Readable,Write(true));
            else File.Delete(Readable);
            seen = File.Exists(Readable) ? File.GetLastWriteTimeUtc(Readable) : default;
            Revision++;
        }

        internal static void Copy() => EditorGUIUtility.systemCopyBuffer = Text();

        /// What is still to be done, ready to paste.
        internal static string Text()
        {
            _ = Loaded;
            return Write(false);
        }

        static string Write(bool withDone)
        {
            var text = new StringBuilder();
            text.AppendLine("Notes from the running Unity game. Each one was left by clicking in the Game view.");
            text.AppendLine("The values are live and are lost when Play Mode stops, so change the script, the prefab or the scene file. Paths start at the project folder.");
            text.Append("When a note is done, change its [ ] to [x] in ").Append(Readable).AppendLine(". The person then sees what to check in the game.");
            foreach (var note in store.Items.Where(n => !n.Done))
            {
                text.AppendLine().Append("- [ ] ").Append(note.Number).Append(". ").AppendLine(Title(note));
                foreach (var line in note.Report.Split('\n')) text.Append("   ").AppendLine(line.TrimEnd());
                if (!string.IsNullOrEmpty(note.Picture)) text.Append("   Picture, the ").Append(note.Place ? "place is circled: " : "object is outlined: ").AppendLine(note.Picture);
                if (!string.IsNullOrEmpty(note.Strip)) text.Append("   The seconds before in small pictures, about ").Append(ObjectReport.Show(LastSeconds.Step,"0.##")).Append(" s apart, oldest first, for notes about movement: ").AppendLine(note.Strip);
            }
            var done = store.Items.Where(n => n.Done).ToList();
            if (!withDone || done.Count == 0) return text.ToString();
            text.AppendLine().AppendLine("Done:");
            foreach (var note in done) text.Append("- [x] ").Append(note.Number).Append(". ").AppendLine(Title(note));
            return text.ToString();
        }

        static string Title(Note note) => string.IsNullOrEmpty(note.Comment) ? "(no comment, look at this "+(note.Place ? "place)" : "object)") : note.Comment;
    }
}
