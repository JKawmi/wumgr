using System;
using wumgr;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// creates a System Restore point, through Windows' own function; needs administrator rights and can take a minute
public static class SystemRestore
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
    struct RESTOREPOINTINFO
    {
        public int dwEventType;
        public int dwRestorePtType;
        public long llSequenceNumber;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szDescription;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct STATEMGRSTATUS
    {
        public int nStatus;
        public long llSequenceNumber;
    }

    [DllImport("srclient.dll", CharSet = CharSet.Unicode)]
    static extern bool SRSetRestorePointW(ref RESTOREPOINTINFO info, out STATEMGRSTATUS status);

    const int BEGIN_SYSTEM_CHANGE = 100;
    const int END_SYSTEM_CHANGE = 101;
    const int APPLICATION_INSTALL = 0;

    public const int ERROR_SERVICE_DISABLED = 1058; // System Restore is turned off
    public const int NotAvailable = -1; // no System Restore on this Windows, e.g. some Server editions

    const string Key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    const string Frequency = "SystemRestorePointCreationFrequency";

    // returns 0 when the restore point was created, otherwise the Windows error code or NotAvailable
    public static int Create(string description)
    {
        // Windows creates at most one restore point a day and skips further requests without an error,
        // unless this value is 0; it is set only for this call, and only when it is not set already
        bool setFrequency = false;
        try
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(Key, true))
            {
                if (key != null && key.GetValue(Frequency) == null)
                {
                    key.SetValue(Frequency, 0, RegistryValueKind.DWord);
                    setFrequency = true;
                }
            }
        }
        catch { } // without it a restore point may still be created, if there was none today

        try
        {
            RESTOREPOINTINFO info = new RESTOREPOINTINFO { dwEventType = BEGIN_SYSTEM_CHANGE, dwRestorePtType = APPLICATION_INSTALL, szDescription = description };
            STATEMGRSTATUS status;
            if (!SRSetRestorePointW(ref info, out status))
                return status.nStatus != 0 ? status.nStatus : Marshal.GetLastWin32Error();

            // the point is taken at the beginning; the end marks it as complete
            info = new RESTOREPOINTINFO { dwEventType = END_SYSTEM_CHANGE, dwRestorePtType = APPLICATION_INSTALL, llSequenceNumber = status.llSequenceNumber, szDescription = "" };
            SRSetRestorePointW(ref info, out status);
            return 0;
        }
        catch (DllNotFoundException)
        {
            return NotAvailable;
        }
        catch (EntryPointNotFoundException)
        {
            return NotAvailable;
        }
        finally
        {
            if (setFrequency)
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(Key, true))
                        key?.DeleteValue(Frequency, false);
                }
                catch { }
            }
        }
    }

    public static string ErrorText(int code)
    {
        if (code == ERROR_SERVICE_DISABLED)
            return Translate.fmt("msg_rp_off");
        if (code == NotAvailable)
            return Translate.fmt("msg_rp_na");
        return new Win32Exception(code).Message + " (" + code + ")";
    }
}
