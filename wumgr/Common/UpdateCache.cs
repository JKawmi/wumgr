using System;
using System.Collections.Generic;
using System.IO;
using System.ServiceProcess;

// the folders downloaded updates are kept in and emptying them, and resetting Windows Update's database;
// run off the window thread, it can take a while
public static class UpdateCache
{
    // Windows' own download cache; the Windows Update and BITS services keep files in it open
    public static string WindowsPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"SoftwareDistribution\Download"); } }

    // in WuMgr's own folder the saved update list and the offline catalog stay
    static readonly string[] Keep = { "updates.ini", "wsusscn2.cab" };

    static readonly string[] Services = { "wuauserv", "bits" };

    public class Sizes
    {
        public long Windows;
        public long WuMgr;
        public long Total { get { return Windows + WuMgr; } }
    }

    public class Result
    {
        public long Freed;
        public int InUse; // files that could not be deleted, mostly because they were open
        public string Error;
    }

    public static Sizes Measure(string wumgrPath)
    {
        return new Sizes { Windows = FolderSize(WindowsPath, false), WuMgr = FolderSize(wumgrPath, true) };
    }

    // empties WuMgr's download folder, and Windows' too when windows is set (needs administrator rights)
    public static Result Clean(string wumgrPath, bool windows)
    {
        Result result = new Result();
        long before = FolderSize(wumgrPath, true) + (windows ? FolderSize(WindowsPath, false) : 0);

        if (windows && Directory.Exists(WindowsPath))
            WithServicesStopped(result, r => DeleteContents(WindowsPath, false, r));

        // after Windows' folder: the retries there count the files in use anew
        DeleteContents(wumgrPath, true, result);

        long after = FolderSize(wumgrPath, true) + (windows ? FolderSize(WindowsPath, false) : 0);
        result.Freed = Math.Max(0, before - after);
        return result;
    }

    // Windows Update's database: the update history, hidden updates, registered update services
    public static string DataStorePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"SoftwareDistribution\DataStore"); } }
    static string ReportingLogPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"SoftwareDistribution\ReportingEvents.log"); } }

    // deletes Windows Update's database, which it builds again on the next search; needs administrator rights
    public static Result ResetHistory()
    {
        Result result = new Result();
        WithServicesStopped(result, r =>
        {
            DeleteContents(DataStorePath, false, r);
            if (File.Exists(ReportingLogPath))
            {
                try { File.Delete(ReportingLogPath); }
                catch { r.InUse++; }
            }
        });
        return result;
    }

    // runs work with the Windows Update and BITS services stopped, and starts again the ones that were running;
    // Windows can start the update service again by itself meanwhile, so when files were still in use
    // the services are stopped once more and the work repeated, up to 3 times
    static void WithServicesStopped(Result result, Action<Result> work)
    {
        HashSet<string> wasRunning = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            for (int attempt = 1; attempt <= 3; attempt++)
            {
                foreach (string name in Services)
                {
                    using (ServiceController svc = new ServiceController(name))
                    {
                        if (svc.Status == ServiceControllerStatus.Stopped)
                            continue;
                        if (attempt == 1)
                            wasRunning.Add(name);
                        if (svc.Status != ServiceControllerStatus.StopPending)
                            svc.Stop();
                        svc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
                    }
                }
                result.InUse = 0;
                work(result);
                if (result.InUse == 0)
                    break;
            }
        }
        catch (Exception err)
        {
            result.Error = err.Message;
        }
        finally
        {
            // only what was running before is started again, a service turned off stays off
            foreach (string name in wasRunning)
            {
                try
                {
                    using (ServiceController svc = new ServiceController(name))
                    {
                        if (svc.Status == ServiceControllerStatus.Stopped)
                            svc.Start();
                    }
                }
                catch (Exception err) { result.Error = string.Format("{0} could not be started again: {1}", name, err.Message); }
            }
        }
    }

    static bool IsKept(string path, bool top, bool wumgr)
    {
        if (!wumgr || !top)
            return false;
        string name = Path.GetFileName(path);
        return Array.Exists(Keep, k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    static long FolderSize(string path, bool wumgr)
    {
        long size = 0;
        if (!Directory.Exists(path))
            return 0;
        try
        {
            foreach (string file in Directory.EnumerateFiles(path))
            {
                if (IsKept(file, true, wumgr))
                    continue;
                try { size += new FileInfo(file).Length; } catch { }
            }
            foreach (string dir in Directory.EnumerateDirectories(path))
            {
                // links are not followed, their target is not part of the cache
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                    continue;
                size += FolderSize(dir, false);
            }
        }
        catch { } // a folder that can not be read counts as empty
        return size;
    }

    static void DeleteContents(string path, bool wumgr, Result result)
    {
        if (!Directory.Exists(path))
            return;
        foreach (string file in Directory.EnumerateFiles(path))
        {
            if (IsKept(file, true, wumgr))
                continue;
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch { result.InUse++; }
        }
        foreach (string dir in Directory.EnumerateDirectories(path))
        {
            try
            {
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                {
                    Directory.Delete(dir); // removes the link only
                    continue;
                }
                DeleteContents(dir, false, result);
                Directory.Delete(dir);
            }
            catch { } // still holds a file in use, counted above
        }
    }
}
