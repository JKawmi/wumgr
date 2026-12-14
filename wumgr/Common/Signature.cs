using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

// Authenticode check for files that get installed with administrator rights. Update downloads often
// come over plain http, so a file must not be trusted because of where it came from.
static class Signature
{
    // true when the file carries a valid Authenticode signature of Microsoft Corporation
    public static bool IsMicrosoftSigned(string path, out string error)
    {
        int result = VerifyTrust(path);
        if (result != 0)
        {
            error = DescribeError(result);
            return false;
        }

        try
        {
            // obsolete for loading certificates in general, but the only way to read the Authenticode signer of a file
#pragma warning disable SYSLIB0057
            X509Certificate2 cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            // the organization of the signing certificate, the chain to a trusted root was checked above
            if (!Regex.IsMatch(cert.Subject, @"(^|,\s*)O=Microsoft Corporation(\s*,|$)"))
            {
                error = "signed by " + cert.GetNameInfo(X509NameType.SimpleName, false) + ", not by Microsoft";
                return false;
            }
        }
        catch (Exception err)
        {
            error = "the signature can not be read: " + err.Message;
            return false;
        }

        error = null;
        return true;
    }

    private static string DescribeError(int result)
    {
        switch ((uint)result)
        {
            case 0x800B0100: return "the file is not signed";
            case 0x800B0109: return "the signature does not lead to a trusted root certificate";
            case 0x800B010C: return "the signing certificate was revoked";
            case 0x80096010: return "the file was changed after it was signed";
            case 0x800B0101: return "the signing certificate has expired";
            case 0x800B0004: return "the file is not trusted";
            default: return string.Format("the signature is not valid (0x{0:X8})", result);
        }
    }

    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint WTD_UI_NONE = 2;
    private const uint WTD_REVOKE_NONE = 0;
    private const uint WTD_CHOICE_FILE = 1;
    private const uint WTD_STATEACTION_VERIFY = 1;
    private const uint WTD_STATEACTION_CLOSE = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

    private static int VerifyTrust(string path)
    {
        WINTRUST_FILE_INFO file = new WINTRUST_FILE_INFO();
        file.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO));
        file.pcwszFilePath = path;

        IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
        try
        {
            Marshal.StructureToPtr(file, pFile, false);

            WINTRUST_DATA data = new WINTRUST_DATA();
            data.cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA));
            data.dwUIChoice = WTD_UI_NONE;
            // no online revocation check, it can hang without network and the chain is still verified
            data.fdwRevocationChecks = WTD_REVOKE_NONE;
            data.dwUnionChoice = WTD_CHOICE_FILE;
            data.pFile = pFile;
            data.dwStateAction = WTD_STATEACTION_VERIFY;

            int result = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);

            data.dwStateAction = WTD_STATEACTION_CLOSE;
            WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);
            return result;
        }
        finally
        {
            Marshal.DestroyStructure(pFile, typeof(WINTRUST_FILE_INFO));
            Marshal.FreeHGlobal(pFile);
        }
    }
}
