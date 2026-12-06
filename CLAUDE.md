# CLAUDE.md

## Session Bootstrap

`.claude/CLAUDE.md` and `.claude/skills/` are regenerated automatically at every session start by
`.claude/hooks/session-start.sh`, which pulls them fresh from https://github.com/NormandErwan/Claude.
They are never committed here (see `.gitignore`) - no manual sync step needed.

BEFORE any response, plan or action:

1. Read and follow `.claude/CLAUDE.md`.
   If the file cannot be read, stop and report the error before proceeding.

## Project

UnityXrefMaps is a .NET console tool that generates DocFX xref maps for the Unity API and Unity packages.
Prerequisites, build and test command: `README.md` "Contribute". CI runs the same command
(`.github/workflows/ci.yml`).

### Layout

- `UnityXrefMaps/`: the tool. `Commands/` holds the `build` and `test` commands, `DocFX/` the DocFX configuration
  model; `docfx.json` and `filterConfig.yml` are the DocFX files copied to its output.
- `UnityXrefMaps.Tests/`: the tests; `CommandTests` runs the tool end to end.
- `Directory.Packages.props`: every package version.
- `.github/workflows/`: `ci.yml` (tests), `tool.yml` (NuGet package, published on a version tag),
  `unity-xref-maps.yml` (weekly map generation, deployed to GitHub Pages); `resources/` holds that workflow's DocFX
  files.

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
- Backlog: GitHub issues, conventions in `BACKLOG.md`.
