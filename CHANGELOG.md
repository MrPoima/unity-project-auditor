# Changelog

## [0.1.1] - 2026-12-24

### Added
- Summary cards for source size, duplicate groups, theoretical duplicate savings
  and missing entries.
- Seven category tabs with file counts, search and item details.
- Numbered SHA-256 duplicate groups and savings counted once per group.
- Review category for hidden standalone objects with unresolved scripts, with
  linked and unlinked entries distinguished.
- Additional JSON summary fields and CSV columns.
- Regression tests for hidden asset scripts, broken prefab references, package
  GUID resolution and duplicate savings.

### Changed
- Distinguish hidden asset review findings from missing component slots.
- Improve descriptions and installation/upgrade documentation.

### Validation
- Compiled against Unity 6000.3.29f1 assemblies.
- 14 Mono-invoked automated tests passed; the installed template regression
  check also passed.
- Manual Unity Editor smoke test: 15 files, one duplicate group, zero reported
  scan errors.
- Two automated Editor integration tests remain unrun due to a licensing
  initialization problem. Large-project performance has not been validated.

## [0.1.0] - 2026-12-24

### Added
- Read-only Assets inventory and source size analysis.
- SHA-256 duplicate detection.
- Unity text YAML checks for missing components and references.
- Conservative potentially unused asset candidates.
- UI Toolkit window, progress and cancellation, search and filters.
- JSON and CSV reports, Edit Mode tests, UPM package and MIT license.
