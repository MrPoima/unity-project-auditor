# Unity Project Auditor · 0.1.1

Independent, editor-only source asset inspector for Unity 6.3 LTS (6000.3).
No network calls, telemetry, paid dependencies, deletion, or automatic fixes.
This project is independent of Unity Technologies.

## Installation

### Requirements

- Unity 6.3 LTS (6000.3). The package was compiled and manually smoke-tested
  with Unity 6000.3.29f1.
- An existing Unity project or a new test project. The tool runs in the Editor
  and does not require any paid assets or external services.

### Option 1 — Install the release package (recommended)

1. Open the [v0.1.1 release page](https://github.com/MrPoima/unity-project-auditor/releases/tag/v0.1.1).
2. Download [UnityProjectAuditor-0.1.1.tgz](https://github.com/MrPoima/unity-project-auditor/releases/download/v0.1.1/UnityProjectAuditor-0.1.1.tgz)
   from the release assets. Keep the archive intact and outside your project's
   Assets folder.
3. Open your project in Unity and select **Window > Package Management >
   Package Manager**.
4. Click the **+** button and choose **Install package from tarball...**.
5. Select the downloaded .tgz file. Wait for package import and compilation.
   The package is unsigned, so Unity may display a Missing Signature warning.
   Only install archives obtained from a source you trust.
6. Close Package Manager and open **Tools > Unity Project Auditor**. Confirm that
   the window header shows version 0.1.1.

### Option 2 — Install from the source repository

1. Clone the tagged version into a directory outside your project's Assets
   folder, or download and extract the source archive for v0.1.1.

   ```sh
   git clone --branch v0.1.1 https://github.com/MrPoima/unity-project-auditor.git
   ```

2. Open **Window > Package Management > Package Manager** in Unity.
3. Click **+ > Install package from disk...** and select the package.json at the
   root of the extracted or cloned repository.
4. Wait for compilation, then open **Tools > Unity Project Auditor**. Keep the
   source folder in place while the project references it.

## Upgrade from 0.1.0

If installed from a tarball, select the new archive in Package Manager. If the
old version stays selected, remove the existing package in Package Manager
and install the new tarball. For a local folder dependency, update the folder
in place and let Unity recompile. Check for **0.1.1** in the window header.

## Quick start and example workflow

1. Save pending project changes and leave Play Mode. Open **Tools > Unity
   Project Auditor**.
2. Click **Scan Assets** and wait for the progress indicator to finish.
   Avoid changing assets during the scan. Use **Cancel** to stop a scan.
3. Check the summary cards for total source size, duplicate groups, theoretical
   duplicate storage savings and missing entries.
4. Select **Duplicates**. Choose a group member to see its full path, SHA-256
   digest and group details. Selecting a file locates it in the Project window.
5. Inspect **Components**, **References**, **Review**, **Unused?** and
   **Skipped / errors**. Review every finding before changing any assets.
6. Click **JSON** or **CSV**, choose a save location outside Assets, and save
   the full report. Searching or filtering the window does not restrict exports.

For example, create a small disposable Unity project, import a PNG, duplicate
it in the Project window with Ctrl+D, and run a scan. Both files should appear
in the same duplicate group if their contents are identical. In the actual
manual test, two PNG files were each 24,069 bytes and shared the same SHA-256.
Keeping one copy would theoretically save 24,069 source bytes (23.5 KB as
displayed in the Editor). This estimate excludes import settings and usage
constraints. The auditor never deletes files. Verify references, GUIDs and
import settings before consolidating duplicates yourself.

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
  and completed scan. The results are listed below.
- This small project does not establish performance or correctness on large projects.
- Two Editor integration tests, JsonRoundTrip and ScanCompletesInEmptyFixture,
  remain unrun. The automated Editor launch could not initialize licensing.
  No automated Editor test pass is claimed.

### Observed manual scan results

The following values were recorded from the completed v0.1.1 scan of a small
Unity test project. Sizes use the units and rounding shown in the Editor.

| Metric | Observed value |
| --- | ---: |
| Files scanned | 15 |
| Total source size | 187.1 KB |
| Duplicate groups | 1 |
| Theoretical duplicate source savings | 23.5 KB |
| Reported scan errors | 0 |

Zero reported scan errors means that the scan reported no file or scan failures
in this run. It does not guarantee that the project has no missing references
or other issues, and does not replace the two pending Editor integration tests.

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
