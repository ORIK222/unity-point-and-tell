using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace PointAndTell
{
    /// The latest errors of the running game. What broke a moment ago is often what the person is pointing at.
    internal static class ErrorLog
    {
        const int Kept = 60, Shown = 3;
        internal const float Seconds = 10;
        static readonly Regex Place = new Regex(@"\(at (?:\./)?(.+?\.cs):(\d+)\)");

        static readonly List<(DateTime at, string text, string file, string line)> errors = new List<(DateTime,string,string,string)>();
        static DateTime frozen;

        /// Listens from the start: the first errors come before the editor says that the game is running.
        internal static void Watch()
        {
            Application.logMessageReceivedThreaded -= Hear;
            Application.logMessageReceivedThreaded += Hear;
        }

        internal static void Forget()
        {
            lock (errors) errors.Clear();
            frozen = default;
        }

        /// Notes tell how long before this moment something went wrong.
        internal static void Freeze() => frozen = DateTime.UtcNow;

        internal static void Hear(string message, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            string first = message.Split('\n')[0].Trim();
            if (first.Length > 200) first = first.Substring(0,200)+"...";
            // The first line of code that is not from Unity or an installed package.
            var match = Place.Matches(stack ?? "").Cast<Match>().FirstOrDefault(m => !m.Value.Contains("Library/PackageCache/") && !m.Value.Contains("/bokken/"));
            lock (errors)
            {
                errors.Add((DateTime.UtcNow,first,match != null ? match.Groups[1].Value : "",match != null ? match.Groups[2].Value : ""));
                if (errors.Count > Kept) errors.RemoveAt(0);
            }
        }

        /// Packages outside of the project come with their whole path.
        static string Short(string file) => Path.IsPathRooted(file) ? FileUtil.GetLogicalPath(file) : file;

        /// The newest first, the same error only once.
        internal static List<string> Recent()
        {
            var now = frozen == default ? DateTime.UtcNow : frozen;
            lock (errors)
                return errors.Where(e => e.at <= now && (now-e.at).TotalSeconds <= Seconds).GroupBy(e => (e.text,e.file,e.line)).OrderByDescending(g => g.Max(e => e.at)).Take(Shown)
                    .Select(g => g.Key.text+(g.Key.file.Length > 0 ? " (at "+Short(g.Key.file)+":"+g.Key.line+")" : "")+", "+(g.Count() > 1 ? g.Count()+" times, the last " : "")+
                        ObjectReport.Show((float)(now-g.Max(e => e.at)).TotalSeconds,"0.#")+" s before").ToList();
        }
    }
}
