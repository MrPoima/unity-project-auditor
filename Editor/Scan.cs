using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Indie.Audit
{
    internal sealed class Scan
    {
        public readonly Report report = new();
        public float progress;
        public string status = "Reading asset database";
        readonly HashSet<string> used = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,bool> known = new();
        static readonly HashSet<string> Serialized = new(StringComparer.OrdinalIgnoreCase)
            { ".unity", ".prefab", ".asset", ".mat", ".anim", ".controller", ".overrideController", ".playable" };

        bool Resolves(string guid)
        {
            if (!known.TryGetValue(guid, out bool ok))
                known[guid] = ok = !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(guid));
            return ok;
        }

        static string HashFile(string path, long expected)
        {
            using var stream = File.OpenRead(path);
            if (stream.Length != expected) throw new IOException("Size changed during scan");
            return Checks.Digest(stream);
        }

        public IEnumerator Run()
        {
            report.unity = Application.unityVersion;
            var paths = AssetDatabase.FindAssets("", new[]{"Assets"});
            var sizes = new Dictionary<long,int>();
            var root = Path.GetDirectoryName(Application.dataPath);
            for (int i = 0; i < paths.Length; i++)
            {
                progress = .65f * i / paths.Length;
                var path = AssetDatabase.GUIDToAssetPath(paths[i]);
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) || AssetDatabase.IsValidFolder(path)) continue;
                status = "Inspecting  " + path;
                var a = new Entry { path = path, bytes = -1 };
                report.assets.Add(a);
                var full = Path.Combine(root, path);
                try
                {
                    foreach (var dep in AssetDatabase.GetDependencies(path, false))
                        if (dep != path) used.Add(dep);
                    if (!string.IsNullOrEmpty(AssetDatabase.GetImplicitAssetBundleName(path))) used.Add(path);
                }
                catch (Exception ex)
                {
                    report.dependenciesComplete = false;
                    a.errors.Add("Dependencies: " + ex.Message);
                }
                try
                {
                    a.bytes = new FileInfo(full).Length;
                    report.totalBytes += a.bytes;
                    sizes.TryGetValue(a.bytes, out var n);
                    sizes[a.bytes] = n + 1;
                    if (Serialized.Contains(Path.GetExtension(path)))
                    {
                        using var stream = File.OpenRead(full);
                        if (stream.ReadByte() != '%') a.errors.Add("Reference check skipped (binary or non-YAML)");
                        else
                        {
                            stream.Position = 0;
                            using var reader = new StreamReader(stream);
                            Checks.Inspect(reader, a, Resolves);
                        }
                    }
                }
                catch (Exception ex) { a.errors.Add(ex.Message); }
                yield return null;
            }

            var assets = report.assets;
            for (int i = 0; i < assets.Count; i++)
            {
                var a = assets[i];
                progress = .65f + .35f * i / assets.Count;
                if (a.bytes >= 0 && sizes[a.bytes] > 1)
                {
                    status = "SHA-256  " + a.path;
                    var task = Task.Run(() => HashFile(Path.Combine(root, a.path), a.bytes));
                    while (!task.IsCompleted) yield return task;
                    try { a.sha256 = task.GetAwaiter().GetResult(); }
                    catch (Exception ex) { a.errors.Add("Hash: " + ex.Message); }
                }
                a.candidate = report.dependenciesComplete && a.errors.Count == 0 && Checks.Candidate(a.path, used);
                yield return null;
            }
            Checks.Group(assets);
            assets.Sort((a,b) => b.bytes.CompareTo(a.bytes));
            report.complete = true;
            progress = 1;
            status = report.dependenciesComplete ? "Scan finished" : "Incomplete dependencies. Unused check disabled.";
        }
    }
}
