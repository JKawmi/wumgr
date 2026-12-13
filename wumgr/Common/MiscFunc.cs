using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;


internal struct LASTINPUTINFO
{
    public uint cbSize;
    public uint dwTime;
}

class MiscFunc
{
    [DllImport("User32.dll")]
    private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

    [DllImport("Kernel32.dll")]
    private static extern uint GetLastError();

    public static uint GetIdleTime() // in seconds
    {
        LASTINPUTINFO lastInPut = new LASTINPUTINFO();
        lastInPut.cbSize = (uint)Marshal.SizeOf(lastInPut);
        if (!GetLastInputInfo(ref lastInPut))
        {
            throw new Exception(GetLastError().ToString());
        }
        return ((uint)Environment.TickCount - lastInPut.dwTime)/1000;
    }

    // dates are stored culture independent so they read back correctly whatever the language or regional settings
    public static string storeDate(DateTime date)
    {
        return date.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
    }

    // reads dates written by storeDate, and the culture dependent ones written by older versions
    public static DateTime? parseDate(string str)
    {
        if (string.IsNullOrEmpty(str))
            return null;
        DateTime date;
        if (DateTime.TryParseExact(str, "o", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out date))
            return date;
        // older versions wrote update dates with the UI culture and the last check time with the current culture
        if (DateTime.TryParse(str, System.Globalization.CultureInfo.CurrentUICulture, System.Globalization.DateTimeStyles.None, out date))
            return date;
        if (DateTime.TryParse(str, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.None, out date))
            return date;
        return null;
    }

    // short date in the user's regional format
    public static string showDate(DateTime date)
    {
        return date.ToString("d", System.Globalization.CultureInfo.CurrentCulture);
    }

    public static int parseInt(string str, int def = 0)
    {
        try
        {
            return int.Parse(str);
        }
        catch
        {
            return def;
        }
    }

    static public Color? parseColor(string input)
    {
        ColorConverter c = new ColorConverter();
        if (Regex.IsMatch(input, "^(#[0-9A-Fa-f]{3})$|^(#[0-9A-Fa-f]{6})$"))
            return (Color)c.ConvertFromString(input);
        
        ColorConverter.StandardValuesCollection svc = (ColorConverter.StandardValuesCollection)c.GetStandardValues();
        foreach (Color o in svc){
            if (o.Name.Equals(input, StringComparison.OrdinalIgnoreCase))
                return (Color)c.ConvertFromString(input);
        }
        return null;
    }

    /*public static String fmt(string str, params object[] args)
    {
        return string.Format(str, args);
    }*/

    public static bool IsAdministrator()
    {
        WindowsIdentity identity = WindowsIdentity.GetCurrent();
        WindowsPrincipal principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
    static extern bool CheckRemoteDebuggerPresent(IntPtr hProcess, ref bool isDebuggerPresent);

    static public bool IsDebugging()
    {
        bool isDebuggerPresent = false;
        CheckRemoteDebuggerPresent(Process.GetCurrentProcess().Handle, ref isDebuggerPresent);
        return isDebuggerPresent;
    }


    const long APPMODEL_ERROR_NO_PACKAGE = 15700L;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder packageFullName);

    static public bool IsRunningAsUwp()
    {
        if (IsWindows7OrLower)
        {
            return false;
        }
        else
        {
            int length = 0;
            StringBuilder sb = new StringBuilder(0);
            int result = GetCurrentPackageFullName(ref length, sb);

            sb = new StringBuilder(length);
            result = GetCurrentPackageFullName(ref length, sb);

            return result != APPMODEL_ERROR_NO_PACKAGE;
        }
    }

    static public bool IsWindows7OrLower
    {
        get
        {
            int versionMajor = Environment.OSVersion.Version.Major;
            int versionMinor = Environment.OSVersion.Version.Minor;
            double version = versionMajor + (double)versionMinor / 10;
            return version <= 6.1;
        }
    }
}
