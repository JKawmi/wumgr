using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace wumgr
{
    class UpdateInstaller
    {
        List<MsUpdate> mUpdates = null;
        private MultiValueDictionary<string, string> mAllFiles = null;
        private int mCurrentTask = 0;
        private Thread mThread = null;
        private Dispatcher mDispatcher;
        private bool Canceled = false;
        private bool RebootRequired = false;
        private int ErrorCount = 0;
        private List<MsUpdate> mSucceededUpdates = new List<MsUpdate>();
        private bool DoInstall = true;

        public UpdateInstaller()
        {
            mDispatcher = Dispatcher.CurrentDispatcher;
        }

        private void Reset()
        {
            ErrorCount = 0;
            mSucceededUpdates = new List<MsUpdate>();
            RebootRequired = false;
            Canceled = false;
            mCurrentTask = 0;
        }

        public bool Install(List<MsUpdate> Updates, MultiValueDictionary<string, string> AllFiles)
        {
            Reset();
            mUpdates = Updates;
            mAllFiles = AllFiles;
            DoInstall = true;

            NextUpdate();
            return true;
        }

        public bool UnInstall(List<MsUpdate> Updates)
        {
            Reset();
            mUpdates = Updates;
            DoInstall = false;

            NextUpdate();
            return true;
        }

        public bool IsBusy()
        {
            return mUpdates != null;
        }

        public void CancelOperations()
        {
            Canceled = true;
        }

        private void NextUpdate()
        {
            if (!Canceled && mUpdates.Count > mCurrentTask)
            {
                int Percent = 0; // Note: there does not seem to be an easy way to get this value
                Progress?.Invoke(this, new WuAgent.ProgressArgs(mUpdates.Count, mUpdates.Count == 0 ? 0 : (100 * mCurrentTask + Percent) / mUpdates.Count, mCurrentTask + 1, Percent, mUpdates[mCurrentTask].Title));

                if (DoInstall)
                {
                    List<string> Files = mAllFiles.GetValues(mUpdates[mCurrentTask].KB);

                    mThread = new Thread(new ParameterizedThreadStart(RunInstall));
                    mThread.Start(Files);
                }
                else
                {
                    string KB = mUpdates[mCurrentTask].KB;

                    mThread = new Thread(new ParameterizedThreadStart(RunUnInstall));
                    mThread.Start(KB);
                }
                return;
            }

            FinishedEventArgs args = new FinishedEventArgs(ErrorCount, RebootRequired);
            //args.AllFiles = mAllFiles;
            args.Updates = mUpdates;
            args.SucceededUpdates = mSucceededUpdates;
            mAllFiles = null;
            mUpdates = null;
            Finished?.Invoke(this, args);
        }

        private void OnFinished(bool success, bool reboot)
        {
            if (success)
                mSucceededUpdates.Add(mUpdates[mCurrentTask]);
            else
                ErrorCount++;
            if (reboot)
                RebootRequired = true;

            mThread.Join();
            mThread = null;

            mCurrentTask++;
            NextUpdate();
        }

        public void RunInstall(object parameters)
        {
            List<string> Files = (List<string>)parameters;

            bool ok = true;
            bool reboot = false;

            // nothing was downloaded for this update (e.g. it has no download URLs), so it can not have been installed
            if (Files == null || Files.Count == 0)
            {
                AppLog.Line("Error: No downloaded files to install");
                ok = false;
            }

            foreach (string CurFile in Files ?? new List<string>())
            {
                if (Canceled)
                    break;

                string File = CurFile;

                AppLog.Line("Installing: {0}", File);

                try
                {
                    string ext = Path.GetExtension(File);

                    if (ext.Equals(".zip", StringComparison.CurrentCultureIgnoreCase))
                    {
                        string path = Path.GetDirectoryName(File) + @"\files";// + Path.GetFileNameWithoutExtension(File);

                        if (!Directory.Exists(path)) // is it already unpacked?
                            ZipFile.ExtractToDirectory(File, path);

                        string supportedExtensions = "*.msu,*.msi,*.cab,*.exe";
                        var foundFiles = Directory.GetFiles(path, "*.*", SearchOption.AllDirectories).Where(s => supportedExtensions.Contains(Path.GetExtension(s).ToLower()));
                        if (foundFiles.Count() == 0)
                            throw new System.IO.FileNotFoundException("Expected file not found in zip");

                        File = foundFiles.First();
                        ext = Path.GetExtension(File);
                    }

                    if (Canceled)
                        break;

                    // the file runs with administrator rights and may have come over plain http,
                    // so it has to be signed by Microsoft, whatever its link claimed
                    string signError;
                    if (!Signature.IsMicrosoftSigned(File, out signError))
                    {
                        if (MiscFunc.parseInt(Program.IniReadValue("Options", "AllowUnsigned", "0")) == 0)
                            throw new System.Security.SecurityException("Not installed, " + signError + ": " + File);
                        AppLog.Line("Warning: {0}, installing anyway because AllowUnsigned is set: {1}", signError, File);
                    }

                    int exitCode = 0;

                    if (ext.Equals(".exe", StringComparison.CurrentCultureIgnoreCase))
                        exitCode = InstallExe(File);
                    else if (ext.Equals(".msi", StringComparison.CurrentCultureIgnoreCase))
                        exitCode = InstallMsi(File);
                    else if (ext.Equals(".msu", StringComparison.CurrentCultureIgnoreCase))
                        exitCode = InstallMsu(File);
                    else if (ext.Equals(".cab", StringComparison.CurrentCultureIgnoreCase))
                        exitCode = InstallCab(File);
                    else
                        throw new System.IO.FileFormatException("Unknown Update format: " + ext);

                    if (exitCode == 3010 || exitCode == 3010)
                        reboot = true; // reboot requires
                    else if (exitCode == 1641)
                    {
                        AppLog.Line("Error, reboot got initiated: {0}", File);
                        reboot = true; // reboot in initiated, WTF !!!!
                        ok = false;
                    }
                    else if (exitCode != 1 && exitCode != 0)
                        ok = false; // some error
                }
                catch (Exception e)
                {
                    ok = false;
                    AppLog.Line("Error installing update: {0}", e.Message);
                }
            }

            mDispatcher.BeginInvoke(new Action(() => {
                OnFinished(ok, reboot);
            }));
        }

        private int InstallExe(string fileName)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = fileName;

            // ToDo: load from file
            string name = Path.GetFileNameWithoutExtension(fileName);
            if(name.IndexOf("ndp", StringComparison.CurrentCultureIgnoreCase) == 0 || 
               name.IndexOf("OFV", StringComparison.CurrentCultureIgnoreCase) == 0 ||
               name.IndexOf("2553065", StringComparison.CurrentCultureIgnoreCase) == 0)
                startInfo.Arguments = "/q /norestart";
            // System Center Endpoint Protection client updates reject /z
            else if (name.IndexOf("scepinstall", StringComparison.CurrentCultureIgnoreCase) == 0)
                startInfo.Arguments = "/s /q";
            else
                startInfo.Arguments = "/q /z";

            return ExecTask(startInfo);
        }

        private int InstallMsi(string fileName)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = @"%SystemRoot%\System32\msiexec.exe";
            startInfo.Arguments = "/i \"" + fileName  + "\" /qn /norestart";

            return ExecTask(startInfo);
        }

        private int InstallMsu(string fileName)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = @"%SystemRoot%\System32\wusa.exe";
            startInfo.Arguments = "\"" + fileName + "\" /quiet /norestart";

            return ExecTask(startInfo);
        }

        // true or false when DISM can read the package, null when it is not a Windows package (e.g. an Office update)
        private bool? CheckCab(string fileName)
        {
            try
            {
                Process proc = new Process();
                proc.StartInfo.FileName = Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\Dism.exe");
                proc.StartInfo.Arguments = "/Online /Get-PackageInfo /PackagePath:\"" + fileName + "\" /English";
                proc.StartInfo.RedirectStandardOutput = true;
                proc.StartInfo.UseShellExecute = false;
                proc.StartInfo.CreateNoWindow = true;
                proc.Start();
                // read before waiting, a full output pipe would block DISM
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                foreach (string text in output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
                {
                    string[] line = text.Split(':');
                    if (line.Length != 2)
                        continue;
                    
                    if(!line[0].Trim().Equals("Applicable", StringComparison.CurrentCultureIgnoreCase))
                        continue;

                    return line[1].Trim().Equals("Yes", StringComparison.CurrentCultureIgnoreCase);
                }
            }
            catch (Exception e)
            {
                AppLog.Line("Dism error: {0}", e.Message);
            }
            return null;
        }

        private int InstallCab(string fileName)
        {
            bool? applicable = CheckCab(fileName);
            if (Canceled)
                return 0;
            if (applicable == null)
                return InstallCabPatches(fileName);
            if (applicable == false)
            {
                AppLog.Line("Update is not applicable to this system: {0}", fileName);
                return 0;
            }

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = @"%SystemRoot%\System32\Dism.exe";
            startInfo.Arguments = "/Online /Quiet /NoRestart /Add-Package /PackagePath:\"" + fileName + "\" /IgnoreCheck";

            return ExecTask(startInfo);
        }

        // a cab that is not a Windows package, e.g. an Office update: unpack it and apply the Windows Installer patches (.msp) inside
        private int InstallCabPatches(string fileName)
        {
            string path = Path.Combine(Path.GetDirectoryName(fileName), Path.GetFileNameWithoutExtension(fileName));
            Directory.CreateDirectory(path);

            ProcessStartInfo expand = new ProcessStartInfo();
            expand.FileName = @"%SystemRoot%\System32\expand.exe";
            expand.Arguments = "\"" + fileName + "\" -F:* \"" + path + "\"";
            ExecTask(expand);

            string[] patches = Directory.GetFiles(path, "*.msp", SearchOption.AllDirectories);
            if (patches.Length == 0)
            {
                AppLog.Line("Error: not a Windows package and no Windows Installer patch found in: {0}", fileName);
                return -1;
            }

            int result = 0;
            foreach (string patch in patches)
            {
                if (Canceled)
                    break;

                AppLog.Line("Installing patch: {0}", patch);
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = @"%SystemRoot%\System32\msiexec.exe";
                startInfo.Arguments = "/p \"" + patch + "\" /qn /norestart";

                int exitCode = ExecTask(startInfo);
                if (exitCode == 3010)
                    result = 3010; // reboot required
                else if (exitCode == 1642)
                    AppLog.Line("Patch is not applicable, the product it updates is not installed: {0}", patch);
                else if (exitCode != 0)
                {
                    AppLog.Line("Error, msiexec exit code: {0}", exitCode);
                    return exitCode;
                }
            }
            return result;
        }

        private int ExecTask(ProcessStartInfo startInfo, bool silent = true)
        {
            startInfo.FileName = Environment.ExpandEnvironmentVariables(startInfo.FileName);

            if (silent)
            {
                startInfo.RedirectStandardOutput = true;
                startInfo.RedirectStandardError = true;
                startInfo.UseShellExecute = false;
                startInfo.CreateNoWindow = true;
            }

            Process proc = new Process();
            proc.StartInfo = startInfo;
            proc.EnableRaisingEvents = true;
            proc.Start();
            if (silent)
            {
                // the output has to be read, a program writing more than the pipe buffer holds would block forever
                proc.OutputDataReceived += (s, e) => { };
                proc.ErrorDataReceived += (s, e) => { };
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
            }
            proc.WaitForExit();

            return proc.ExitCode;
        }

        public void RunUnInstall(object parameters)
        {
            string KB = (string)parameters;

            AppLog.Line("Uninstalling: {0}", KB);

            bool ok = true;
            bool reboot = false;

            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = @"%SystemRoot%\System32\wusa.exe";
                startInfo.Arguments = "/uninstall /kb:" + KB.Substring(2) + " /norestart"; // /quiet 

                int exitCode = ExecTask(startInfo);

                if (exitCode == 3010 || exitCode == 3010 || exitCode == 1641)
                {
                    reboot = true;
                }
                else if (exitCode != 1 && exitCode != 0)
                {
                    AppLog.Line("Error, exit coded: {0}", exitCode);
                    ok = false; // some error
                }
            }
            catch (Exception e)
            {
                ok = false;
                Console.WriteLine("Error removing update: {0}", e.Message);
            }
            
            mDispatcher.BeginInvoke(new Action(() => {
                OnFinished(ok, reboot);
            }));
        }

        public class FinishedEventArgs : EventArgs
        {
            public FinishedEventArgs(int ErrorCount, bool Reboot)
            {
                this.ErrorCount = ErrorCount;
                this.Reboot = Reboot;
            }
            public List<MsUpdate> Updates;
            // updates whose (un)installation succeeded; failed and canceled ones are not in it
            public List<MsUpdate> SucceededUpdates = new List<MsUpdate>();
            public int ErrorCount = 0;
            public bool Reboot = false;
            //public MultiValueDictionary<string, string> AllFiles;
            public bool Success { get { return ErrorCount == 0; } }
        }
        public event EventHandler<FinishedEventArgs> Finished;

        public event EventHandler<WuAgent.ProgressArgs> Progress;
    }
}
