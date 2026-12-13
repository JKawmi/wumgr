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
