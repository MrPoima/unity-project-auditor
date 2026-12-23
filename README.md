# Unity Project Auditor · 0.1.1

Independent, editor-only source asset inspector for Unity 6.3 LTS (6000.3).
No network calls, telemetry, paid dependencies, deletion, or automatic fixes.
This project is independent of Unity Technologies.

## Download and install

Download [UnityProjectAuditor-0.1.1.tgz](https://github.com/MrPoima/unity-project-auditor/releases/download/v0.1.1/UnityProjectAuditor-0.1.1.tgz) from the [v0.1.1 release](https://github.com/MrPoima/unity-project-auditor/releases/tag/v0.1.1).

1. Keep this repository **outside** your game's Assets folder.
2. Open **Window > Package Management > Package Manager** in Unity.
3. From the **+** menu choose **Install package from disk** and select this repository's
   `package.json`. Keep the folder in place while it is referenced. Alternatively,
   choose **Install package from tarball** and select the packaged .tgz file.
4. Open **Tools > Unity Project Auditor**. Save pending edits, leave Play Mode and
   click **Scan Assets**. Avoid changing files during the scan.

## Upgrade from 0.1.0

If installed from a tarball, select the new archive in Package Manager. If the
old version stays selected, remove the existing package in Package Manager
and install the new tarball. For a local folder dependency, update the folder
in place and let Unity recompile. Check for **0.1.1** in the window header.

## Review

The top cards summarize the full scan. Tab counts refer to files. **Missing
entries** counts individual missing components and references, excluding the
separate **Review** category. Filters never change the exported totals.

- **All assets** lists imported files beneath Assets, largest first. The total is
  source bytes, not build size, GPU memory or potential savings. Packages, folders,
  .meta files and files ignored by the Asset Database are outside the inventory.
  A size of -1 means unavailable.
- **Duplicates** groups all matching files by SHA-256. Only equal-size candidates
  are hashed. Import settings and GUIDs can differ even when bytes match.
  Each group has a number, ordered by potential savings. The estimate for
  identical files is (file count − 1) × source bytes per file. This is an upper
  bound on duplicate source bytes. It does not imply any file is safe to delete.
  Search by path or digest. Select a row to ping it and read the full details.
- **Components** and **References** show source line numbers,
  field names and identifiers. The scanner reads inline Unity YAML references
  in .unity, .prefab, .asset, .mat, .anim, .controller, .overrideController and
  .playable files. It checks missing script GUIDs, zero script or component IDs,
  absent local object IDs and unresolved external GUIDs. Ordinary null references
  are allowed. Scenes are not opened.
- **Review** separates unresolved scripts in hidden standalone objects in .asset
  files. These are class 114 records with the HideInHierarchy bit and a null
  GameObject link. **Linked** means another object in the same file references
  the object's local ID. The remaining records have no detected incoming
  reference within that file. External use is still possible. Check package
  dependencies and inspect the named object before changing anything.
  No filenames or script GUIDs are whitelisted.
- **Unused?** lists selected media, prefabs and materials without incoming
  direct Asset Database dependencies from other scanned assets. Resources,
  StreamingAssets, Editor, Editor Default Resources, Plugins, Gizmos and assets
  with implicit or explicit bundle names are excluded. A dependency query failure
  disables this check for the scan.
- **Skipped / errors** includes file errors and skipped non-YAML reference checks.
  Cancel discards the in-progress report. A hash already running can finish in
  the background. Restart the scan after changing assets.
- **JSON** and **CSV** export the complete inventory regardless of filters.
  Choose a destination outside Assets. The complete flag indicates the scan
  finished, even when individual rows report errors. CSV uses UTF-8 with BOM.
  CSV retains the first ten columns from 0.1.0. GroupExtraBytes repeats on each
  group member. Count it once per nonzero Group, or use potentialSavingsBytes
  from JSON. LinkedHiddenScripts and UnlinkedHiddenScripts retain review details.
  Review local paths and error messages before sharing.

## Limits

Treat findings as leads for manual review. Dynamic loads, Addressables, package
references, project settings and custom pipelines can hide real usage. Unused
cycles can go undetected. The text reader is not a full YAML parser. It skips
binary data, built-in GUID prefixes and unsupported layouts, and cannot detect
a removed sub-asset in an existing external file or a missing class in an existing
script. Custom serialized text can resemble references. Large YAML files and
individual Unity API calls run synchronously and may delay progress or cancellation.
The inventory and JSON export use memory proportional to report size.

## Validation for v0.1.1

- Compiled against the installed Unity 6000.3.29f1 assemblies.
- 14 automated test methods passed when invoked through Mono outside the Editor;
  no failures. This was not a Unity Test Runner run.
- A separate regression check using the installed URP project template passed.
- A manual Editor smoke test on Unity 6000.3.29f1 confirmed the updated window
  and scanning: 15 files, one duplicate group, zero reported scan errors.
  This small project does not establish performance or correctness on large projects.
- Two Editor integration tests, JsonRoundTrip and ScanCompletesInEmptyFixture,
  remain unrun. The automated Editor launch could not initialize licensing.
  No automated Editor test pass is claimed.

## Run tests

Use a disposable Unity 6000.3 project with Unity Test Framework installed.
Install this package from disk and add this top-level property to the host
project's Packages/manifest.json alongside dependencies:

```json
"testables": ["dev.indie.unity-project-auditor"]
```

Merge with any existing testables array. In **Window > General > Test Runner**,
run **EditMode > Indie.Audit.Tests**. The broken prefab test uses a temporary text fixture outside Assets.
The scan test reads the host project's
Assets. For a manual smoke test, import two identical text files and a different
file of the same length. Verify only the identical pair is grouped, check the
search and cancel controls, and compare the unfiltered CSV and JSON paths.

## License

MIT. See LICENSE.md.
