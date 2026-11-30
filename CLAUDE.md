# CLAUDE.md

## Session Bootstrap

`.claude/CLAUDE.md` and `.claude/skills/` are regenerated automatically at every session start by
`.claude/hooks/session-start.sh`, which pulls them fresh from https://github.com/NormandErwan/Claude.
They are never committed here (see `.gitignore`) - no manual sync step needed.

BEFORE any response, plan or action:

1. Read and follow `.claude/CLAUDE.md`.
   If the file cannot be read, stop and report the error before proceeding.

## Repository conventions

- Stack: .NET 10 (`net10.0`), solution `UnityXrefMaps.slnx`, tests on xunit v3 run by
  Microsoft.Testing.Platform (`global.json`).
- Build and test: `dotnet test -c Release`, as `ci.yml` does. It needs the DocFX global tool
  (`dotnet tool install --global docfx`). `CommandTests` clone
  `needle-mirror/com.unity.inputsystem` and check links online: they need network access and run
  for minutes.
- Packages: Central Package Management. Versions live only in `Directory.Packages.props`; a
  `PackageReference` in a `.csproj` carries no `Version`.
- Dependencies: Renovate (`renovate.json`) automerges minor, patch, pin and digest updates; major
  updates wait for review. Its open issue "Dependency Dashboard" is not a backlog task.
- The tool is published Native AOT (`PublishAot`) under the command `unityXrefMaps`
  (`ToolCommandName`, case-sensitive on Linux).
- Line endings: `.cs` files are LF since PR #13. A diff that rewrites a whole file means its line
  endings changed: restore them before committing.
- Git tags: UnityCsReference uses lightweight tags; needle-mirror package repositories use
  annotated tags. Code reading `Tag.Target` must handle both.
- Xref maps are built by `unity-xref-maps.yml` (weekly and on push to `main`) and published to
  the `gh-pages` branch.
- Commits and PR titles: Conventional Commits (`fix:`, `feat:`, `ci:`, `chore(deps):`).
- Backlog: GitHub issues, conventions in `BACKLOG.md`.
