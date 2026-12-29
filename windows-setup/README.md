# Director AI Windows setup candidate

`Director-AI-Setup.exe` is an unsigned, offline WinForms installer for one Windows account. It includes Director AI 2.1.4. Keep it local until review and approval. No changes to the live site or GitHub release are part of this build.

## Build and check

From this folder on Windows 10/11 x64 with .NET Framework 4.8, its Framework64 C# compiler, Windows curl and tar, and Node.js 22+ for the build script, run

```text
node build.cjs --test
```

Omit `--test` to build only. Keep `../site/logo.svg` available for the identity check. The first build downloads the pinned ZIP to `.cache/app.zip`. An offline builder can supply that file in advance. On a digest mismatch, discard the cache file and verify the source before retrying. The legacy compiler generates new assembly identifiers and timestamps on each build. Expect the EXE hash to change.

## Release and packaging

Checked the [latest release API](https://api.github.com/repos/andrewyemtsev03/Director/releases/latest) on 29 December 2026. [v2.1.4](https://github.com/andrewyemtsev03/Director/releases/tag/v2.1.4) had one asset, [Director-AI-Windows.zip](https://github.com/andrewyemtsev03/Director/releases/download/v2.1.4/Director-AI-Windows.zip), 1,153,932 bytes. GitHub's asset digest and the downloaded bytes matched SHA-256 `8cb731a3f15cbe81a8d319690c543fd1afa0d62006bbf32c5c0ece905c1e6d85`. Build and runtime both check it. This checks archive integrity. The EXE itself has no publisher signature.

The release's web/director.svg matches the website silhouette after newline normalization. Its companion director.ico and director.png supply the EXE and form artwork. No external font installation is required.

The release package.json has no install dependencies. Its batch file checks for Node.js 22+, offers winget and runs `node server\main.js --hidden`. The GUI uses the same working directory and arguments with no console. The server handles reopening, its own detached process and browser window. Setup omits both shell launchers on disk. Setup.cs adapts the server's desktop shortcut, taskbar and Electron relaunch targets to Director AI.exe and removes PowerShell execution policy overrides. Local policy may therefore prevent optional taskbar or stay-awake helpers. No system policy, PATH or prerequisite is changed by setup.

## What changes on the test machine

- Install writes `%LOCALAPPDATA%\Programs\Director AI`, a Start menu shortcut and optionally a desktop shortcut. Registration uses `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\DirectorAI-214`. Existing installation folders and shortcut collisions stop a new install. A matching installed copy reopens onboarding.
- Prerequisite checks inspect Node file version metadata and tool names in absolute Windows paths. A detected CLI may still need configuration. Explicit clicks open [Node LTS](https://nodejs.org/en/download), [Git for Windows](https://git-scm.com/install/windows), [Claude Code](https://code.claude.com/docs/en/setup) or [Codex CLI](https://developers.openai.com/codex/cli/). Third-party setup may require terminal steps or permissions. Check again after installation. Provider sign-in happens separately through the app and provider browser or terminal. Setup never checks credentials.
- Use Quit Director before Windows Settings → Apps → Installed apps → Director AI → Uninstall. Closing the app window alone may leave work running. Removal runs from a temporary copy so Windows can release the installed launcher. A copy named DirectorAI-{GUID}.exe can remain in Windows Temp. Removal compares package bytes and shortcut targets. Unknown or edited files remain and can prevent reinstall until the retained folder is moved aside. The installer never cleans projects or the separate `%LOCALAPPDATA%\Director` data directory. There is no upgrade or repair mode.

## Verification record

Final local candidate, 1,344,000 bytes, SHA-256 `9f3d896e1d6fdb5a86ccb4add748a37c49ad5c1d5003cd2a757a74e2a733047e`.

The upstream batch file offers installation only for missing Node. Setup also identifies an [old Node version](update.png) and directs the user to update it. Git is needed when creating projects. Setup checks both before showing the [assistant choice](choice.png). It suggests the sole detected provider if present. The [single-provider guide](provider.png) stays selected during rechecks and changes no provider settings. An explicit click opens documentation. The release's web/app.js also links Install to documentation. Sign in starts the selected login command from server/engines.js (claude auth login or codex login) in a command window. Follow the prompts and choose Check again in Director AI. The installer never signs anyone in.

Additional isolated checks covered retaining Director/app data and a sibling project.crew folder, distinguishing old Node from missing Node, and rechecking the selected provider when the other one is installed. The install path stays outside Director/app because Electron may clean that directory.

`node build.cjs --test` passed. Checks.cs loads the candidate to verify the entry point and embedded archive. A separate harness uses the same sources, fake registration and disposable installation, desktop and Start menu paths. It checked all 68 installed files, real .lnk creation and removal, desktop opt-out, duplicate install, rollback on registration failure, archive tampering, malformed paths, locked launcher, clean removal and preservation of fixture projects, edits and extra files. Node syntax checks passed for the extracted server scripts. A dummy Node entry point with an isolated environment confirmed hidden launch arguments, working directory and success/failure exits. Tool detection used fixtures for old and missing Node and either or neither provider.

Offscreen client-area renders were inspected in [install.png](install.png), [tools.png](tools.png), [open.png](open.png) and [remove.png](remove.png). Each is 574 × 482 pixels.

Before distribution, check a disposable Windows VM with a standard account. Verify the downloaded EXE under normal Windows protections, real Installed apps registration and temporary uninstall handoff, missing-tool guides, provider sign-in, real app startup and relaunch, high DPI, keyboard navigation, and retention of a sample project after quit and uninstall. These live checks were outside the isolated test. No real user installation, provider calls, signing or publication occurred.
