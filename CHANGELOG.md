# Changelog

What users of the tool and of the published xref maps need to know about each version: breaking changes first, then
highlights. The release notes of a version tag start with its section here, followed by the list of its pull requests.

A pull request whose change matters to users adds a line under `## [Unreleased]`. Before tagging a version, rename
that heading to `## [X.Y.Z] - YYYY-MM-DD`, the format of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/):
the release fails when the tagged version has no section.

## [Unreleased]

### Breaking changes

- The tool targets .NET 10: install the .NET 10 runtime (0.0.4 needed .NET 9).
- Without `--repositoryTags`, `build` and the new `versions` command skip every `major.minor` version past its end of
  support date, read from the `endOfSupport.json` shipped with the tool (`--endOfSupportFilePath` replaces it). 0.0.4
  built every version. A version absent from the file is still built. To build an unsupported version, pass its tag
  with `--repositoryTags`.
- `build` now exits with an error when an xref map has no references, when `docfx.json` has no `build.dest`, and when
  `--repositoryPath` holds a clone of another repository (0.0.4 reset it).
- Without `--apiUrl`, each Unity editor version links to the site that documents it: docs.unity.com for 6000.0, 6000.3
  and later, docs.unity3d.com for the older versions and for 6000.1, 6000.2 and 6000.4, with `UnityEngine` and
  `UnityEditor` trimmed. Passing `--trimNamespaces` is no longer needed for these versions. 0.0.4 linked every version
  to docs.unity3d.com, where the 6000.x operator pages answer 404. A docs.unity.com `--apiUrl` ignores
  `--trimNamespaces`.
- Xref maps changed: operator hrefs now point to their Unity Scripting API page, multidimensional array uids keep their
  bounds, and package member hrefs are taken from their uid. On docs.unity3d.com, an event's page is joined to its type
  with a dash (`Application-unloading`), an indexer's page is `Type.Index_operator`, and a conversion operator's page is
  named after its source type when implicit, its target type when explicit, as Unity names them. Up to 2022.1,
  2021.3 excepted, an explicit conversion's page is `operator_` alone (`Vector2Int-operator_`), as Unity names it there.

### Highlights

- The 6000.x maps link to the site that documents each version: their operator links no longer answer 404.
- New `versions` command, listing the tags a build would generate.
- New options: `--packageRegex`, `--endOfSupportFilePath` and `test --maxAttempts`. `--repositoryTags` is now
  optional. No option was removed or renamed.
- New `test --requiredLinks` option: checks only one documented member per rule that builds an href, listed in the
  `requiredLinks.json` shipped with the tool (`--requiredLinksFilePath` replaces it), instead of every link. The
  published maps are now checked this way each week. The maps are generated on a best-effort basis: some links point
  to members Unity does not document, and answer 404.
- `test` no longer follows redirects: a link answering 3xx is reported as a warning naming its target, a 404 still
  fails the command.
- Warnings and errors are written as GitHub Actions annotations when the tool runs in a workflow.

## [0.0.4] - 2025-09-26

### Fixed

- The tool returns the exit code of its command, so a failed build fails the calling script.

## [0.0.3] - 2025-09-26

### Fixed

- `build.dest` in `docfx.json` is read relative to the `docfx.json` file, not to the working directory.

## [0.0.2] - 2025-09-26

### Added

- `--docFxAdditionalArguments` option, passed to DocFX.

### Changed

- DocFX runs as the global `docfx` tool instead of `dotnet docfx`.

## [0.0.1] - 2025-09-25

First version published on NuGet, by [Borja Domínguez](https://github.com/bdovaz).

### Added

- `dotnet tool install --global UnityXrefMaps` installs the generator as a .NET tool, with `build` and `test`
  commands.
- Xref maps of Unity packages: `--repositoryUrl` takes a package repository, such as the
  [needle-mirror](https://github.com/needle-mirror) ones, and `--trimNamespaces` removes the given namespaces from the generated hrefs.
- `--repositoryTags`, `--apiUrl`, `--docFxConfigurationFilePath` and `--xrefMapsPath` options.

## Before 0.0.1 - 2019 to 2023

The generator was a program in this repository, never published on NuGet. A weekly workflow ran it on the
[UnityCsReference](https://github.com/Unity-Technologies/UnityCsReference) tags and published the xref map of each
Unity editor version on GitHub Pages:

- `https://normanderwan.github.io/UnityXrefMaps/xrefmap.yml` for the latest stable version,
- `https://normanderwan.github.io/UnityXrefMaps/<version>/xrefmap.yml` for a given `YYYY.x` version.

[Unreleased]: https://github.com/NormandErwan/UnityXrefMaps/compare/0.0.4...HEAD
[0.0.4]: https://github.com/NormandErwan/UnityXrefMaps/compare/0.0.3...0.0.4
[0.0.3]: https://github.com/NormandErwan/UnityXrefMaps/compare/0.0.2...0.0.3
[0.0.2]: https://github.com/NormandErwan/UnityXrefMaps/compare/0.0.1...0.0.2
[0.0.1]: https://github.com/NormandErwan/UnityXrefMaps/releases/tag/0.0.1
