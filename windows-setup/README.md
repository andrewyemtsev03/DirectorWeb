# Director AI Windows setup candidate

`Director-AI-Setup.exe` is an unsigned WinForms installer with an offline app payload for one Windows account. It includes Director AI 2.1.4. Keep it local until review and approval. No changes to the live site or GitHub release are part of this build.

## Build and check

From this folder on Windows 10/11 x64 with .NET Framework 4.8, its Framework64 C# compiler, Windows curl and tar, and Node.js 22+ for the build script, run

```text
node build.cjs --test
```

Omit `--test` to build only. Keep `../site/logo.svg` available for the identity check. The first build downloads the pinned ZIP to `.cache/app.zip`. An offline builder can supply that file in advance. On a digest mismatch, discard the cache file and verify the source before retrying. The legacy compiler generates new assembly identifiers and timestamps on each build. Expect the EXE hash to change.

## Release and packaging

Checked the [latest release API](https://api.github.com/repos/andrewyemtsev03/Director/releases/latest) on 29 December 2026. [v2.1.4](https://github.com/andrewyemtsev03/Director/releases/tag/v2.1.4) had one asset, [Director-AI-Windows.zip](https://github.com/andrewyemtsev03/Director/releases/download/v2.1.4/Director-AI-Windows.zip), 1,153,932 bytes. GitHub's asset digest and the downloaded bytes matched SHA-256 `8cb731a3f15cbe81a8d319690c543fd1afa0d62006bbf32c5c0ece905c1e6d85`. Build and runtime both check it. This checks archive integrity. The EXE itself has no publisher signature.

The release's web/director.svg matches the website silhouette after newline normalization. Its companion director.ico and director.png supply the EXE and form artwork. No external font installation is required.

The release package.json has no install dependencies. Its batch file checks for Node.js 22+, offers winget and runs `node server\main.js --hidden`. The GUI uses the same working directory and arguments with no console. The server handles reopening, its own detached process and browser window. Setup omits both shell launchers on disk. Setup.cs adapts the server's desktop shortcut, taskbar and Electron relaunch targets to Director AI.exe and removes PowerShell execution policy overrides. Local policy may therefore prevent optional taskbar or stay-awake helpers. Setup leaves system policy unchanged. Optional package installers may update the user PATH.

## Install, repair and removal

- Setup writes only the app under `%LOCALAPPDATA%\Programs\Director AI`, a Start menu shortcut, an optional desktop shortcut and per-user registration in `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DirectorAI-214`. Keep this key stable across versions. Separate tools require the consent described below.
- **Quit Director AI.** Use that command in the app before installing, repairing, updating or uninstalling. Closing a window can leave the server running. Setup checks the Director data directory (`DIRECTOR_DATA` or `%LOCALAPPDATA%\Director`) for an in-use director.log and a live running.json PID, then checks package and shortcut locks. It never sends a quit request. An unreadable marker, reused PID or file lock can block changes. Check that the same data directory is configured for both processes. A server started with a different override may escape detection.
- Run setup again for [Repair](repair.png) at the same version or [Update](upgrade.png) from an older recognized version. Confirm to replace unchanged managed files and restore missing files, including requested shortcuts. A newer installed version blocks downgrade. Setup checks the registration, paths and a per-install SHA-256 inventory (`DirectorManifest1`). The inventory records the actual installed build, so the incoming EXE can differ. It is local bookkeeping, not a publisher signature. The only supported pre-inventory build is Alex’s known 2.1.4 candidate, SHA-256 `e8ac15eb730ddac0fc41ee95cd3bb1ee15e3fec0a7f1dc8aaefa21a7cf6cf4a7`, with matching registration. Its shortcuts are checked by properties. Other unrecognized installations stop.
- Setup rejects linked paths, including junction ancestors, and stops at changed or unfamiliar destinations. Keep the named file by moving it aside before retrying. Unregistered existing app folders are never adopted. Move a retained folder somewhere safe before reinstalling. Keep projects and their .crew folders together. Unknown files outside the destination list stay in place, including obsolete names absent from a future package.
- In Windows Settings → Apps → Installed apps → Director AI, choose [Uninstall](remove.png). A temporary launcher copy runs removal and may remain as DirectorAI-{GUID}.exe in Windows Temp. Removal skips edited files and shortcuts. A changed launcher blocks removal. Projects, .crew, chats, settings and separate tools remain.
- Changes use sibling GUID .bak files and a registration snapshot. On a caught failure, setup tries to restore registration, shortcuts and files. If recovery fails, keep the backups alongside their originals for manual recovery. Cleanup after successful registration can also leave backups. This is in-process rollback. Power loss, forced termination, concurrent outside changes and persistent access failures can require manual repair.
- The [sign-in guide](open.png) appears with installed tools until a launch succeeds for that assistant. Later launches automatically open Director AI. Hold Shift while opening to revisit the guide. The flag records successful startup only. In Director AI, choose Sign in beside the assistant, follow the command window and browser prompts, then choose Check again. Setup never reads credentials or confirms account status.

## Optional downloads

After app installation, choose Install for each missing tool, or close and resume later from the Start menu. Check again refreshes detection. Setup checks file names and Node version metadata. It does not verify provider accounts. Nothing is downloaded by choosing an assistant. Each Install button authorizes only that step.

- [Run Director AI](tools.png) offers a private Node.js 26.15.1 LTS when Node 22+ is missing or [too old](update.png). The [WinGet LTS manifest](https://github.com/microsoft/winget-pkgs/blob/master/manifests/o/OpenJS/NodeJS/LTS/26.15.1/OpenJS.NodeJS.LTS.installer.yaml) specifies machine scope. Instead setup downloads only node.exe directly from nodejs.org to %LOCALAPPDATA%\Programs\Director AI Runtime\26.15.1. Packages.cs pins x64 and ARM64 SHA-256 values from the [official checksums](https://nodejs.org/dist/v26.15.1/SHASUMS256.txt). Cancel download discards unfinished bytes. Setup verifies the private executable before use. No global PATH change, npm or automatic runtime updates. This runtime stays after uninstall with the other separately installed tools.
- [Save project history](git.png) requests [Git.Git](https://github.com/microsoft/winget-pkgs/blob/master/manifests/g/Git/Git/2.56.1.2/Git.Git.installer.yaml) interactively. Git is required to create projects.
- [Choose an assistant](choice.png) then [install the selected tool](provider.png). The catalog entries are [OpenAI.Codex](https://github.com/microsoft/winget-pkgs/blob/master/manifests/o/OpenAI/Codex/0.180.0/OpenAI.Codex.installer.yaml) and [Anthropic.ClaudeCode](https://github.com/microsoft/winget-pkgs/blob/master/manifests/a/Anthropic/ClaudeCode/2.1.356/Anthropic.ClaudeCode.installer.yaml). A single already detected provider is suggested automatically.
- These manifest snapshots verify IDs and upstream sources. [WinGet](https://learn.microsoft.com/en-us/windows/package-manager/winget/install) resolves current versions using the exact ID, winget source and user scope. No automatic license acceptance, shell commands, elevation request by setup or hash overrides. Supporting packages may be required, including Visual C++ runtime and ripgrep for Codex. Decline unexpected elevation or unwanted agreements in the package window. Windows policy or unmet machine dependencies may prevent installation.
- During [progress](progress.png) review prompts and cancel directly in the package window. Closing setup is blocked while a package runs. Completed third-party changes are not rolled back. Setup rescans after completion. [Retry](retry.png) after failure or reopen Director AI to refresh detection. [Official fallback links](fallback.png) appear when WinGet is missing or a step fails. External pages may require additional manual steps.

## Verification record

Local unsigned candidate, 1,367,552 bytes, SHA-256 `4d2dfc3d8084ab9651b636a078c24b638f0ec3c6360e635ffc4a8a2c63225154`.

`node build.cjs --test` passed 67 checks with the previous candidate supplied at `.cache/prior.exe`. That optional fixture is the exact pre-inventory EXE identified above. Without it, the legacy migration case is skipped. A second fresh 2.1.4 compilation always exercises same-version replacement. The older-version fixture uses a simulated 2.1.3 registration with different launcher and web page bytes.

Checks.cs loads the candidate and verifies its entry point and embedded ZIP. It uses matching sources with fake registration, disposable directories and real .lnk files. Checks include all 68 installed files, syntax of packaged server scripts, a dummy hidden Node launch, package consent and mock command outcomes, startup guidance, a live fixture PID and locked log, a locked launcher, a junction, malformed paths, foreign registration, downgrade refusal, edited files, shortcut collisions, retained data and project.crew. Injected failures cover a shortcut save, a filesystem move and registration writes during installation, update and removal. Offscreen 574 × 482 renders include [install](install.png), [repair](repair.png), [update](upgrade.png), [sign-in](open.png) and [removal](remove.png).

## Remaining Windows VM checks

Use a disposable standard account before approving distribution. No real app session, registration, tool installation, sign-in, signing or publication was used for this verification.

1. Check download protections, installation, actual HKCU values, Start menu, desktop opt-out, redirected folders, high DPI and keyboard navigation.
2. Exercise WinGet prompts, catalog resolution, cancellation, private Node download, real tool detection, both assistants, sign-in, Shift help and subsequent direct launches.
3. Close the app window with work running. Confirm setup blocks changes until Quit Director AI, including detached startup, stale PID, custom data paths and the temporary uninstall handoff.
4. Upgrade an installed build and repair missing files. Check restricted registry access, locked shortcuts, interrupted recovery, edited files, sample projects, .crew and chats through uninstall and reinstall.
