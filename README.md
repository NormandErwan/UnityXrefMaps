# Unity API references for DocFX [![Build Status](https://img.shields.io/github/actions/workflow/status/NormandErwan/UnityXrefMaps/tests.yml?branch=main)](https://github.com/NormandErwan/UnityXrefMaps/actions/workflows/tests.yml) [![NuGet Package](https://img.shields.io/nuget/v/UnityXrefMaps)](https://www.nuget.org/packages/UnityXrefMaps)

> Automatically add clickable links to the Unity API on a DocFX documentation

Generates references of the Unity API to use with DocFX (the
[cross reference maps](https://dotnet.github.io/docfx/docs/links-and-cross-references.html#cross-reference-to-net-basic-class-library)).
DocFX will set clickable all the references of the Unity API on your documentation.

## Basic usage

1. Make sure you have setup a DocFX documentation. You can follow the
   [DocFxForUnity](https://github.com/NormandErwan/DocFxForUnity) instructions otherwise.

2. Add this line to your `docfx.json`:

    - If you want to reference the latest stable version of Unity:

        ```diff
        "build": {
            "xref": [
        +        "https://normanderwan.github.io/UnityXrefMaps/xrefmap.yml"
            ],
        }
        ```

    - If you want to reference a specific version of Unity:

        ```diff
        "build": {
            "xref": [
        +        "https://normanderwan.github.io/UnityXrefMaps/<version>/xrefmap.yml"
            ],
        }
        ```

      where `<version>` is a Unity version in the form of `YYYY.x` (*e.g.* 2018.4, 2019.3, 2020.1).

    - If you prefer relying in a offline file:

        ```diff
        "build": {
            "xref": [
        +        "UnityXrefMap.yml"
            ],
        }
        ```

      where `UnityXrefMap.yml` has been downloaded from one of the link above and placed next to your `docfx.json`.

3. Generate your documentation!

## Advanced usage

Install tool with: `dotnet tool install --global UnityXrefMaps`.

### Generate documentation for a specific version of the Unity editor

You need to provide at least:

- A `docfx.json` file. You can base it on the [docfx.json in the repository](UnityXrefMaps/docfx.json).
- The version of the Unity editor.

Example:

```bash
unityXrefMaps \
    --repositoryPath xref/Unity/Repository \
    --repositoryTags 6000.3.0f1
```

The hrefs point to the site that documents the version's Scripting API. Unity moved its recent versions to
`https://docs.unity.com/en-us/engine/{0}/script-reference/`. The versions before 6000.0, and 6000.1, 6000.2 and 6000.4,
stay on `https://docs.unity3d.com/{0}/Documentation/ScriptReference/`, whose links omit the `UnityEngine` and
`UnityEditor` namespaces: the tool trims them for these versions. `--apiUrl` replaces this choice for every version, and
its host picks the href format.

### Generate documentation for a specific version of a Unity package

You need to provide at least:

- A `docfx.json` file. You can base it on the [docfx.json in the repository](UnityXrefMaps/docfx.json).
- The package version.
- The API URL, which will be different for each package. Without it, the tool builds the hrefs of the Unity editor.

Example:

```bash
unityXrefMaps \
    --repositoryUrl "https://github.com/needle-mirror/com.unity.inputsystem.git" \
    --repositoryTags '1.0.0' \
    --apiUrl "https://docs.unity3d.com/Packages/com.unity.inputsystem@{0}/api/"
```

An `--apiUrl` that matches `--packageRegex` (default: `https://docs.unity3d.com/Packages/`) documents a package. The tool
checks it before any other rule, so the package hrefs keep the docs.unity3d.com format.

### Listing the versions a build would generate

Without `--repositoryTags`, the build generates a map for the newest tag of each supported `major.minor` version. The
`versions` command prints these tags as JSON for an already cloned repository, without fetching or resetting it. Tags
without a `major.minor.patch` version are ignored. Give it the build's `--apiUrl` and `--packageRegex` for a package, so
that it skips the same versions.

Example:

```bash
unityXrefMaps versions \
    --repositoryPath xref/Unity/Repository
```

Output: `[{"ShortVersion":"6000.7","Raw":"6000.7.0f1"},{"ShortVersion":"6000.3","Raw":"6000.3.30f1"}]`.

### Skipping versions past their end of support

Both commands skip a version from its end of support date on. The dates come from
[endOfSupport.json](UnityXrefMaps/endOfSupport.json), shipped with the tool; `--endOfSupportFilePath` replaces it:

```json
{
  "editor": { "6000.0": "2026-10-16" },
  "packages": { "com.unity.inputsystem": { "1.7": "2025-06-30" } }
}
```

- `editor`: the Unity editor dates, by `major.minor` version.
- `packages`: the dates of each package, by `major.minor` version. A package is named by the path segment before `@`
  in `--apiUrl` (`com.unity.inputsystem`); a package without one keeps every version.
- A version, or a package, absent from the file is kept.
- `--repositoryTags` is never filtered: pass the tag of a version past its end of support to build it anyway.

In this repository, a monthly workflow updates the `editor` dates from [endoflife.date](https://endoflife.date/unity)
and opens a pull request. Package dates are written by hand: no source publishes them.

### Testing that links are generated correctly

Providing an `xrefmap.yml` file will check each `href` element to see if it is a valid URL.

Links answering 429 (Too Many Requests) or 503 (Service Unavailable) are retried, waiting as asked by the `Retry-After` header or with an exponential backoff. `--maxAttempts` sets the maximum number of requests per link (default: see `unityXrefMaps test --help`).

Redirects are not followed: a link answering 3xx is reported as a warning naming its target, and does not fail the
command.

The maps are generated on a best-effort basis: some links point to members Unity does not document, and answer 404.
`--requiredLinks` checks only the required links instead: one documented member per rule that builds an href, listed
in [requiredLinks.json](UnityXrefMaps/requiredLinks.json), shipped with the tool. A 404 there means a broken rule. A
required link absent from the map, e.g. a type newer than the version, is skipped; a map that holds none of them fails
the command. `--requiredLinksFilePath` replaces the file, in the same format, and implies `--requiredLinks`. This
repository's weekly workflow checks each published map with `--requiredLinks`.

Example:

```bash
unityXrefMaps test \
    --xrefPath xrefmap.yml
```

## Contribute

- To run this program:

    1. Install the [.NET SDK](https://dotnet.microsoft.com/download/dotnet) matching the projects' `TargetFramework`.
    2. Install [DocFX](https://www.nuget.org/packages/docfx) as a global tool: `dotnet tool install --global docfx`.
    3. Clone this repository on your computer.
    4. Open a terminal on the cloned repository and run:

        ```sh
        cd UnityXrefMaps
        dotnet run
        ```

- To build and run the tests, as the CI does:

    ```sh
    dotnet test -c Release
    ```

  The tests need DocFX installed and network access: `CommandTests` clone
  [com.unity.inputsystem](https://github.com/needle-mirror/com.unity.inputsystem) and check the generated links
  online, so they run for minutes.

- A change that matters to users adds a line to [`CHANGELOG.md`](CHANGELOG.md) in the same pull request: its header
  says where and how a release uses it.

- For any question or comment, please [open a new issue](https://github.com/NormandErwan/UnityXrefMaps/issues/new).

- If you'd like to contribute, please [fork the repository](https://github.com/NormandErwan/UnityXrefMaps/fork) and use
a feature branch. Pull requests are warmly welcome!

## Disclaimer

This repository is not sponsored by or affiliated with Unity Technologies or its affiliates.
“Unity” is a trademark or registered trademark of Unity Technologies or its affiliates in the U.S. and elsewhere.
