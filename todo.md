# To do

## Command-line mode (upstream issue 53)

Run WuMgr from scripts or Task Scheduler, without the window.

- [ ] `wumgr -cli <command>`: `search`, `list`, `download`, `install`, `hide`, `unhide`, `uninstall`
- [ ] Choose updates with `--kb KB5012170,...`, `--all` or `--category <name>`
- [ ] Options: `--offline`, `--manual` (download and install without Windows Update), `--json`
- [ ] Output as text, or JSON with `--json`
- [ ] Exit codes: 0 = done, 1 = failed, 2 = reboot needed, 3 = nothing to do
- [ ] `WuAgent` already works without the window; it needs a loop that waits for its background callbacks, and `WinConsole` to attach to the terminal
- [ ] Keep the window code unchanged
- Effort: about a day, plus testing as administrator

## Installer and winget (upstream issue 50)

1. [ ] Build releases with GitHub Actions instead of locally, so every release zip is reproducible
2. [ ] MSI installer: installs to Program Files and adds a Start menu entry
   - Settings move to `%ProgramData%\WuMgr` when installed there
   - Program Files is also where "Always run as Administrator" is allowed
3. [ ] Submit a manifest pointing at the release MSI to `microsoft/winget-pkgs`; later, let the release build open that pull request for every version
4. [ ] Optional: code signing, against SmartScreen warnings for an unsigned exe (Azure Trusted Signing is the cheapest option)

## Single-file release: only wumgr.exe

Ship one `wumgr.exe` (about 400 KB) as the release asset instead of a zip. The update engine and Task Scheduler interop are already built into the exe.

- [ ] `Translation.ini`: embed it as a resource; a `Translation.ini` next to the exe still wins, for translators
- [ ] `wumgr.exe.config` holds two settings:
  - `supportedRuntime` 4.8.1: not needed, the exe runs on the .NET Framework 4.8 built into Windows 10 1903+ and Windows 11. Consider targeting 4.8, because 4.8.1 is not on every Windows 10
  - `DpiAwareness = PerMonitorV2`: the hard part. Without it the window is blurry or badly scaled on high-DPI screens and when moved between monitors. .NET Framework only reads it from the file. Options, best first:
    1. Declare PerMonitorV2 in an embedded `app.manifest` and test scaling on 100/150/200% and across two monitors
    2. Redirect the configuration (`AppDomain` `APP_CONFIG_FILE`) to a config written on first run
- [ ] `LICENSE` and `CHANGELOG.md`: linked from the release page and the About box. The GPL wants the license to come with the program, so show it, or link to it, from About
- [ ] Settings: `wumgr.ini` and the `Downloads` folder are created next to the exe. A lone exe in the Downloads folder would scatter files there; use `%LocalAppData%\WuMgr` when the exe folder is not a dedicated one (ties in with the installer plan)
- [ ] Release: upload `wumgr.exe` plus a SHA-256 checksum. An unsigned exe gets more SmartScreen and browser warnings than a zip; code signing (installer plan, step 4) fixes that

## Rust rewrite: decided against for now

A rewrite would not make updates faster: searching, downloading and installing is done by the Windows Update service, and WuMgr only waits for it. The slow parts in WuMgr itself (settings file handling) are fixed.

What it would bring:
- Faster start (instant instead of about 0.3 to 0.5 s) and less memory (about 5 to 10 MB instead of 30 to 60 MB)
- No .NET dependency, which does not matter on Windows 10 and 11 where .NET Framework 4.8 is built in
- Memory safety, which C# already has

What it would cost:
- Rewriting about 9,600 lines, and every fix made so far
- WinForms has no Rust equivalent: native Win32 through `windows-rs` (a lot of manual work for the update list with groups, dark mode, tray icon), or egui or Slint (do not look like Windows)
- The Windows Update and Task Scheduler APIs are available in `windows-rs`, so the engine itself is doable
- Fewer potential contributors; the current code is C#

If it is ever done: start with the command-line mode as a separate Rust tool, and keep the window in C#.

## Features

- [ ] System restore point before installing (optional setting)
- [ ] Export the update list or history to CSV
- [ ] Show download and install progress with speed (upstream issue 69); the progress callbacks already exist
- [ ] Scheduled install: install the selected updates at a set time or when the PC is idle
- [ ] Use Windows' own "pause updates" setting, next to Defer

## Maintenance

- [ ] Automated build on every push (step 1 of the installer plan)
- [ ] Unit tests for dates, version compare, defer logic, `IniFile` and `Signature`
- [ ] Translations of texts added since 1.1; the `[en]` section of `wumgr/Translation.ini` lists every text

## Waiting

- [ ] Upstream issue 117 (stops working after running a while): needs a log from a reproduction
- [ ] Upstream issue 45 (manual install hangs): needs a log from a reproduction
- [ ] Announce the fork on upstream issue 147 ("Dead project?")
