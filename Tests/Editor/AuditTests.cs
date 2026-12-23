using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Indie.Audit.Tests
{
    public class AuditTests
    {
        static string Hash(string s) => Checks.Digest(new MemoryStream(Encoding.UTF8.GetBytes(s)));

        [Test] public void StandardDigest()
        {
            Assert.AreEqual("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", Hash("abc"));
        }

        [Test] public void SameSizeIsNotEnough()
        {
            var files = new List<Entry> { new(){sha256=Hash("a")}, new(){sha256=Hash("b")}, new(){sha256=Hash("a")}, new(), new() };
            Checks.Group(files);
            CollectionAssert.AreEqual(new[]{true,false,true,false,false}, files.ConvertAll(x => x.duplicate));
        }

        [Test] public void BrokenScriptAndExternalReference()
        {
            var file = new Entry();
            Checks.Inspect(new StringReader("%YAML 1.1\n  m_Script: {fileID: 11500000, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 3}\n  m_Target: {fileID: 2, guid: bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb, type: 2}"), file, _ => false);
            Assert.AreEqual(1, file.missingScripts.Count);
            StringAssert.Contains("L3 m_Target", file.missingReferences[0]);
        }

        [Test] public void ValidNullBuiltinAndForwardLinks()
        {
            var file = new Entry();
            Checks.Inspect(new StringReader("%YAML 1.1\n  target: {fileID: 0}\n  child: {fileID: -33}\n  mat: {fileID: 1, guid: 0000000000000000f000000000000000, type: 0}\n  ok: {fileID: 1, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 2}\n--- !u!4 &-33 stripped"), file, g => g.StartsWith("a"));
            Assert.IsEmpty(file.missingReferences);
            Assert.IsEmpty(file.missingScripts);
        }

        [Test] public void OrphanedComponentAndLocalId()
        {
            var file = new Entry();
            Checks.Inspect(new StringReader("%YAML 1.1\n  m_Component:\n  - component: {fileID: 25}\n  m_Script: {fileID: 0}\n  - {fileID: 86}"), file, _ => true);
            Assert.AreEqual(2, file.missingScripts.Count);
            Assert.AreEqual(1, file.missingReferences.Count);
        }

        [Test] public void NonYamlIsReported()
        {
            var file = new Entry();
            Checks.Inspect(new StringReader("other"), file, _ => true);
            Assert.AreEqual(1, file.errors.Count);
        }

        [Test] public void ConservativeCandidates()
        {
            var used = new HashSet<string>{"Assets/in.mat"};
            Assert.IsTrue(Checks.Candidate("Assets/free.PNG", used));
            foreach (var p in new[]{"in.mat","Resources/a.mat","Editor/a.mat","StreamingAssets/movie.mp4","x.cs","scene.unity","Plugins/a.png"})
                Assert.IsFalse(Checks.Candidate("Assets/" + p, used), p);
        }

        [Test] public void CsvPreservesUnicodeQuotesAndLongSizes()
        {
            var report = new Report();
            report.assets.Add(new Entry{path="Assets/тест,\"a\".png", bytes=5000000000L});
            var writer = new StringWriter();
            report.WriteCsv(writer);
            StringAssert.Contains("\"Assets/тест,\"\"a\"\".png\",5000000000,", writer.ToString());
        }

        [Test] public void CsvFileCanBeReplaced()
        {
            var path = Path.GetTempFileName();
            try
            {
                var report = new Report();
                report.Save(path, true);
                StringAssert.StartsWith("Path,Bytes", File.ReadAllText(path));
            }
            finally { File.Delete(path); }
        }

        [Test] public void DuplicateSavingsAreCountedOncePerGroup()
        {
            var report = new Report();
            foreach (var s in new[]{"abc","abc","abc","xy","xy","a"})
                report.assets.Add(new Entry{path=s, bytes=s.Length, sha256=Hash(s)});
            report.Summarize();
            report.Summarize();
            Assert.AreEqual(2, report.duplicateGroups);
            Assert.AreEqual(5, report.duplicateFiles);
            Assert.AreEqual(8, report.potentialSavingsBytes);
            Assert.AreEqual(6, report.assets[0].extraBytes);
            Assert.AreEqual(0, report.assets[5].group);
        }

        [Test] public void HiddenProfileScriptsStayVisibleAndSeparate()
        {
            string ObjectYaml(int id) => $"--- !u!114 &{id}\nMonoBehaviour:\n  m_ObjectHideFlags: 3\n  m_GameObject: {{fileID: 0}}\n  m_Script: {{fileID: 0}}\n  m_Name: Effect{id}\n";
            var e = new Entry{path="Assets/Settings/Profile.asset"};
            var yaml = "%YAML 1.1\n" + ObjectYaml(7) + ObjectYaml(9)
                + "--- !u!114 &13\nMonoBehaviour:\n  components:\n  - {fileID: 7}\n";
            Checks.Inspect(new StringReader(yaml), e, _ => false);
            Assert.IsEmpty(e.missingScripts);
            StringAssert.Contains("Effect7", e.linkedScripts[0]);
            StringAssert.Contains("Effect9", e.unlinkedScripts[0]);
            var report = new Report();
            report.assets.Add(e);
            report.Summarize();
            Assert.AreEqual(1, report.linkedHidden);
            Assert.AreEqual(1, report.unlinkedHidden);
            var csv = new StringWriter();
            report.WriteCsv(csv);
            StringAssert.Contains("Effect7", csv.ToString());
            StringAssert.Contains("Effect9", csv.ToString());
        }

        [Test] public void MissingRootScriptRemainsActionable()
        {
            var e = new Entry{path="Assets/DefaultVolumeProfile.asset"};
            Checks.Inspect(new StringReader("%YAML 1.1\n--- !u!114 &99\nMonoBehaviour:\n  m_GameObject: {fileID: 0}\n  m_Script: {fileID: 0}"), e, _ => true);
            Assert.AreEqual(1, e.missingScripts.Count);
            Assert.IsFalse(e.NeedsReview);
        }

        [Test] public void BrokenPrefabOnDisk()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".prefab");
            try
            {
                File.WriteAllText(path, "%YAML 1.1\n--- !u!1 &1\nGameObject:\n  m_Component:\n  - component: {fileID: 2}\n  - component: {fileID: 3}\n"
                    + "--- !u!114 &2\nMonoBehaviour:\n  m_GameObject: {fileID: 1}\n  m_Script: {fileID: 11500000, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 3}\n"
                    + "  target: {fileID: 404}\n  sprite: {fileID: 12, guid: bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb, type: 3}\n  component: {fileID: 0}\n");
                var e = new Entry{path=path};
                using (var input = File.OpenText(path)) Checks.Inspect(input, e, _ => false);
                Assert.AreEqual(2, e.missingScripts.Count);
                Assert.AreEqual(2, e.missingReferences.Count);
                Assert.IsFalse(e.NeedsReview);
            }
            finally { File.Delete(path); }
        }

        [Test] public void PackageGuidCanResolveNormally()
        {
            var e = new Entry{path="Assets/Test.asset"};
            Checks.Inspect(new StringReader("%YAML 1.1\n--- !u!114 &1\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 3}"), e, _ => true);
            Assert.IsEmpty(e.missingScripts);
            Assert.IsFalse(e.NeedsReview);
        }

        [Test, Category("RequiresEditor")] public void JsonRoundTrip()
        {
            var r = new Report {complete = true, totalBytes = 99};
            r.assets.Add(new Entry {path="Assets/a.png",bytes=99});
            var copy = JsonUtility.FromJson<Report>(JsonUtility.ToJson(r));
            Assert.AreEqual(99, copy.totalBytes);
            Assert.AreEqual("Assets/a.png", copy.assets[0].path);
        }

        [Test, Category("RequiresEditor")] public void ScanCompletesInEmptyFixture()
        {
            var scan = new Scan();
            var steps = scan.Run();
            while (steps.MoveNext()) if (steps.Current is System.Threading.Tasks.Task t) t.Wait();
            Assert.IsTrue(scan.report.complete);
            Assert.AreEqual(1f, scan.progress);
        }
    }
}
