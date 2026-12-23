using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Indie.Audit.Tests")]
namespace Indie.Audit
{
    [Serializable]
    internal class Entry
    {
        public string path, sha256 = "";
        public long bytes;
        public bool duplicate, candidate;
        public List<string> missingScripts = new(), missingReferences = new(), errors = new();

        public string Details()
        {
            var notes = new List<string>();
            if (duplicate) notes.Add("Duplicate SHA-256 " + sha256);
            if (candidate) notes.Add("No incoming dependency found. Verify dynamic use before acting.");
            foreach (var s in missingScripts) notes.Add("Missing script / component: " + s);
            foreach (var s in missingReferences) notes.Add("Missing reference: " + s);
            foreach (var s in errors) notes.Add("Incomplete: " + s);
            return string.Join("\n", notes);
        }
    }

    [Serializable]
    internal class Report
    {
        public string utc = DateTime.UtcNow.ToString("o"), unity = "";
        public long totalBytes;
        public bool complete, dependenciesComplete = true;
        public List<Entry> assets = new();

        static string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";

        public void WriteCsv(TextWriter writer)
        {
            writer.WriteLine("Path,Bytes,SHA256,Duplicate,PotentiallyUnused,MissingComponents,MissingReferences,Errors,Complete,DependenciesComplete");
            foreach (var a in assets)
                writer.WriteLine(string.Join(",", Quote(a.path), a.bytes.ToString(CultureInfo.InvariantCulture),
                    Quote(a.sha256), a.duplicate, a.candidate, Quote(string.Join(" | ", a.missingScripts)),
                    Quote(string.Join(" | ", a.missingReferences)), Quote(string.Join(" | ", a.errors)), complete, dependenciesComplete));
        }

        public void Save(string path, bool csv)
        {
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new StreamWriter(tmp, false, new UTF8Encoding(csv)))
                    if (csv) WriteCsv(writer);
                    else writer.Write(JsonUtility.ToJson(this, true));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}
