using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TaskScheduler;
using System.Collections.Specialized;
using System.Collections.Concurrent;
using System.Security;
using System.Security.Permissions;
using System.Security.AccessControl;

namespace wumgr
{
    static class Program
    {
        public static string[] args = null;
        public static bool mConsole = false;
        public static string mVersion = "0.0";
        public static string mName = "Update Manager for Windows";
        public const string mHomeUrl = "https://github.com/JKawmi/wumgr";
        private static string nTaskName = "WuMgrNoUAC";
        public static string appPath = "";
        public static string wrkPath = "";
        public static WuAgent Agent = null;
        public static PipeIPC ipc = null;

        private static string GetINIPath() { return wrkPath + @"\wumgr.ini"; }
        public static string GetToolsPath() { return appPath + @"\Tools"; }
        

        /// <summary>
        /// Der Haupteinstiegspunkt für die Anwendung.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            UseDpiSetting();

            Program.args = args;

            mConsole = WinConsole.Initialize(TestArg("-console"));

            if (TestArg("-help") || TestArg("/?"))
            {
                ShowHelp();
                return;
            }

            if (TestArg("-dbg_wait"))
                MessageBox.Show("Waiting for debugger. (press ok when attached)");

            Console.WriteLine("Starting...");

            appPath = Path.GetDirectoryName(Application.ExecutablePath);
            System.Reflection.Assembly assembly = System.Reflection.Assembly.GetExecutingAssembly();
            FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
            mVersion = fvi.FileMajorPart + "." + fvi.FileMinorPart;
            if (fvi.FileBuildPart != 0)
                mVersion += (char)('a' + (fvi.FileBuildPart - 1));

            wrkPath = appPath;

            Translate.Load(IniReadValue("Options", "Lang", ""));

            AppLog Log = new AppLog();
            AppLog.Line("{0}, Version v{1}", mName, mVersion);
            AppLog.Line("This Tool is Open Source under the GNU General Public License, Version 3\r\n");

            ipc = new PipeIPC("wumgr_pipe");

            var client = ipc.Connect(100);
            if (client != null)
            {
                AppLog.Line("Application is already running.");
                client.Send("show");
                string ret = client.Read(1000);
                if(!ret.Equals("ok", StringComparison.CurrentCultureIgnoreCase))
                    MessageBox.Show(Translate.fmt("msg_running"));
                return;
            }

            if (!MiscFunc.IsAdministrator() && !MiscFunc.IsDebugging())
            {
                Console.WriteLine("Trying to get admin privileges...");

                if (SkipUacRun())
                {
                    Application.Exit();
                    return;
                }

                if (!MiscFunc.IsRunningAsUwp())
                {
                    Console.WriteLine("Trying to start with 'runas'...");
                    // Restart program and run as admin
                    var exeName = Process.GetCurrentProcess().MainModule.FileName;
                    string arguments = "\"" + string.Join("\" \"", args) + "\"";
                    ProcessStartInfo startInfo = new ProcessStartInfo(exeName, arguments);
                    startInfo.UseShellExecute = true;
                    startInfo.Verb = "runas";
                    try
                    {
                        Process.Start(startInfo);
                        Application.Exit();
                        return;
                    }
                    catch
                    {
                        //MessageBox.Show(Translate.fmt("msg_admin_req", mName), mName);
                        AppLog.Line("Administrator privileges are required in order to install updates.");
                    }
                }
            }

            if (MiscFunc.IsAdministrator())
                RemoveUnsafeSkipUac();

            if (!FileOps.TestWrite(GetINIPath()))
            {
                Console.WriteLine("Can't write to default working directory.");

                string downloadFolder = KnownFolders.GetPath(KnownFolder.Downloads);
                if (downloadFolder == null)
                    downloadFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Downloads";

                wrkPath = downloadFolder + @"\WuMgr";
                try
                {
                    if (!Directory.Exists(wrkPath))
                        Directory.CreateDirectory(wrkPath);
                }
                catch
                {
                    MessageBox.Show(Translate.fmt("msg_ro_wrk_dir", wrkPath), mName);
                }
            }

