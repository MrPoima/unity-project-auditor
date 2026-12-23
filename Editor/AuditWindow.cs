using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Indie.Audit
{
    internal sealed class AuditWindow : EditorWindow
    {
        readonly List<Entry> visible = new();
        Scan scan;
        IEnumerator steps;
        ListView list;
        ProgressBar bar;
        Button start, json, csv;
        Label summary, details;
        ToolbarSearchField search;
        DropdownField filter;
        static readonly string[] Views = { "All assets", "Duplicates", "Missing components", "Missing references", "Possibly unused", "Errors / skipped" };

        [MenuItem("Tools/Unity Project Auditor")]
        public static void Open() => GetWindow<AuditWindow>("Project Auditor");

        public void CreateGUI()
        {
            minSize = new Vector2(560, 360);
            var root = rootVisualElement;
            root.Clear();
            root.style.paddingLeft = root.style.paddingRight = 12;
            root.style.paddingTop = root.style.paddingBottom = 10;
            var top = Row();
            var title = new Label("Project Auditor");
            title.style.fontSize = 19;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.flexGrow = 1;
            top.Add(title);
            top.Add(start = new Button(Toggle) { text = "Scan Assets" });
            start.style.backgroundColor = new Color(.09f,.38f,.62f);
            start.style.color = Color.white;
            top.Add(json = new Button(() => Export(false)) { text = "JSON" });
            top.Add(csv = new Button(() => Export(true)) { text = "CSV" });
            root.Add(top);
            root.Add(bar = new ProgressBar { highValue = 1, title = "Ready  /  Read-only scan" });
            root.Add(summary = new Label("Source files under Assets  •  Largest first"));
            summary.style.marginBottom = 8;
            var controls = Row();
            controls.Add(filter = new DropdownField(Views.ToList(), 0));
            filter.style.width = 205;
            controls.Add(search = new ToolbarSearchField { tooltip = "Search path or SHA-256" });
            search.style.flexGrow = 1;
            search.style.width = 120;
            root.Add(controls);
            list = new ListView(visible, 28, MakeRow, Bind);
            list.style.flexGrow = 1;
            list.style.minHeight = 75;
            list.showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly;
            root.Add(list);
            var scroll = new ScrollView();
            scroll.style.height = 85;
            scroll.Add(details = new Label());
            details.style.whiteSpace = WhiteSpace.Normal;
            details.selection.isSelectable = true;
            root.Add(scroll);
            list.selectionChanged += items =>
            {
                if (items.FirstOrDefault() is not Entry a) return;
                details.text = a.path + "   " + Size(a.bytes) + "\n" + a.Details();
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(a.path));
            };
            search.RegisterValueChangedCallback(_ => Refresh());
            filter.RegisterValueChangedCallback(_ => Refresh());
            Refresh();
        }

        static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        static VisualElement MakeRow()
        {
            var row = Row();
            var path = new Label();
            path.style.flexGrow = 1;
            path.style.flexShrink = 1;
            path.style.overflow = Overflow.Hidden;
            path.style.textOverflow = TextOverflow.Ellipsis;
            row.Add(path);
            row.Add(new Label { style = { width = 190 } });
            row.Add(new Label { style = { width = 85, unityTextAlign = TextAnchor.MiddleRight } });
            return row;
        }

        static string Size(long bytes) => bytes < 0 ? "Unknown" : EditorUtility.FormatBytes(bytes);

        void Bind(VisualElement row, int i)
        {
            var a = visible[i];
            ((Label)row[0]).text = row.tooltip = a.path;
            ((Label)row[1]).text = (a.duplicate ? "Copy  " : "") + (a.candidate ? "Unused?  " : "")
                + (a.missingScripts.Count + a.missingReferences.Count > 0 ? "Broken  " : "") + (a.errors.Count > 0 ? "Check" : "");
            ((Label)row[2]).text = Size(a.bytes);
        }

        bool Match(Entry a) => filter.index switch
        {
            1 => a.duplicate, 2 => a.missingScripts.Count > 0, 3 => a.missingReferences.Count > 0,
            4 => a.candidate, 5 => a.errors.Count > 0, _ => true
        };

        void Refresh()
        {
            list.ClearSelection();
            visible.Clear();
            bool ready = scan?.report.complete == true;
            csv.SetEnabled(ready);
            json.SetEnabled(ready);
            details.text = "Select a file to locate it in Project. Unused candidates require manual review.";
            if (ready)
            {
                var files = scan.report.assets;
                var q = search.value?.Trim() ?? "";
                visible.AddRange(files.Where(a => Match(a) && (a.path.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    a.sha256.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)));
                if (filter.index == 1) visible.Sort((a,b) => string.CompareOrdinal(a.sha256,b.sha256));
                summary.text = $"{visible.Count} of {files.Count} files    /    {Size(scan.report.totalBytes)} total    /    {files.Count(a => a.errors.Count > 0)} with errors or skips";
                if (visible.Count == 0) details.text = "No matching files.";
            }
            list.Rebuild();
        }

        void Toggle()
        {
            if (steps != null) { Stop("Cancelled. No report saved."); return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            { bar.title = "Wait for Edit Mode and compilation to finish"; return; }
            scan = new Scan();
            steps = scan.Run();
            start.text = "Cancel";
            summary.text = "Inspecting saved files…";
            bar.value = 0;
            bar.title = scan.status;
            Refresh();
            EditorApplication.update += Tick;
        }

        void Tick()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                { Stop("Scan interrupted"); return; }
                var timer = Stopwatch.StartNew();
                do
                {
                    if (!steps.MoveNext()) { bar.value = 1; Stop(scan.status); return; }
                    if (steps.Current != null) break;
                } while (timer.ElapsedMilliseconds < 8);
                bar.value = scan.progress;
                bar.title = $"{scan.progress:P0}   {scan.status}";
            }
            catch (Exception ex) { Stop("Scan failed: " + ex.Message); }
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            (steps as IDisposable)?.Dispose();
            steps = null;
        }

        void Stop(string message)
        {
            OnDisable();
            start.text = "Scan Assets";
            bar.title = bar.tooltip = message;
            if (!scan.report.complete) summary.text = "Run a new scan to export results.";
            Refresh();
        }

        void Export(bool asCsv)
        {
            var path = EditorUtility.SaveFilePanel("Export all assets", "", "asset-audit", asCsv ? "csv" : "json");
            if (string.IsNullOrEmpty(path)) return;
            try { scan.report.Save(path, asCsv); bar.title = bar.tooltip = "Saved " + path; }
            catch (Exception e) { EditorUtility.DisplayDialog("Export failed", e.Message, "OK"); }
        }
    }
}
