using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            int number = 0;
            foreach (var e in entries)
            {
                e.duplicate = false;
                e.group = e.groupSize = 0;
                e.extraBytes = 0;
            }
            var groups = entries.Where(e => e.sha256.Length > 0)
                .GroupBy(e => e.sha256).Where(g => g.Count() > 1)
                .OrderByDescending(g => g.First().bytes * (g.Count() - 1))
                .ThenBy(g => g.Key, StringComparer.Ordinal);
            foreach (var group in groups)
            {
                number++;
                foreach (var e in group)
                {
                    e.duplicate = true;
                    e.group = number;
                    e.groupSize = group.Count();
                    e.extraBytes = e.bytes * (e.groupSize - 1);
                }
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
            // Hidden standalone .asset objects may be optional or stale template data.
            // Keep their identities and incoming references visible without treating
            // them as missing GameObject components.
            var hiddenScripts = new List<(string id, string label, string name)>();
            var incoming = new HashSet<string>();
            bool asset = string.Equals(Path.GetExtension(entry.path), ".asset", StringComparison.OrdinalIgnoreCase);
            bool mono = false, hidden = false, standalone = false, componentList = false;
            string owner = "", name = "", pending = null;
            void FinishObject()
            {
                if (pending == null) return;
                if (asset && mono && hidden && standalone) hiddenScripts.Add((owner, pending, name));
                else entry.missingScripts.Add(pending);
                pending = null;
            }

            int number = 1;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                number++;
                if (line.StartsWith("---", StringComparison.Ordinal))
                {
                    var header = Header.Match(line);
                    FinishObject();
                    owner = header.Groups[1].Value;
                    if (header.Success) ids.Add(owner);
                    mono = line.StartsWith("--- !u!114 ", StringComparison.Ordinal);
                    hidden = standalone = componentList = false;
                    name = "";
                    continue;
                }
                if (line == "  m_Component:") { componentList = true; continue; }
                if (!line.StartsWith("  - ", StringComparison.Ordinal)) componentList = false;
                if (mono && asset)
                {
                    if (line.StartsWith("  m_ObjectHideFlags: ", StringComparison.Ordinal))
                        hidden = int.TryParse(line.Substring(line.IndexOf(':') + 1), out var flags) && (flags & 1) != 0;
                    if (line.StartsWith("  m_Name: ", StringComparison.Ordinal)) name = line.Substring(10).Trim();
                    if (line == "  m_GameObject: {fileID: 0}") standalone = true;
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
                bool script = key == "m_Script";
                bool component = script || (componentList && key == "component");
                if (id != "0" && guid.Length == 0)
                {
                    if (id != owner) incoming.Add(id);
                    local.Add((id,label,component));
                    continue;
                }
                if (id == "0" && !component) continue;
                if (id != "0")
                {
                    if (guid.StartsWith("0000000000000000", StringComparison.Ordinal) || resolves(guid)) continue;
                    label += " GUID " + guid;
                }
                if (script && mono) pending = label;
                else (component ? entry.missingScripts : entry.missingReferences).Add(label);
            }
            FinishObject();
            foreach (var item in hiddenScripts)
            {
                string message = $"Object {item.name} [fileID {item.id}] {item.label}";
                (incoming.Contains(item.id) ? entry.linkedScripts : entry.unlinkedScripts).Add(message);
            }
            foreach (var link in local)
                if (!ids.Contains(link.id))
                    (link.component ? entry.missingScripts : entry.missingReferences).Add(link.label);
        }
    }
}