            /*switch(FileOps.TestFileAdminSec(mINIPath))
            {
                case 0:
                    AppLog.Line("Warning wumgr.ini was writable by non administrative users, it was renamed to wumgr.ini.old and replaced with a empty one.\r\n");
                    if (!FileOps.MoveFile(mINIPath, mINIPath + ".old", true))
                        return;
                    goto case 2;
                case 2: // file missing, create
                    FileOps.SetFileAdminSec(mINIPath);
                    break;
                case 1: // every thign's fine ini file is only writable by admins
                    break;
            }*/

            AppLog.Line("Working Directory: {0}", wrkPath);

            Agent = new WuAgent();

            ExecOnStart();

            Agent.Init();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new WuMgr());

            Agent.UnInit();

            ExecOnClose();
        }

        static private void ExecOnStart()
        {
            string ToolsINI = GetToolsPath() +@"\Tools.ini";

            if (int.Parse(IniReadValue("OnStart", "EnableWuAuServ", "0", ToolsINI)) != 0)
                Agent.EnableWuAuServ(true);

            string OnStart = IniReadValue("OnStart", "Exec", "", ToolsINI);
            if (OnStart.Length > 0)
                DoExec(PrepExec(OnStart, MiscFunc.parseInt(IniReadValue("OnStart", "Silent", "1", ToolsINI)) != 0), true);
        }

        static private void ExecOnClose()
        {
            string ToolsINI = GetToolsPath() + @"\Tools.ini";

            string OnClose = IniReadValue("OnClose", "Exec", "", ToolsINI);
            if (OnClose.Length > 0)
                DoExec(PrepExec(OnClose, MiscFunc.parseInt(IniReadValue("OnClose", "Silent", "1", ToolsINI)) != 0), true);

            if (int.Parse(IniReadValue("OnClose", "DisableWuAuServ", "0", ToolsINI)) != 0)
                Agent.EnableWuAuServ(false);

            // Note: With the UAC bypass the onclose parameter can be used for a local privilege escalation exploit
            if (!TestArg("-NoUAC"))
            {
                for (int i = 0; i < Program.args.Length; i++)
                {
                    if (Program.args[i].Equals("-onclose", StringComparison.CurrentCultureIgnoreCase))
                        DoExec(PrepExec(Program.args[++i], true));
                }
            }
        }

        static public ProcessStartInfo PrepExec(string command, bool silent = true)
        {
            // -onclose """cm d.exe"" /c ping 10.70.0.1" -test
            int pos = -1;
            if (command.Length > 0 && command.Substring(0, 1) == "\"")
            {
                command = command.Remove(0, 1).Trim();
                pos = command.IndexOf("\"");
            }
            else
                pos = command.IndexOf(" ");

            string exec;
            string arguments = "";
            if (pos != -1)
            {
                exec = command.Substring(0, pos);
                arguments = command.Substring(pos + 1).Trim();
            }
            else
                exec = command;

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = exec;
            startInfo.Arguments = arguments;
            if (silent)
            {
                startInfo.RedirectStandardOutput = true;
                startInfo.RedirectStandardError = true;
                startInfo.UseShellExecute = false;
                startInfo.CreateNoWindow = true;
            }
            return startInfo;
        }

        static public bool DoExec(ProcessStartInfo startInfo, bool wait = false)
        {
            try
            {
                Process proc = new Process();
                proc.StartInfo = startInfo;
                proc.EnableRaisingEvents = true;
                proc.Start();
                if (wait)
                    proc.WaitForExit();
            }
            catch
            {
                return false;
            }
            return true;

        }

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern bool WritePrivateProfileString(string section, string key, string val, string filePath);
        public static void IniWriteValue(string Section, string Key, string Value, string INIPath = null)
        {
            WritePrivateProfileString(Section, Key, Value, INIPath != null ? INIPath : GetINIPath());
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        private static extern int GetPrivateProfileString(string section, string key, string def, [In, Out] char[] retVal, int size, string filePath);
        public static string IniReadValue(string Section, string Key, string Default = "", string INIPath = null)
        {
            char[] chars = new char[8193];
            int size = GetPrivateProfileString(Section, Key, Default, chars, 8193, INIPath != null ? INIPath : GetINIPath());
            return new String(chars, 0, size);
        }

        public static string[] IniEnumSections(string INIPath = null)
        {
            char[] chars = new char[8193];
            int size = GetPrivateProfileString(null, null, null, chars, 8193, INIPath != null ? INIPath : GetINIPath());
            return new String(chars, 0, size).Split('\0');
        }

        public static bool TestArg(string name)
        {
            for (int i = 0; i < Program.args.Length; i++)
            {
                if (Program.args[i].Equals(name, StringComparison.CurrentCultureIgnoreCase))
                    return true;
            }
            return false;
        }

        public static string GetArg(string name)
        {
            for (int i = 0; i < Program.args.Length; i++)
            {
                if (Program.args[i].Equals(name, StringComparison.CurrentCultureIgnoreCase))
                {
                    string temp = Program.args[i + 1];
                    if (temp.Length > 0 && temp[0] != '-')
                        return temp;
                    return "";
                }
            }
            return null;
        }

        public static void AutoStart(bool enable)
        {
            var subKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (enable)
            {
                string value = "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\"" + " -tray";
                subKey.SetValue("wumgr", value);
            }
            else
                subKey.DeleteValue("wumgr", false);
        }

        public static bool IsAutoStart()
        { 
            var subKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false);
            return (subKey != null && subKey.GetValue("wumgr") != null);
        }

        // a program in one of these folders can only be replaced by an administrator
        static public bool IsProtectedPath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;
            string full;
            try { full = Path.GetFullPath(path); } catch { return false; }
            foreach (string root in new string[] {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetEnvironmentVariable("ProgramW6432") })
            {
                if (!string.IsNullOrEmpty(root) && full.StartsWith(root.TrimEnd('\\') + @"\", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // the task starts wumgr with administrator rights without asking, so wumgr must be somewhere only administrators can change it;
        // otherwise any program running as the user could replace wumgr.exe, or its Tools, and get administrator rights silently
        static public bool CanSkipUac()
        {
            return MiscFunc.IsRunningAsUwp() || IsProtectedPath(System.Reflection.Assembly.GetExecutingAssembly().Location);
        }

        // removes a no-UAC task of an older version that starts wumgr from an unprotected folder
        static public void RemoveUnsafeSkipUac()
        {
            try
            {
                TaskScheduler.TaskScheduler service = new TaskScheduler.TaskScheduler();
                service.Connect();
                ITaskFolder folder = service.GetFolder(@"\"); // root
                IRegisteredTask task = folder.GetTask(nTaskName);
                string path = ((IExecAction)task.Definition.Actions[1]).Path;
                if (IsProtectedPath(path) || (MiscFunc.IsRunningAsUwp() && path.Equals(System.Reflection.Assembly.GetExecutingAssembly().Location, StringComparison.OrdinalIgnoreCase)))
                    return;
                folder.DeleteTask(nTaskName, 0);
                AppLog.Line("Removed the 'Always run as Administrator' task: it started {0}, a folder where any program can replace it. Install WuMgr in Program Files to use this option.", path);
            }
            catch { } // no task
        }

        // WinForms reads its DPI setting only from wumgr.exe.config, so a lone wumgr.exe would be blurry on scaled
        // screens. It takes the setting from this field when it is set before the first window is created.
        // .NET Framework 4.8 gets no new versions, so the field stays; without it WuMgr just runs as before.
        static void UseDpiSetting()
        {
            try
            {
                FieldInfo field = typeof(Form).Assembly.GetType("System.Windows.Forms.DpiHelper").GetField("dpiAwarenessValue", BindingFlags.NonPublic | BindingFlags.Static);
                if (string.IsNullOrEmpty((string)field.GetValue(null)))
                    field.SetValue(null, "PerMonitorV2"); // the value wumgr.exe.config had
            }
            catch { }
        }

        static public bool IsSkipUacRun()
        {
            try
            {
                TaskScheduler.TaskScheduler service = new TaskScheduler.TaskScheduler();
                service.Connect();
                ITaskFolder folder = service.GetFolder(@"\"); // root
                IRegisteredTask task = folder.GetTask(nTaskName);
                return task != null;
            }
            catch {}
            return false;
        }

        static public bool SkipUacEnable(bool is_enable)
        {
            try
            {
                TaskScheduler.TaskScheduler service = new TaskScheduler.TaskScheduler();
                service.Connect();
                ITaskFolder folder = service.GetFolder(@"\"); // root
                if (is_enable)
                {
                    if (!CanSkipUac())
                    {
                        AppLog.Line("Not enabling 'Always run as Administrator': WuMgr has to be in Program Files for that.");
                        return false;
                    }

                    string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;

                    ITaskDefinition task = service.NewTask(0);
                    task.RegistrationInfo.Author = "WuMgr";
                    task.Principal.RunLevel = _TASK_RUNLEVEL.TASK_RUNLEVEL_HIGHEST;

                    task.Settings.AllowHardTerminate = false;
                    task.Settings.StartWhenAvailable = false;
                    task.Settings.DisallowStartIfOnBatteries = false;
                    task.Settings.StopIfGoingOnBatteries = false;
                    task.Settings.MultipleInstances = _TASK_INSTANCES_POLICY.TASK_INSTANCES_PARALLEL;
                    task.Settings.ExecutionTimeLimit = "PT0S";

                    IExecAction action = (IExecAction)task.Actions.Create(_TASK_ACTION_TYPE.TASK_ACTION_EXEC);
                    action.Path = exePath;
                    action.WorkingDirectory = appPath;
                    action.Arguments = "-NoUAC $(Arg0)";

                    IRegisteredTask registered_task = folder.RegisterTaskDefinition(nTaskName, task, (int)_TASK_CREATION.TASK_CREATE_OR_UPDATE, null, null, _TASK_LOGON_TYPE.TASK_LOGON_INTERACTIVE_TOKEN);

                    if(registered_task == null)
                        return false;

                    // Note: if we run as UWP we need to adjust the file permissions for this workaround to work
                    if (MiscFunc.IsRunningAsUwp())
                    {
                        if (!FileOps.TakeOwn(exePath))
                            return false;

                        FileSecurity ac = File.GetAccessControl(exePath);
                        ac.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(FileOps.SID_Worls), FileSystemRights.ReadAndExecute, AccessControlType.Allow));
                        File.SetAccessControl(exePath, ac);
                    }
                }
                else
                    folder.DeleteTask(nTaskName, 0);
            }
            catch (Exception err)
            {
                AppLog.Line("Enable SkipUAC Error {0}", err.ToString());
                return false;
            }
            return true;
        }

        static public bool SkipUacRun()
        {
            bool silent = true;
            try
            {
                TaskScheduler.TaskScheduler service = new TaskScheduler.TaskScheduler();
                service.Connect();
                ITaskFolder folder = service.GetFolder(@"\"); // root
                IRegisteredTask task = folder.GetTask(nTaskName);

                silent = false;
                AppLog.Line("Trying to SkipUAC ...");

                IExecAction action = (IExecAction)task.Definition.Actions[1];
                if (action.Path.Equals(System.Reflection.Assembly.GetExecutingAssembly().Location, StringComparison.CurrentCultureIgnoreCase))
                {
                    string arguments = "\"" + string.Join("\" \"", args) + "\"";

                    IRunningTask running_Task = task.RunEx(arguments, (int)_TASK_RUN_FLAGS.TASK_RUN_NO_FLAGS, 0, null);

                    for (int i = 0; i < 5; i++)
                    {
                        Thread.Sleep(250);
                        running_Task.Refresh();
                        _TASK_STATE state = running_Task.State;
                        if (state == _TASK_STATE.TASK_STATE_RUNNING || state == _TASK_STATE.TASK_STATE_READY || state == _TASK_STATE.TASK_STATE_DISABLED)
                        {
                            if (state == _TASK_STATE.TASK_STATE_RUNNING || state == _TASK_STATE.TASK_STATE_READY)
                                return true;
                            break;
                        }
                    }
                }
            }
            catch (Exception err)
            {
                if(!silent)
                    AppLog.Line("SkipUAC Error {0}", err.ToString());
            }
            return false;
        }

        private static void ShowHelp()
        {
            string Message = "Available command line options\r\n";
            string[] Help = {"-tray\t\tStart in Tray",
                                    "-onclose [cmd]\tExecute commands when closing",
                                    "-update\t\tSearch for updates on start",
                                    "-console\t\tshow console (for debugging)",
                                    "-help\t\tShow this help message" };
            if (!mConsole)
                MessageBox.Show(Message + string.Join("\r\n", Help));
            else
            {
                Console.WriteLine(Message);
                for (int j = 0; j < Help.Length; j++)
                    Console.WriteLine(" " + Help[j]);
            }
        }
    }
}
