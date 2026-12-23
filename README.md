# Unity Project Auditor

Independent, editor-only source asset inspector for Unity 6.3 LTS (6000.3).
No network calls, telemetry, paid dependencies, deletion, or automatic fixes.
This project is independent of Unity Technologies.

## Install

1. Keep this repository **outside** your game's Assets folder.
2. Open **Window > Package Management > Package Manager** in Unity.
3. From the **+** menu choose **Install package from disk** and select this repository's
   `package.json`. Keep the folder in place while it is referenced. Alternatively,
   choose **Install package from tarball** and select the packaged .tgz file.
4. Open **Tools > Unity Project Auditor**. Save pending edits, leave Play Mode and
   click **Scan Assets**. Avoid changing files during the scan.

## Review

- **All assets** lists imported files beneath Assets, largest first. The total is
  source bytes, not build size, GPU memory or potential savings. Packages, folders,
  .meta files and files ignored by the Asset Database are outside the inventory.
  A size of -1 means unavailable.
- **Duplicates** groups all matching files by SHA-256. Only equal-size candidates
  are hashed. Import settings and GUIDs can differ even when bytes match.
  Search by path or digest. Select a row to ping it and read the full details.
- **Missing components** and **Missing references** show source line numbers,
  field names and identifiers. The scanner reads inline Unity YAML references
  in .unity, .prefab, .asset, .mat, .anim, .controller, .overrideController and
  .playable files. It checks missing script GUIDs, zero script or component IDs,
  absent local object IDs and unresolved external GUIDs. Ordinary null references
  are allowed. Scenes are not opened.
- **Possibly unused** lists selected media, prefabs and materials without incoming
  direct Asset Database dependencies from other scanned assets. Resources,
  StreamingAssets, Editor, Editor Default Resources, Plugins, Gizmos and assets
  with implicit or explicit bundle names are excluded. A dependency query failure
  disables this check for the scan.
- **Errors / skipped** includes file errors and skipped non-YAML reference checks.
  Cancel discards the in-progress report. A hash already running can finish in
  the background. Restart the scan after changing assets.
- **JSON** and **CSV** export the complete inventory regardless of filters.
  Choose a destination outside Assets. The complete flag indicates the scan
  finished, even when individual rows report errors. CSV uses UTF-8 with BOM.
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

## Run tests

Use a disposable Unity 6000.3 project with Unity Test Framework installed.
Install this package from disk and add this top-level property to the host
project's Packages/manifest.json alongside dependencies:

```json
"testables": ["dev.indie.unity-project-auditor"]
```

Merge with any existing testables array. In **Window > General > Test Runner**,
run **EditMode > Indie.Audit.Tests**. The scan test reads the host project's
Assets. For a manual smoke test, import two identical text files and a different
file of the same length. Verify only the identical pair is grouped, check the
search and cancel controls, and compare the unfiltered CSV and JSON paths.

## License

MIT. See LICENSE.md.
