using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Indie.Audit
{
    internal static class Checks
    {
        public static string Digest(Stream stream)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        public static void Group(List<Entry> entries)
        {
            var first = new Dictionary<string, Entry>();
            foreach (var e in entries)
            {
                if (e.sha256.Length == 0) continue;
                if (first.TryGetValue(e.sha256, out var other)) e.duplicate = other.duplicate = true;
                else first.Add(e.sha256, e);
            }
        }

        static readonly HashSet<string> Media = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png",".jpg",".jpeg",".tga",".psd",".exr",".wav",".ogg",".mp3",".fbx",".obj",
            ".prefab",".mat",".anim",".controller",".spriteatlas",".mp4",".ttf",".otf"
        };

        public static bool Candidate(string path, HashSet<string> used)
        {
            if (used.Contains(path) || !Media.Contains(Path.GetExtension(path))) return false;
            foreach (var folder in new[]{"/Resources/","/Editor/","/StreamingAssets/","/Plugins/","/Gizmos/","/Editor Default Resources/"})
                if (path.IndexOf(folder, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        static readonly Regex Link = new(@"\{fileID:\s*(-?\d+)(?:,\s*guid:\s*([a-fA-F0-9]{32})(?:,\s*type:\s*\d+)?)?\}");
        static readonly Regex Header = new(@"^--- !u!\d+ &(-?\d+)");
        static readonly Regex Field = new(@"^\s*(?:-\s*)?([\w.]+):\s*$");

        // Inspect Unity's inline YAML references without instantiating user objects.
        public static void Inspect(TextReader reader, Entry entry, Func<string,bool> resolves)
        {
            if (!(reader.ReadLine() ?? "").StartsWith("%YAML", StringComparison.Ordinal))
            {
                entry.errors.Add("Reference check skipped (not Unity text YAML)");
                return;
            }
            var ids = new HashSet<string>();
            var local = new List<(string id, string label, bool component)>();
            int number = 1;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                number++;
                if (line.StartsWith("---", StringComparison.Ordinal))
                {
                    var header = Header.Match(line);
                    if (header.Success) ids.Add(header.Groups[1].Value);
                    continue;
                }
                int start = line.IndexOf("{fileID:", StringComparison.Ordinal);
                if (start < 0) continue;
                var field = Field.Match(line.Substring(0, start));
                if (!field.Success && line.Substring(0, start).Trim() != "-") continue;
                var match = Link.Match(line, start);
                if (!match.Success || match.Index != start) continue;
                string key = field.Success ? field.Groups[1].Value : "item";
                string id = match.Groups[1].Value, guid = match.Groups[2].Value;
                string label = $"L{number} {key} ({id})";
                bool component = key == "m_Script" || key == "component";
                if (id == "0")
                {
                    if (component) entry.missingScripts.Add(label);
                }
                else if (guid.Length == 0) local.Add((id,label,component));
                else if (!guid.StartsWith("0000000000000000", StringComparison.Ordinal) && !resolves(guid))
                    (component ? entry.missingScripts : entry.missingReferences).Add(label + " GUID " + guid);
            }
            foreach (var link in local)
                if (!ids.Contains(link.id))
                    (link.component ? entry.missingScripts : entry.missingReferences).Add(link.label);
        }
    }
}
