# To do

## Unattended run with WuMgr's rules (low priority, upstream issue 53)

A full command line was dropped: PSWindowsUpdate already does search, install, hide, uninstall, history and remote PCs from PowerShell, through the same Windows Update interface. Only worth building if someone asks for it.

What would be unique: one run, e.g. from Task Scheduler, that applies WuMgr's own rules without the window:
- [ ] Search, then install everything that is not deferred, blacklisted (`Updates.ini`) or hidden; optionally only pre-selected updates
- [ ] Honors the manual download/install mode with its Microsoft signature check
- [ ] Writes the log to a file; exit codes 0 = done, 1 = failed, 2 = reboot needed, 3 = nothing to do
- Builds on the existing `-update` switch; `WuAgent` already works without the window
## Installer and winget (upstream issue 50)

1. [x] Build releases with GitHub Actions instead of locally (`.github/workflows/build.yml`): every push builds both exes; a pushed tag creates a draft release with them, notes from CHANGELOG.md and a provenance attestation
2. [ ] MSI installer: installs to Program Files and adds a Start menu entry
   - Settings move to `%ProgramData%\WuMgr` when installed there
   - Program Files is also where "Always run as Administrator" is allowed
3. [ ] Submit a manifest pointing at the release MSI to `microsoft/winget-pkgs`; later, let the release build open that pull request for every version
4. [ ] Optional: code signing, against SmartScreen warnings for an unsigned exe (Azure Trusted Signing is the cheapest option)

## Single-file release: done in 1.5

- [x] Translations built into the exe; a `Translation.ini` next to it overrides single texts
- [x] No `wumgr.exe.config`: the DPI setting is applied at startup instead
- [x] License linked from the About box
- [x] Release: `wumgr.exe` instead of a zip
- [ ] Optional: settings (`wumgr.ini`) and the `Updates` folder are still created next to the exe; consider `%LocalAppData%\WuMgr` when the exe sits in a shared folder like Downloads (ties in with the installer plan)

## Sharper on high-DPI screens

Up to 1.5 WuMgr ran "system DPI aware": blurry on a screen with a different scaling. Since 1.6 (.NET 10) it sets per-monitor DPI mode at startup, which should solve this.

- [ ] Test on 100/150/200% and with two screens of different scaling: window size, list columns, button images, the settings window; tick off if nothing is blurry or cut off
## Rust rewrite: decided against for now

A rewrite would not make updates faster: searching, downloading and installing is done by the Windows Update service, and WuMgr only waits for it. The slow parts in WuMgr itself (settings file handling) are fixed.

What it would bring:
- Faster start (instant instead of about 0.3 to 0.5 s) and less memory (about 5 to 10 MB instead of 30 to 60 MB)
- No .NET dependency: since 1.6 wumgr.exe needs the .NET 10 Desktop Runtime, which Windows does not include; wumgr-full.exe solves that at about 47 MB, so this matters little
- Memory safety, which C# already has

What it would cost:
- Rewriting about 9,600 lines, and every fix made so far
- WinForms has no Rust equivalent: native Win32 through `windows-rs` (a lot of manual work for the update list with groups, dark mode, tray icon), or egui or Slint (do not look like Windows)
- The Windows Update and Task Scheduler APIs are available in `windows-rs`, so the engine itself is doable
- Fewer potential contributors; the current code is C#

If it is ever done: start with a small separate tool, and keep the window in C#.

## Features

- [ ] System restore point before installing (optional setting)
- [ ] Export the update list or history to CSV
- [ ] Show download and install progress with speed (upstream issue 69); the progress callbacks already exist
- [ ] Scheduled install: install the selected updates at a set time or when the PC is idle
- [ ] Use Windows' own "pause updates" setting, next to Defer
- [x] Clean up downloaded updates with one click, e.g. a button in the Tools section of the settings window that shows how much space each folder takes:
  - Windows' download cache, `C:\Windows\SoftwareDistribution\Download`: stop the Windows Update and BITS services, empty the folder, start them again; also the usual fix for downloads that are stuck or fail
  - WuMgr's own `Updates` folder next to the exe, filled by the manual download/install mode
  - Not while a search, download or install is running; needs administrator rights
- [x] Reset the update history: a button next to the number of history entries deletes Windows Update's database (`SoftwareDistribution\DataStore`); hidden updates come back, Microsoft Update is registered again if it was

## Maintenance

- [x] Automated build on every push (step 1 of the installer plan)
- [ ] Unit tests for dates, version compare, defer logic, `IniFile` and `Signature`
- [ ] Translations of texts added since 1.1; the `[en]` section of `wumgr/Translation.ini` lists every text

## Waiting

- [ ] Upstream issue 117 (stops working after running a while): needs a log from a reproduction
- [ ] Upstream issue 45 (manual install hangs): needs a log from a reproduction
- [ ] Announce the fork on upstream issue 147 ("Dead project?")
