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
            Checks.Inspect(new StringReader("%YAML 1.1\n  - component: {fileID: 25}\n  m_Script: {fileID: 0}\n  - {fileID: 86}"), file, _ => true);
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
