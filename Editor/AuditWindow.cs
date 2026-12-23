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
        ScrollView inspector;
        ToolbarSearchField search;
        int view;
        static readonly string[] Views = { "All assets", "Duplicates", "Components", "References", "Review", "Unused?", "Skipped / errors" };
        static readonly string[] Hints = {
            "Saved files under Assets, largest first.",
            "Identical bytes grouped by SHA-256. Keep at least one file per group.",
            "Missing scripts and component slots. Check the source line before making changes.",
            "Missing local objects or unresolved external GUIDs.",
            "Hidden objects with unresolved scripts. Linked entries appear first in each file.",
            "No incoming dependency found. Check dynamic loading and Addressables.",
            "Read failures or skipped checks. A file may still have size and hash data."
        };
        readonly Button[] tabs = new Button[Views.Length];
        readonly Label[] metrics = new Label[4];
        static Color Accent => new Color(.12f,.40f,.69f);

        [MenuItem("Tools/Unity Project Auditor")]
        public static void Open() => GetWindow<AuditWindow>("Project Auditor");

        public void CreateGUI()
        {
            minSize = new Vector2(650, 435);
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
            top.Add(new Label("0.1.1   /   READ ONLY    ") {style = {fontSize = 10}});
            top.Add(start = new Button(Toggle) { text = "Scan Assets" });
            start.style.backgroundColor = Accent;
            start.style.color = Color.white;
            top.Add(json = new Button(() => Export(false)) { text = "JSON", tooltip = "Export all results" });
            top.Add(csv = new Button(() => Export(true)) { text = "CSV", tooltip = "Export all results" });
            root.Add(top);
            root.Add(bar = new ProgressBar { highValue = 1, title = "Ready to scan" });
            var stats = Row();
            stats.style.marginTop = stats.style.marginBottom = 6;
            var names = new[]{"SOURCE SIZE", "DUPLICATE GROUPS", "POTENTIAL SAVINGS", "MISSING ENTRIES"};
            for (int i = 0; i < metrics.Length; i++)
            {
                var cell = new VisualElement();
                cell.style.flexGrow = 1;
                cell.style.flexBasis = 0;
                cell.style.marginRight = 3;
                cell.style.backgroundColor = new Color(.45f,.52f,.60f,.13f);
                cell.style.paddingLeft = 9;
                cell.style.paddingTop = cell.style.paddingBottom = 5;
                cell.Add(new Label(names[i]) {style = {fontSize = 10}});
                cell.Add(metrics[i] = new Label("—") {style = {fontSize = 17, unityFontStyleAndWeight = FontStyle.Bold}});
                stats.Add(cell);
            }
            stats[2].tooltip = "Source bytes in identical copies beyond one per group. No files are removed.";
            stats[3].tooltip = "Missing script, component and reference entries. Review items are separate.";
            root.Add(stats);
            var body = Row();
            body.style.alignItems = Align.Stretch;
            body.style.flexGrow = 1;
            body.style.minHeight = 195;
            var nav = new VisualElement();
            nav.style.width = 155;
            nav.style.marginRight = 9;
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                var tab = new Button(() => { view = index; Refresh(); }) { tooltip = Hints[i] };
                tab.style.height = 24;
                tab.style.unityTextAlign = TextAnchor.MiddleLeft;
                tab.style.paddingLeft = 8;
                tab.style.marginTop = tab.style.marginBottom = 1;
                nav.Add(tabs[i] = tab);
            }
            body.Add(nav);
            var results = new VisualElement();
            results.style.flexGrow = 1;
            results.style.minWidth = 0;
            var controls = Row();
            controls.Add(summary = new Label());
            summary.style.flexGrow = 1;
            controls.Add(search = new ToolbarSearchField { tooltip = "Search path or SHA-256" });
            search.style.width = 166;
            results.Add(controls);
            list = new ListView(visible, 30, MakeRow, Bind);
            list.style.flexGrow = 1;
            list.style.minHeight = 100;
            list.showAlternatingRowBackgrounds = AlternatingRowBackground.ContentOnly;
            results.Add(list);
            body.Add(results);
            root.Add(body);
            inspector = new ScrollView();
            inspector.style.height = 105;
            inspector.style.marginTop = 7;
            inspector.style.backgroundColor = new Color(.45f,.52f,.60f,.09f);
            inspector.Add(details = new Label());
            details.style.paddingLeft = details.style.paddingTop = 6;
            details.style.whiteSpace = WhiteSpace.Normal;
            details.selection.isSelectable = true;
            details.enableRichText = false;
            root.Add(inspector);
            list.selectionChanged += items =>
            {
                if (items.FirstOrDefault() is not Entry a) return;
                inspector.scrollOffset = Vector2.zero;
                details.text = a.path + "   " + Size(a.bytes) + "\n" +
                    (a.duplicate ? $"Group {a.group} • {Size(a.extraBytes)} potential savings across all {a.groupSize} files\n" : "") + a.Details();
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(a.path));
            };
            search.RegisterValueChangedCallback(_ => Refresh());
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
            var path = new Label { enableRichText = false };
            path.style.flexGrow = 1;
            path.style.flexShrink = 1;
            path.style.overflow = Overflow.Hidden;
            path.style.textOverflow = TextOverflow.Ellipsis;
            row.Add(path);
            row.Add(new Label { style = { width = 145 } });
            row.Add(new Label { style = { width = 85, unityTextAlign = TextAnchor.MiddleRight } });
            return row;
        }

        void Bind(VisualElement row, int i)
        {
            var a = visible[i];
            ((Label)row[0]).text = a.path;
            var tags = (a.duplicate ? $"#{a.group}  " : "") + (a.candidate ? "Unused?  " : "")
                + (a.missingScripts.Count + a.missingReferences.Count > 0 ? "Missing  " : "")
                + (a.NeedsReview ? "Review  " : "") + (a.errors.Count > 0 ? "Check" : "");
            ((Label)row[1]).text = tags;
            row[1].style.fontSize = 10;
            ((Label)row[2]).text = Size(a.bytes);
            row.tooltip = a.path + "\n" + tags;
        }

        static string Size(long bytes) => bytes < 0 ? "Unknown" : EditorUtility.FormatBytes(bytes);

        static bool Match(Entry a, int tab) => tab switch
        {
            1 => a.duplicate, 2 => a.missingScripts.Count > 0, 3 => a.missingReferences.Count > 0,
            4 => a.NeedsReview, 5 => a.candidate, 6 => a.errors.Count > 0, _ => true
        };

        void Refresh()
        {
            list.ClearSelection();
            visible.Clear();
            inspector.scrollOffset = Vector2.zero;
            var r = scan?.report;
            bool ready = r?.complete == true;
            csv.SetEnabled(ready);
            json.SetEnabled(ready);
            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = tabs[i];
                tab.text = Views[i] + (ready ? "   " + r.assets.Count(a => Match(a,i)) : "");
                tab.style.backgroundColor = i == view ? new StyleColor(Accent) : new StyleColor(StyleKeyword.Null);
                tab.style.color = i == view ? new StyleColor(Color.white) : new StyleColor(StyleKeyword.Null);
            }
            foreach (var m in metrics) m.text = "—";
            summary.text = steps != null ? "Scanning…" : "Scan to see results";
            details.text = Hints[view] + "\nSelect a file to locate it in Project. Exports include all assets.";
            if (ready)
            {
                metrics[0].text = Size(r.totalBytes);
                metrics[1].text = r.duplicateGroups.ToString();
                metrics[2].text = Size(r.potentialSavingsBytes);
                metrics[3].text = (r.missingComponents + r.missingReferences).ToString();
                var q = search.value?.Trim() ?? "";
                visible.AddRange(r.assets.Where(a => Match(a,view) && (a.path.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    a.sha256.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)));
                if (view == 1) visible.Sort((a,b) => a.group != b.group ? a.group.CompareTo(b.group) : string.CompareOrdinal(a.path,b.path));
                summary.text = $"{visible.Count} of {r.assets.Count} files";
                if (view == 4) summary.text += $"   /   {r.linkedHidden} linked, {r.unlinkedHidden} other (total)";
                if (visible.Count == 0) details.text = "No matching files.  " + Hints[view];
                if (view == 5 && !r.dependenciesComplete) details.text = "Unused check disabled. See Skipped / errors.";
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

        void OnDisable() => EndScan();

        void EndScan()
        {
            EditorApplication.update -= Tick;
            (steps as IDisposable)?.Dispose();
            steps = null;
        }

        void Stop(string message)
        {
            EndScan();
            start.text = "Scan Assets";
            bar.title = bar.tooltip = message;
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
