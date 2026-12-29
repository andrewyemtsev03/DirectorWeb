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

## What changes on the test machine

- Install writes `%LOCALAPPDATA%\Programs\Director AI`, a Start menu shortcut and optionally a desktop shortcut. Registration uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DirectorAI-214`. Existing installation folders and shortcut collisions stop a new install. A matching installed copy reopens onboarding.
- Missing prerequisites require an internet connection and separate consent as described below.
- Use Quit Director before Windows Settings → Apps → Installed apps → Director AI → Uninstall. Closing the app window alone may leave work running. Removal runs from a temporary copy so Windows can release the installed launcher. A copy named DirectorAI-{GUID}.exe can remain in Windows Temp. Removal compares package bytes and shortcut targets. Unknown or edited files remain and can prevent reinstall until the retained folder is moved aside. The installer never cleans projects or the separate `%LOCALAPPDATA%\Director` data directory. There is no upgrade or repair mode.

## Optional downloads

After app installation, choose Install for each missing tool, or close and resume later from the Start menu. Check again refreshes detection. Setup checks file names and Node version metadata. It does not verify provider accounts. Nothing is downloaded by choosing an assistant. Each Install button authorizes only that step.

- [Run Director AI](tools.png) offers a private Node.js 26.15.1 LTS when Node 22+ is missing or [too old](update.png). The [WinGet LTS manifest](https://github.com/microsoft/winget-pkgs/blob/master/manifests/o/OpenJS/NodeJS/LTS/26.15.1/OpenJS.NodeJS.LTS.installer.yaml) specifies machine scope. Instead setup downloads only node.exe directly from nodejs.org to %LOCALAPPDATA%\Programs\Director AI Runtime\26.15.1. Packages.cs pins x64 and ARM64 SHA-256 values from the [official checksums](https://nodejs.org/dist/v26.15.1/SHASUMS256.txt). Cancel download discards unfinished bytes. Setup verifies the private executable before use. No global PATH change, npm or automatic runtime updates. This runtime stays after uninstall with the other separately installed tools.
- [Save project history](git.png) requests [Git.Git](https://github.com/microsoft/winget-pkgs/blob/master/manifests/g/Git/Git/2.56.1.2/Git.Git.installer.yaml) interactively. Git is required to create projects.
- [Choose an assistant](choice.png) then [install the selected tool](provider.png). The catalog entries are [OpenAI.Codex](https://github.com/microsoft/winget-pkgs/blob/master/manifests/o/OpenAI/Codex/0.180.0/OpenAI.Codex.installer.yaml) and [Anthropic.ClaudeCode](https://github.com/microsoft/winget-pkgs/blob/master/manifests/a/Anthropic/ClaudeCode/2.1.356/Anthropic.ClaudeCode.installer.yaml). A single already detected provider is suggested automatically.
- These manifest snapshots verify IDs and upstream sources. [WinGet](https://learn.microsoft.com/en-us/windows/package-manager/winget/install) resolves current versions using the exact ID, winget source and user scope. No automatic license acceptance, shell commands, elevation request by setup or hash overrides. Supporting packages may be required, including Visual C++ runtime and ripgrep for Codex. Decline unexpected elevation or unwanted agreements in the package window. Windows policy or unmet machine dependencies may prevent installation.
- During [progress](progress.png) review prompts and cancel directly in the package window. Closing setup is blocked while a package runs. Completed third-party changes are not rolled back. Setup rescans after completion. [Retry](retry.png) after failure or reopen Director AI to refresh detection. [Official fallback links](fallback.png) appear when WinGet is missing or a step fails. External pages may require additional manual steps.

## Verification record

Final local candidate, 1,353,216 bytes, SHA-256 e8ac15eb730ddac0fc41ee95cd3bb1ee15e3fec0a7f1dc8aaefa21a7cf6cf4a7.

The release's web/app.js also links Install to documentation. Sign in starts the selected login command from server/engines.js (claude auth login or codex login) in a command window. Follow the prompts and choose Check again in Director AI. The installer never signs anyone in.

Additional isolated checks covered retaining Director/app data and a sibling project.crew folder, distinguishing old Node from missing Node, and rechecking the selected provider when the other one is installed. The install path stays outside Director/app because Electron may clean that directory.

`node build.cjs --test` passed. Checks.cs loads the candidate to verify the entry point and embedded archive. A separate harness uses the same sources, fake registration and disposable installation, desktop and Start menu paths. It checked all 68 installed files, real .lnk creation and removal, desktop opt-out, duplicate install, rollback on registration failure, archive tampering, malformed paths, locked launcher, clean removal and preservation of fixture projects, edits and extra files. Node syntax checks passed for the extracted server scripts. A dummy Node entry point with an isolated environment confirmed hidden launch arguments, working directory and success/failure exits. Tool detection used fixtures for old and missing Node and either or neither provider.

Offscreen client-area renders were inspected in [install.png](install.png), [tools.png](tools.png), [open.png](open.png) and [remove.png](remove.png). Each is 574 × 482 pixels.

Package tests injected a mock command runner and simulated detection state. They covered nonconsent, pre-cancellation, package cancellation, failure, retry, exact arguments, already installed tools, selected provider and refreshed detection. Local byte fixtures checked rejection, cancellation and publication by hash. No live package installation, Node download or provider login was exercised. Verify WinGet console prompts, cancellation, actual catalog availability, private Node download and tool detection in an isolated VM before approval.

Before distribution, check a disposable Windows VM with a standard account. Verify the downloaded EXE under normal Windows protections, real Installed apps registration and temporary uninstall handoff, missing-tool guides, provider sign-in, real app startup and relaunch, high DPI, keyboard navigation, and retention of a sample project after quit and uninstall. These live checks were outside the isolated test. No real user installation, provider calls, signing or publication occurred.
