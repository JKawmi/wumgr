# Changelog
All notable changes to this project will be documented in this file.
This project adheres to [Semantic Versioning](http://semver.org/).

## [1.9] - 2026-12-15
### Added
- Update details: a double click on an update, Enter or Details in the right-click menu shows its category, KB number, date, size, state and Windows' description of it, with links to the KB article and Microsoft's page. A double click no longer ticks or unticks the update; a click on its checkbox does
- F5 searches for updates
- While searching, the status shows how long it has been running, e.g. "Checking for Updates... 0:15"

### Changed
- German: the 56 texts added since 1.1 that were still shown in English are translated, among them the settings window, the Defer tab and the tooltips

## [1.8] - 2026-12-15
### Added
- Download progress shows how much is downloaded, the speed and about how long it still takes; installs show the percent (upstream issue 69)
- Export the update list to CSV from its right-click menu, which also has Copy; with the list separator of the region, for Excel
- Optional restore point before installing updates (Settings → General). If none can be created, WuMgr asks whether to install anyway

## [1.7] - 2026-12-15
### Added
- Clean up downloaded updates from the settings window (Tools): shows how much space Windows' download cache and WuMgr's Updates folder take, and empties both. The Windows Update and BITS services are stopped for that and started again; the saved update list and wsusscn2.cab are kept. The two sizes open their folders in Explorer
- Reset the update history from the settings window (Tools): deletes Windows Update's database (SoftwareDistribution\DataStore), which Windows builds again on the next search. Hidden updates are shown again; Microsoft Update stays registered if it was. Needs administrator rights

### Fixed
- The new version notice shortened 1.6.1 to "1.6"

### Changed
- The version is shown like the releases are named, e.g. v1.6.1 instead of v1.6a, in the title, the About box and the log

## [1.6.1] - 2026-12-14
### Fixed
- Crash in 1.6 when clicking "Visit WuMgr on GitHub" or the new version link
- Sizes over 2 GB were empty after WuMgr was restarted
- Updates without a KB number, like drivers, overwrote each other in the saved list, so after a restart a driver could show the size and details of another one
- Downloads of files over 2 GB failed
- A download from a server that stopped sending hung forever; it now fails after 2 minutes

### Changed
- Downloads use the current .NET web client and read in larger blocks
- When a server refuses a manual download (often an expired link to a driver), the log says so and suggests downloading without 'Manual' mode, instead of showing the error text

### Removed
- The "Support URL" link to the Microsoft support page of the selected update

## [1.6] - 2026-12-14
### Changed
- WuMgr runs on .NET 10 instead of .NET Framework, in two downloads: wumgr.exe (under 1 MB) needs the .NET 10 Desktop Runtime and offers to download it when it is missing; wumgr-full.exe (about 47 MB) has the runtime built in and runs on any 64-bit Windows 10 or 11
- Sharp on every screen: the window follows the scaling of the screen it is on
- Tools are in the settings window: the Windows Update service is a checkbox there, and entries of a Tools folder next to wumgr.exe are buttons
- About is a link in the settings window
- The title bar menu has only the Windows entries again, and the tray menu has Settings, About and Exit
## [1.5] - 2026-12-14
### Changed
- WuMgr is a single file: the translations are built into wumgr.exe and wumgr.exe.config is no longer needed. A Translation.ini next to wumgr.exe still overrides single texts, for translators
- No Translation.ini is written next to wumgr.exe any more
- Runs on .NET Framework 4.8, no longer asks for 4.8.1

## [1.4] - 2026-12-14
### Added
- Settings window, opened from the "Settings" link above the update list or from the title bar and tray menus: language (until now only settable in wumgr.ini), the startup options and the new version check
- Optional check for new versions, off by default; it asks GitHub for the latest release once a day

### Security
- Manual install only installs files signed by Microsoft; update downloads often come over plain http, so a file swapped on the way was installed with administrator rights. `AllowUnsigned=1` under `[Options]` in wumgr.ini turns the check off
- The offline update catalog (wsusscn2.cab) is downloaded over https and only used when signed by Microsoft
- "Always run as Administrator" only works when WuMgr is in Program Files. In other folders any program could replace wumgr.exe or its Tools and get administrator rights without a prompt; such a task from an older version is removed

### Fixed
- Saving the update list took seconds with many updates and froze the window
- Showing the list read the settings file several times for every update
- Opening the history read the whole update history again every time
- Saving the update list failed when its folder did not exist yet

### Changed
- The Options tab is called Search, as it holds how updates are searched and installed
- The log opens about 9 lines high and can not be made smaller than about 5
- No white border around the log in dark mode; wider KB, date and size columns by default
## [1.3.1] - 2026-12-14
### Fixed
- Crash (NullReferenceException in IsDeferredItem) when a list was shown again with updates already checked

## [1.3] - 2026-12-13
### Added
- Update deferral: a new Defer tab holds back updates for 3 to 30 days after their release; deferred updates are greyed out, skipped by Select All and not announced. Definition updates are not deferred by default
- Translations are included in the download, and a Swedish translation thx @SoupLette
- The log can be resized by dragging the gap above it
- Time stamps in the log
- Confirmation before canceling an operation
- "Visit WuMgr on GitHub" link to the releases page

### Fixed
- Manual install: Office updates were reported as installed without being installed
- Manual install: updates that are not applicable were counted as installed
- The translation was picked from the language Windows was installed with instead of the display language
- Brazilian Portuguese and Chinese translations never loaded
- Error messages could stack up when searches kept failing
- The "some updates failed" message was not shown when an installation failed
- System Center Endpoint Protection client updates failed to install

### Changed
- Window title and About box point to this fork, crediting David Xanatos as the original author
## [1.2] - 2026-12-13
### Added
- Dark mode; follows the Windows app theme automatically (Windows 10+), with a toggle checkbox to override it thx @revoconner
- Tooltips for all controls (English only for now) thx @revoconner
- Copy / Select All context menu for the log
- Window position, size, column widths and column order are remembered

### Fixed
- High DPI: the DpiAwareness setting added in 1.1 never took effect; it needs .NET Framework 4.7+ thx @revoconner
- Non-ASCII text in translation INI files was garbled when the system locale differed from the language thx @Raymai97
- Typos in comments thx @zolong1
- Manual install reported updates without download URLs as installed; only updates that actually installed are moved now
- Update history dates were shown in UTC instead of local time
- Dates are shown in the regional date format instead of the UI language's format, and stored culture independent
- Ctrl+C was captured for the whole window, so the log could not be copied
- The window could open behind other windows

### Changed
- Requires .NET Framework 4.8.1 (was 4.6.1)

## [1.1] - 2019-12-11
### Added
- DpiAwareness
- Application ID column
- support for DeploymentAction='OptionalInstallation'


## [1.0] - 2019-10-19
### Added
- Added italian translation thx @irondave
- Added Brazilian Portuguese translation thx @Possessed777
- Added ini option to select language

### Fixed
- fixed minor issues with progress display

### Changed
- date format should now be proeprly localized
- improved auto check for update feature


## [0.9a+] - 2018-12-07
### Added
- Added Russian translation thx @zetcamp

## [0.9a] - 2018-12-06
### Added
- Added Japanese translation thx @Rukoto 
- Added Polish translation thx @vitos
- added select all checkbox

### Fixed
- Fixed auto update crash issue
- date formating in last searche for rupdate log
- fixed date and size sorting issue in columns

### Changed
- now ctrl+f sets cursot to the searhc box
- improved sorting, now sort order can be reversed by clicking agina on the column


## [0.8g beta] - 2018-11-1
### Added
- Added french translation thanks to Leo

### Changed
- now the WU setting is always available, and it not ato set when chagrin AU blocking options.


## [0.8] - 2018-10-23
### Fixed
- issue when uninstalling updates

## [0.8c beta] - 2018-10-21
### Added
- messge box promping for a reboot when changing update facilitator settings
- tooltips to list view for long texts

### Changed
- some buttons are now disabled when no updates are checked

### Fixed
- issue with supprot url's nor manualy generated mased on the kb number


## [0.8b beta] - 2018-10-20
### Added
- command line parameter for scripted operation, disabling configuration options -provisioned
- added search filter ctrl+f
- addec ctrl+c to copy infos about selected updates
- added option to blacklist updates by KB using the updates ini, also collor them or pre select them

Example:
[KB4023307]
BlackList=1
Remove=0
Color=#ffcccc

[KB4343909]
Select=1
Color=#ccffcc

### Changed
- updates are now cached in updates.ini inside teh downloads directory, updates.ini in the working directorty is used for persistent update informations

### Fixed
- fixed typos in transaltion thx to Carlos Detweiller and PointZero


## [0.8a beta] - 2018-10-19
### Added
- translation support

### Fixed
- crash bug in uninstall routile
- size and date columns ware out of order
- fixed some GPO related crash issues


## [0.7] - 2018-10-05
### Added
- option to disable update facilitation services
- ability to "manually" install updates

### Changed
- automatic update GPO handling, now much more user friendly
- reworked error handling to allow limited non admin operation
- reworked status codes for better ui expirience
- when download fails but the file was already downloaded in the previuse session the old file is used
- reworked UAC bypass handling

### Fixed
- windows 10 version detection
- issue when started rom a read only directory, fallback to ...\{UserProfile}\Downloads\WuMgr\
- crash bug when firewall blocks downloads
- issue client not properl abborting operations on cancesss


## [0.6b] - 2018-09-30
### Fixed
- issues only one instance restriction
- issues with list view separation


## [0.6] - 2018-09-30
### Added
- checkbox to hide the WU settings page instead of automatic operation
- when access elevation fails the tool now asks for admin rights
- added tool entry to setup/remove windows defender update task

### Changed
- ObjectListView.dll is not longer required instead a simple self contained control is used
- replaced the app icon with a nicer one

### Fixed
- issue when UAC bypass failed due to restriction to only one instance
- then starting a tool from the menu it sets working directory to the tool's directory
- fixed issues with -onclose now no console window is shown and better "" parsing is implemented


## [0.5] - 2018-09-16
### Added
- wumgr.ini is restricted to be writeble only by administrators
- added better download system, now server date is checked and files get downloaded only if there are newer ont he server
- automatic check for updates
- added support url label
- added customizable tools menu tin better integrate 3rd aprty tools, accessible from tray and the window system menu.
- added update cache such to remembet the last state between application restarts

### Changed
- UAC bypass implementation to prevent possible privilege escalation
- Cleanuped the code base
- auto start option is now called run in background, when closing the window ehen in that mode the application sontinues to run in tray

### Fixed
- fixed size display for kb sized patches
- auto update issue introduced in 0.4
- update list not updating when updates were installed/uninstalled/etc
- two instances cant longer be started at once

## [0.4] - 2018-09-08
### Added
- option to register and unregister microsoft update
- added commandline option -offline [download|no_download|download_new]
- added commandline option -online [serviceID]
- added GPO to block connections to M$ update servers on pro/home SKU's based on the "Windows Restricted Traffic Limited Functionality Baseline"
- added check to switch between "manual" download/instalation (that is done by WuMgr without using windows update facilities) and the usage of wuauserv
- added propepr icons
- automatically hiding the windows update page when update is disabled or access to M$ servers restricted
- added about dialog
- added configuration ini file

### Changed
- improved applog
- improved agent events
- fixed category and state display for history
- unifyed catalog cab and update download
- improved custom update downloader

## [0.3] - 2018-09-02
### Added
- System tray Icon
- Auto Start
- UAC bypass for administrator users
- added warning if running without window supdate service enabled
- added -console command line option to show a debug console 
- added /? command line option to show all available command line options
- added direct update download, i.e. not using the update service
- added propepr slitter for the log
- added settings saving to registry

### Fixed
- multiple errors with offlien update search
- issue with slow history loading

## [0.2] - 2018-08-26
### Added
- Add command line options compatible with wumt (wumgr -update -onclose [command])
- Add option to auto download the *.cab file for semi-offline update
- Finish the GPO groupe

## [0.1] - 2018-08-16
### Added
- Initial release