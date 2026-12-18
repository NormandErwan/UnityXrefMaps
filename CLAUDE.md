# CLAUDE.md

## Session Bootstrap

`.claude/CLAUDE.md` and `.claude/skills/` are regenerated automatically at every session start by
`.claude/hooks/session-start.sh`, which pulls them fresh from https://github.com/NormandErwan/Claude.
They are never committed here (see `.gitignore`) - no manual sync step needed. A change to them goes
upstream to that repository: an edit here is lost at the next session start. Skills this repository adds
to the roster: `skills.txt`.

BEFORE any response, plan or action:

1. Read and follow `.claude/CLAUDE.md`.
   If the file cannot be read, stop and report the error before proceeding.

## Project

UnityXrefMaps is a .NET console tool that generates DocFX xref maps for the Unity API and Unity packages.
Prerequisites, build and test command: `README.md` "Contribute". CI runs the same command
(`.github/workflows/tests.yml`).

### Stack

- C# console app, `TargetFramework` in each `.csproj`. Libraries: System.CommandLine (commands),
  LibGit2Sharp (Unity repositories), YamlDotNet (xref map files), versions in `Directory.Packages.props`.
- Tests: xUnit v3 on Microsoft.Testing.Platform (`global.json`).

### Commands

- Full suite: README, slow (`CommandTests`). While iterating, run one test class:
  `dotnet test --project UnityXrefMaps.Tests -- --filter-class "UnityXrefMaps.Tests.<Class>"`.

### Layout

- `UnityXrefMaps/`: the tool. `Commands/` holds the `build`, `test` and `versions` commands, `DocFX/` the DocFX configuration
  model; `docfx.json` and `filterConfig.yml` are the only DocFX files, also used by `unity-xref-maps.yml`.
  `endOfSupport.json`: the end of support dates that skip versions, embedded in the tool.
  `requiredLinks.json`: one documented uid per href rule, checked weekly by `test --requiredLinks`, embedded in the tool.
- `UnityXrefMaps.Tests/`: the tests; `CommandTests` runs the tool end to end. A test needing a git
  repository builds a throwaway one with `TestRepository`.
- `Directory.Packages.props`: every package version.
- `.github/workflows/`: `tests.yml` (tests), `release.yml` (NuGet package and GitHub Release, published on a version tag; release notes from
  `CHANGELOG.md` and `.github/release-notes.json`),
  `unity-xref-maps.yml` (weekly map generation, deployed to GitHub Pages), `update-end-of-support.yml` (monthly pull
  request updating the editor dates of `endOfSupport.json`).

### Conventions

- Packages: Central Package Management. Versions live only in `Directory.Packages.props`; a
  `PackageReference` in a `.csproj` carries no `Version`.
- Renovate's open issue "Dependency Dashboard" is not a backlog task. Its automerge rules:
  `renovate.json`.
- Line endings: LF everywhere except `*.cmd`/`*.bat`, enforced by `.gitattributes` and
  `.editorconfig`. A diff that rewrites a whole file means its line endings changed: restore them
  before committing.
- Git tags: UnityCsReference uses lightweight tags; needle-mirror package repositories use
  annotated tags. Code reading `Tag.Target` must handle both.
- Commits and PR titles: Conventional Commits (`fix:`, `feat:`, `ci:`, `chore(deps):`).
- PR whose change users notice (a `feat` or `fix` title, or a breaking `!`) -> its line under `## [Unreleased]` in
  `CHANGELOG.md`, in the same PR; a breaking change under `### Breaking changes`, saying what the user must change.
- Backlog: GitHub issues, conventions in `BACKLOG.md`.
