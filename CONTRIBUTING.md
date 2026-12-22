# Development workflow

`main` is the stable branch. Changes land there through pull requests,
not direct commits.

## Rules

1. **Branch for every change.** Name branches by kind:
   - `feature/<short-name>` — new capability, e.g. `feature/inventory-snapshot`
   - `fix/<short-name>` — bug fix
   - `docs/<short-name>` — documentation only
   - `security/<short-name>` — security hardening
2. **Open a pull request into `main`.** Describe what changed, why, and
   how it was tested. Call out any change to the security boundaries
   in [SECURITY.md](SECURITY.md) explicitly.
3. **CI must be green before merge.** The build treats warnings as
   failures, and the self-test and demo run on a Windows runner.
4. **Merge, then delete the branch.** History on `main` should read as
   a series of reviewed, working steps.
5. **Direct commits to `main` are the rare exception** (for example a
   typo fix the owner explicitly approves), not the habit.

## Before opening a pull request

- Build clean: `dotnet build src/PatchMonitor/PatchMonitor.csproj -c Release -warnaserror`
- Self-test passes: `PatchMonitor --self-test`
- No real server data, hostnames, serial numbers, credentials, or
  employer material in code, tests, or sample data — invented data only
- New dependencies need a justification in the pull request; every
  dependency is attack surface
- Anything that opens a port, executes a command, stores a credential,
  or sends data off the machine needs a threat-model update in
  SECURITY.md in the same pull request
