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
        public int group, groupSize;
        public long extraBytes;
        public List<string> linkedScripts = new(), unlinkedScripts = new();
        public bool NeedsReview => linkedScripts.Count + unlinkedScripts.Count > 0;
        public List<string> missingScripts = new(), missingReferences = new(), errors = new();

        public string Details()
        {
            var notes = new List<string>();
            if (duplicate) notes.Add($"Group {group} / {groupSize} identical files. Compare import settings and references before consolidating. SHA-256 {sha256}");
            foreach (var s in linkedScripts) notes.Add("Linked hidden object with unresolved script. Check package dependencies and Inspector. " + s);
            foreach (var s in unlinkedScripts) notes.Add("Hidden object with unresolved script. No incoming link found in this file. Check for template data. " + s);
            if (candidate) notes.Add("No incoming dependency found. Verify dynamic use before acting.");
            foreach (var s in missingScripts) notes.Add("Missing script or component. Check its script and original .meta file. " + s);
            foreach (var s in missingReferences) notes.Add("Unresolved target. Check the field in Inspector or restore its asset and .meta file. " + s);
            foreach (var s in errors) notes.Add("Incomplete: " + s);
            return string.Join("\n", notes);
        }
    }

    [Serializable]
    internal class Report
    {
        public string utc = DateTime.UtcNow.ToString("o"), unity = "";
        public long totalBytes, potentialSavingsBytes;
        public int duplicateGroups, duplicateFiles, candidates, missingComponents, missingReferences,
            linkedHidden, unlinkedHidden, incompleteFiles;

        public bool complete, dependenciesComplete = true;
        public List<Entry> assets = new();

        public void Summarize()
        {
            Checks.Group(assets);
            potentialSavingsBytes = 0;
            duplicateGroups = duplicateFiles = candidates = missingComponents = missingReferences =
                linkedHidden = unlinkedHidden = incompleteFiles = 0;
            var counted = new HashSet<int>();
            foreach (var a in assets)
            {
                if (a.duplicate && counted.Add(a.group)) potentialSavingsBytes += a.extraBytes;
                if (a.duplicate) duplicateFiles++;
                if (a.candidate) candidates++;
                if (a.errors.Count > 0) incompleteFiles++;
                missingComponents += a.missingScripts.Count;
                missingReferences += a.missingReferences.Count;
                linkedHidden += a.linkedScripts.Count;
                unlinkedHidden += a.unlinkedScripts.Count;
            }
            duplicateGroups = counted.Count;
        }

        static string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";

        public void WriteCsv(TextWriter writer)
        {
            writer.WriteLine("Path,Bytes,SHA256,Duplicate,PotentiallyUnused,MissingComponents,MissingReferences,Errors,Complete,DependenciesComplete,Group,GroupSize,GroupExtraBytes,LinkedHiddenScripts,UnlinkedHiddenScripts");
            foreach (var a in assets)
                writer.WriteLine(string.Join(",", Quote(a.path), a.bytes.ToString(CultureInfo.InvariantCulture),
                    Quote(a.sha256), a.duplicate, a.candidate, Quote(string.Join(" | ", a.missingScripts)),
                    Quote(string.Join(" | ", a.missingReferences)), Quote(string.Join(" | ", a.errors)), complete, dependenciesComplete,
                    a.group, a.groupSize, a.extraBytes, Quote(string.Join(" | ", a.linkedScripts)),
                    Quote(string.Join(" | ", a.unlinkedScripts))));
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
