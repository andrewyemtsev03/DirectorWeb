# Private runtime handoff

The shared build and candidate now use this module. See the [installer README](../README.md) for combined verification. No package manager, registry, global PATH, system TLS settings, app data or credentials are used by this module.

## Integration requirements

1. Compile `PrivateRuntime.cs` into the GUI and test harness with .NET Framework 4.8 and `/r:System.IO.Compression.dll`. Ensure the host targets .NET Framework 4.8 for OS TLS defaults. With legacy csc, check the host's assembly-level TargetFramework attribute and runtime configuration. Test HTTPS from the actual host before release. Leave certificate verification and Windows policy enabled.
2. Pass a dedicated local root such as `Path.Combine(Local, @"Programs\Director AI Runtime")` to `PrivateRuntime.Native(root)`. Keep this separate from app files, projects and Electron data. Use a short local path without junctions. Allow room for the roughly 100-character npm subpaths plus the staging directory under legacy MAX_PATH.
3. Run detection on a worker. The full tree is hashed on each call. Do not automatically trust the legacy single-file Node directory or put it on PATH. If external Node qualifies, check for npm and npx too. Keep the private root out of ordinary executable search and validate private generations through this module only.
4. If necessary, offer a download of Node LTS with npm and npx. On explicit consent only, run Install on a worker with the existing cancellation token. Progress is an optional worker callback. Marshal it to the UI thread. Show retry for network, verification, lock, space or access errors. If the token is cancelled, treat an aborted download as cancelled even if the HTTP stream throws IOException. Refresh detection after completion. Do not invoke the old single-file downloader.
5. Use the returned absolute directory for the launcher's Node path and child PATH. Pass your normal command arguments and working directory. Preserve existing environment filtering. The normal install path does not require running npm, npx or any ZIP scripts.

```csharp
var runtime = PrivateRuntime.Native(root);
string bin = runtime.Detect(token);
if (bin == null && approved)
    bin = runtime.Install(token, reportProgress);
if (bin != null) {
    info.FileName = Path.Combine(bin, "node.exe");
    info.EnvironmentVariables["PATH"] =
        PrivateRuntime.ChildPath(bin, info.EnvironmentVariables["PATH"]);
}
```

Here info is a ProcessStartInfo with UseShellExecute false. If bin is null, return to readiness unless a complete external runtime is available. Re-resolve on subsequent launches. Never cache a directory as proof of integrity.

## Repair and recovery

Each successful publication atomically renames a verified sibling stage into a new numbered generation. Detection selects the newest fully valid generation for the native architecture. Any missing, added, modified or inaccessible file invalidates that generation. A locked or damaged predecessor remains untouched. The old bare node.exe location is never consulted. A failed publication cannot overwrite the old copy. Another writer winning the same rename may cause an IOException. Recheck before retrying.

The commit point is the directory rename. Cancellation before commit removes staged files on a best-effort basis. A crash or lock can leave an ignored staging folder. No automatic deletion of old generations occurs. This costs disk space on repeated repairs and keeps unknown files safe. Do not install packages globally into the private tree. It is intended to remain immutable. Refresh both archive and tree pins when updating Node.

## Standalone verification

Run in Windows PowerShell inside `windows-setup/runtime-tests`. The first command fetches official fixtures only. It requires a Node version with fetch. Subsequent commands work offline with those cached fixtures.

```powershell
node archives.cjs
if ($LASTEXITCODE) { throw 'Fixture verification failed' }
$env:TEMP = $env:TMP = "$PWD\.cache"
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.IO.Compression.dll /out:.cache\Tests.exe ..\PrivateRuntime.cs Test.cs
if ($LASTEXITCODE) { throw 'Compilation failed' }
& .\.cache\Tests.exe
if ($LASTEXITCODE) { throw 'Runtime checks failed' }
```

The test uses a new directory under the ignored local .cache folder. No extracted executable or script runs. The Node helper independently reads ZIP directory entries, sorts relative file paths with tab-separated lowercase SHA-256 values and LF terminators, then hashes those UTF-8 rows. The C# module repeats the tree check from disk. Both x64 and ARM64 matched 1,939 files each.

[Official Node 26.15.1 checksums](https://nodejs.org/dist/v26.15.1/SHASUMS256.txt) checked against downloaded fixtures on 29 December 2026.

| Windows ZIP | SHA-256 |
| --- | --- |
| [x64](https://nodejs.org/dist/v26.15.1/node-v26.15.1-win-x64.zip) | d2547f11d5f9b9d227c73ae32ce7c47ea9acfdf1fe77421268909c5e0c37de1e |
| [ARM64](https://nodejs.org/dist/v26.15.1/node-v26.15.1-win-arm64.zip) | 41319cc1ed09ff2ec785fcc23343867d03e9479c5ebed3546a7fa50fb220729a |

Local checks passed for missing runtime, unsafe paths, bad archive, cancellation before download and after extraction, full x64 and ARM64 validation, PATH order, npm corruption, missing npx, failed staging, retry beside an exclusively locked file, preservation of extra files and recovery after restoring npx. The integrated EXE passed its HTTPS HEAD diagnostic. Live GUI transfer, execution of the downloaded runtime and native ARM64 operation remain untested. No host installation was performed.
