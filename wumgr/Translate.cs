using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace wumgr
{
    static public class Translate
    {
        static SortedDictionary<string, string> mStrings = new SortedDictionary<string, string>();

        static public void Load(string lang = "")
        {
            bool autoLang = lang == "";
            if (lang == "")
            {
                // the user's display language, InstalledUICulture is the language Windows was installed with
                CultureInfo ci = CultureInfo.CurrentUICulture;

                /*Console.WriteLine("Default Language Info:");
                Console.WriteLine("* Name: {0}", ci.Name);
                Console.WriteLine("* Display Name: {0}", ci.DisplayName);
                Console.WriteLine("* English Name: {0}", ci.EnglishName);
                Console.WriteLine("* 2-letter ISO Name: {0}", ci.TwoLetterISOLanguageName);
                Console.WriteLine("* 3-letter ISO Name: {0}", ci.ThreeLetterISOLanguageName);
                Console.WriteLine("* 3-letter Win32 API Name: {0}", ci.ThreeLetterWindowsLanguageName);*/

                lang = ci.TwoLetterISOLanguageName;
            }
            

            mStrings.Add("msg_running", "Application is already running.");
            mStrings.Add("msg_admin_req", "The {0} requires Administrator privileges in order to install updates");
            mStrings.Add("msg_ro_wrk_dir", "Can't write to working directory: {0}");
            mStrings.Add("cap_chk_upd", "Please Check For Updates");
            mStrings.Add("msg_chk_upd", "{0} couldn't check for updates for {1} days, please check for updates manually and resolve possible issues");
            mStrings.Add("cap_new_upd", "New Updates found");
            mStrings.Add("msg_new_upd", "{0} has found {1} new updates, please review the updates and install them");
            mStrings.Add("lbl_fnd_upd", "Windows Update ({0})");
            mStrings.Add("lbl_inst_upd", "Installed Updates ({0})");
            mStrings.Add("lbl_block_upd", "Hidden Updates ({0})");
            mStrings.Add("lbl_old_upd", "Update History ({0})");
            mStrings.Add("msg_tool_err", "Failed to start tool");
            mStrings.Add("msg_admin_dl", "Administrator privileges are required in order to download updates using windows update services. Use 'Manual' download instead.");
            mStrings.Add("msg_admin_inst", "Administrator privileges are required in order to install updates.");
            mStrings.Add("msg_admin_rem", "Administrator privileges are required in order to remove updates.");
            mStrings.Add("msg_dl_done", "Updates downloaded to {0}, ready to be installed by the user.");
            mStrings.Add("msg_dl_err", "Updates downloaded to {0}, some updates failed to download.");
            mStrings.Add("msg_inst_done", "Updates successfully installed, however, a reboot is required.");
            mStrings.Add("msg_inst_err", "Installation of some Updates has failed, also a reboot is required.");
            mStrings.Add("err_admin", "Required privileges are not available");
            mStrings.Add("err_busy", "Another operation is already in progress");
            mStrings.Add("err_dl", "Download failed");
            mStrings.Add("err_inst", "Installation failed");
            mStrings.Add("err_no_sel", "No selected updates or no updates eligible for the operation");
            mStrings.Add("err_int", "Internal error");
            mStrings.Add("err_file", "Required file(s) could not be found");
            mStrings.Add("msg_err", "{0} failed: {1}.");
            mStrings.Add("msg_cancel", "Do you really want to cancel the current operation?");
            mStrings.Add("msg_wuau", "Windows Update Service is not available, try to start it?");
            mStrings.Add("menu_tools", "&Tools");
            mStrings.Add("menu_about", "&About");
            mStrings.Add("menu_exit", "E&xit");
            mStrings.Add("stat_not_start", "Not Started");
            mStrings.Add("stat_in_prog", "In Progress");
            mStrings.Add("stat_success", "Succeeded");
            mStrings.Add("stat_success_2", "Succeeded with Errors");
            mStrings.Add("stat_failed", "Failed");
            mStrings.Add("stat_abbort", "Aborted");
            mStrings.Add("stat_beta", "Beta");
            mStrings.Add("stat_install", "Installed");
            mStrings.Add("stat_rem", "Removable");
            mStrings.Add("stat_block", "Hidden");
            mStrings.Add("stat_dl", "Downloaded");
            mStrings.Add("stat_pending", "Pending");
            mStrings.Add("stat_sel", "(!)");
            mStrings.Add("stat_mand", "Mandatory");
            mStrings.Add("stat_excl", "Exclusive");
            mStrings.Add("stat_reboot", "Needs Reboot");
            mStrings.Add("menu_wuau", "Windows Update Service");
            mStrings.Add("menu_refresh", "&Refresh");
            mStrings.Add("op_check", "Checking for Updates");
            mStrings.Add("op_prep", "Preparing Check");
            mStrings.Add("op_dl", "Downloading Updates");
            mStrings.Add("op_inst", "Installing Updates");
            mStrings.Add("op_rem", "Removing Updates");
            mStrings.Add("op_cancel", "Cancelling Operation");
            mStrings.Add("op_unk", "Unknown Operation");
            mStrings.Add("msg_gpo", "Your version of Windows does not respect the standard GPO's, to keep automatic Windows updates blocked, update facilitation services must be disabled.");
            mStrings.Add("col_title", "Title");
            mStrings.Add("col_cat", "Category");
            mStrings.Add("col_kb", "KB Article");
            mStrings.Add("col_app_id", "Application ID");
            mStrings.Add("col_date", "Date");
            mStrings.Add("col_site", "Size");
            mStrings.Add("col_stat", "State");
            mStrings.Add("lbl_search", "Search filter:");
            mStrings.Add("tip_search", "Search");
            mStrings.Add("tip_inst", "Install");
            mStrings.Add("tip_dl", "Download");
            mStrings.Add("tip_hide", "Hide");
            mStrings.Add("tip_lnk", "Get Links");
            mStrings.Add("tip_rem", "Uninstall");
            mStrings.Add("tip_cancel", "Cancel");
            mStrings.Add("lbl_opt", "Search");
            mStrings.Add("lbl_au", "Auto Update");
            mStrings.Add("lbl_off", "Offline Mode");
            mStrings.Add("lbl_dl", "Download wsusscn2.cab");
            mStrings.Add("lbl_man", "'Manual' Download/Install");
            mStrings.Add("lbl_old", "Include superseded");
            mStrings.Add("lbl_ms", "Register Microsoft Update");
            mStrings.Add("lbl_start", "Startup");
            mStrings.Add("lbl_auto", "Run in background");
            mStrings.Add("lbl_ac_no", "No auto search for updates");
            mStrings.Add("lbl_ac_day", "Search for updates every day");
            mStrings.Add("lbl_ac_week", "Search for updates once a week");
            mStrings.Add("lbl_ac_month", "Search for updates every month");
            mStrings.Add("lbl_uac", "Always run as Administrator");
            mStrings.Add("lbl_block_ms", "Block Access to WU Servers");
            mStrings.Add("lbl_au_off", "Disable Automatic Update");
            mStrings.Add("lbl_au_dissable", "Disable Update Facilitators");
            mStrings.Add("lbl_au_notify", "Notification Only");
            mStrings.Add("lbl_au_dl", "Download Only");
            mStrings.Add("lbl_au_time", "Scheduled & Installation");
            mStrings.Add("lbl_au_def", "Automatic Update (default)");
            mStrings.Add("lbl_hide", "Hide WU Settings Page");
            mStrings.Add("lbl_store", "Disable Store Auto Update");
            mStrings.Add("lbl_drv", "Include Drivers");
            mStrings.Add("msg_disable_au", "For the new configuration to fully take effect a reboot is required.");
            mStrings.Add("lbl_all", "Select All");
            mStrings.Add("lbl_defer_tab", "Defer");
            mStrings.Add("lbl_defer", "Defer new updates by:");
            mStrings.Add("lbl_defer_off", "Don't defer");
            mStrings.Add("lbl_defer_days", "{0} days");
            mStrings.Add("lbl_defer_defs", "Don't defer definitions");
            mStrings.Add("lbl_defer_info", "Updates released more recently are listed greyed out as deferred. Select All skips them and there is no notification for them, so problems with new updates can show up first. Check one to install it anyway.");
            mStrings.Add("tip_defer", "How long after its release an update is held back");
            mStrings.Add("tip_defer_defs", "Definition updates, like those for Microsoft Defender, are never deferred");
            mStrings.Add("stat_deferred", "Deferred until {0}");
            mStrings.Add("msg_no_uac_folder", "\"{0}\" only works when WuMgr is installed in Program Files, for example in C:\\Program Files\\WuMgr.\r\n\r\nIt starts WuMgr with administrator rights without the usual Windows prompt. In any other folder, a harmful program could replace wumgr.exe and would then get those rights without anyone being asked.");
            mStrings.Add("menu_settings", "&Settings...");
            mStrings.Add("btn_settings", "Settings");
            mStrings.Add("lbl_settings", "Settings");
            mStrings.Add("lbl_general", "General");
            mStrings.Add("lbl_lang", "Language:");
            mStrings.Add("lbl_lang_auto", "Automatic: {0}");
            mStrings.Add("lbl_lang_restart", "A new language is used the next time WuMgr starts.");
            mStrings.Add("lbl_close", "Close");
            mStrings.Add("menu_new_ver", "Notify about new versions");
            mStrings.Add("msg_new_ver", "{0} version {1} is available");
            mStrings.Add("msg_ver_current", "Version {0} is the latest version");
            mStrings.Add("lbl_new_ver", "New version {0} available");
            mStrings.Add("msg_dl_refused", "Download failed: the server refused the download link (HTTP {0}). Links to drivers and some other updates expire. Download this update without 'Manual' download, or search again later.");
            mStrings.Add("lbl_dl_cache", "Downloaded updates: {0}");
            mStrings.Add("lbl_dl_cache_parts", "Windows {0}, WuMgr {1}");
            mStrings.Add("btn_clean", "Clean up");
            mStrings.Add("lbl_clean_running", "Cleaning up...");
            mStrings.Add("msg_clean_ask", "Delete the downloaded update files? Windows downloads what it still needs again. The Windows Update service is stopped for a moment. The saved update list and the offline catalog (wsusscn2.cab) are kept.");
            mStrings.Add("msg_clean_busy", "Wait until the search, download or install is finished.");
            mStrings.Add("msg_clean_done", "Downloaded updates cleaned up, {0} freed");
            mStrings.Add("msg_clean_in_use", "{0} files are in use and were left");
            mStrings.Add("msg_clean_admin", "Only WuMgr's own download folder was cleaned up: Windows' download folder needs administrator rights");
            mStrings.Add("lbl_reset_hist", "Update history: {0} entries");
            mStrings.Add("btn_reset_hist", "Reset");
            mStrings.Add("lbl_reset_running", "Resetting...");
            mStrings.Add("msg_reset_ask", "Reset Windows Update's database? This deletes the update history, in WuMgr and in Windows' settings. Hidden updates are shown again, and the next search takes longer while Windows builds the database again. Installed updates stay installed. The Windows Update service is stopped for a moment.");
            mStrings.Add("msg_reset_done", "Update history reset; the next search builds Windows Update's database again");
            mStrings.Add("msg_reset_admin", "Resetting the update history needs administrator rights");
            mStrings.Add("lbl_prog_of", "{0} of {1}");
            mStrings.Add("lbl_prog_speed", "{0}/s");
            mStrings.Add("lbl_prog_left", "about {0} left");
            mStrings.Add("lbl_time_s", "{0} s");
            mStrings.Add("lbl_time_min", "{0} min");
            mStrings.Add("lbl_time_h", "{0} h {1} min");
            mStrings.Add("lbl_rp", "Create a restore point before installing");
            mStrings.Add("tip_rp", "Creates a System Restore point before updates are installed, to go back to if an update causes problems. Takes up to a minute; System Restore must be turned on.");
            mStrings.Add("lbl_rp_running", "Creating a restore point...");
            mStrings.Add("lbl_rp_desc", "WuMgr: before installing updates");
            mStrings.Add("msg_rp_done", "Restore point created");
            mStrings.Add("msg_rp_failed", "No restore point was created: {0}");
            mStrings.Add("msg_rp_ask", "No restore point could be created: {0}. Install the updates anyway?");
            mStrings.Add("msg_rp_off", "System Restore is turned off");
            mStrings.Add("msg_rp_na", "System Restore is not available on this Windows");
            mStrings.Add("lbl_export_csv", "Export to CSV...");
            mStrings.Add("lbl_csv_files", "CSV files");
            mStrings.Add("msg_export_done", "{0} updates exported to {1}");
            mStrings.Add("msg_export_failed", "Export failed: {0}");
            mStrings.Add("lbl_details", "Update details");
            mStrings.Add("lbl_details_menu", "Details");
            mStrings.Add("lbl_more_info", "More information from Microsoft");
            mStrings.Add("lbl_copy", "Copy");
            mStrings.Add("lbl_copy_all", "Copy Log");
            mStrings.Add("lbl_group", "Group Updates");
            mStrings.Add("lbl_dark", "Dark Mode");
            mStrings.Add("tip_dark", "Follows the Windows setting until it is changed here");
            mStrings.Add("tip_wu", "Updates found by the last search");
            mStrings.Add("tip_installed", "Updates installed on this computer");
            mStrings.Add("tip_hidden", "Updates hidden from the Windows Update list");
            mStrings.Add("tip_history", "History of installed and failed updates");
            mStrings.Add("tip_all", "Check or uncheck every update in the list");
            mStrings.Add("tip_group", "Group the list by category");
            mStrings.Add("tip_filter", "Show only the updates that contain this text");
            mStrings.Add("tip_filter_off", "Close the search filter");
            mStrings.Add("tip_source", "Update service used for the search");
            mStrings.Add("tip_off", "Search with the offline catalog wsusscn2.cab instead of an online update service");
            mStrings.Add("tip_cab", "Download the current wsusscn2.cab before each offline search");
            mStrings.Add("tip_man", "Download and install with WuMgr itself instead of the Windows Update service");
            mStrings.Add("tip_old", "Also list updates that have been replaced by newer ones");
            mStrings.Add("tip_ms", "Register the Microsoft Update service, which also covers other Microsoft products");
            mStrings.Add("tip_ac", "How often WuMgr searches for updates while it runs in the background");
            mStrings.Add("tip_uac", "Start WuMgr through a scheduled task, without the UAC prompt");
            mStrings.Add("tip_block_ms", "Policy that points Windows Update to an empty server address, so Windows can not reach the update servers");
            mStrings.Add("tip_au_off", "Policy: Windows does not search for or install updates on its own");
            mStrings.Add("tip_au_notify", "Policy: Windows asks before it downloads and installs updates");
            mStrings.Add("tip_au_dl", "Policy: Windows downloads updates on its own and asks before it installs them");
            mStrings.Add("tip_au_time", "Policy: Windows downloads updates on its own and installs them at the day and time below");
            mStrings.Add("tip_au_def", "No policy, Windows updates itself automatically");
            mStrings.Add("tip_sh_day", "Day of the scheduled installation");
            mStrings.Add("tip_sh_time", "Time of the scheduled installation");
            mStrings.Add("tip_au_dissable", "Disable the Update Orchestrator and Windows Update Medic services, needs a reboot");
            mStrings.Add("tip_hide_wu", "Hide the Windows Update page in the Settings app");
            mStrings.Add("tip_store", "Policy that stops the Microsoft Store from updating apps on its own");
            mStrings.Add("tip_drv", "Checked: driver updates included, unchecked: excluded, filled: no policy set");
            mStrings.Add("lbl_patreon", "Support WuMgr on Patreon");
            mStrings.Add("lbl_github", "Visit WuMgr on GitHub");

            // the translations are built into wumgr.exe; a Translation.ini next to it, e.g. one being worked on,
            // is used on top of them, text by text
            IniFile builtIn = IniFile.Load(typeof(Translate).Assembly.GetManifestResourceStream("wumgr.Translation.ini"));
            IniFile local = IniFile.Load(Program.appPath + @"\Translation.ini");
            mLanguages = builtIn.Sections.Concat(local.Sections).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

            // without a language set in wumgr.ini, prefer a regional section like pt-BR or zh-CN over the plain language
            if (autoLang)
            {
                string regional = CultureInfo.CurrentUICulture.Name;
                if (mLanguages.Any(s => s.Equals(regional, StringComparison.OrdinalIgnoreCase)))
                    lang = regional;
            }

            if (lang != "en")
            {
                foreach (string key in mStrings.Keys.ToList())
                {
                    string str = local.Get(lang, key, "");
                    if (str.Length == 0)
                        str = builtIn.Get(lang, key, "");
                    if (str.Length == 0)
                        continue;

                    mStrings[key] = str;
                }
            }
        }

        static string[] mLanguages = new string[0];

        // the language codes there are translations for
        static public string[] Languages { get { return mLanguages; } }

        static public string fmt(string id, params object[] args)
        {
            try
            {
                string str;
                if (!mStrings.TryGetValue(id, out str))
                    return id; // a text missing from the list above
                return string.Format(str, args);
            }
            catch
            {
                return "err on " + id;
            }
        }
    }
}
