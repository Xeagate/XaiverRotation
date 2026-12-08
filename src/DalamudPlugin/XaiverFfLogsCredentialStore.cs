using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Xaiver.Dalamud;

/// <summary>Dedicated per-Windows-user generic credential, not plugin configuration or diagnostics.</summary>
internal static class XaiverFfLogsCredentialStore
{
    private const string Target = "XaiverRotation/FFLogs/PublicAPI";
    private const uint Generic = 1, LocalMachine = 2;
    private const int NotFound = 1168, MaxBlob = 2560;
    internal static (string Id, string Secret)? Read(string target = Target)
    {
        if (!OperatingSystem.IsWindows()) return null;
        if (!CredRead(target, Generic, 0, out var ptr))
        {
            var error = Marshal.GetLastWin32Error();
            if (error == NotFound) return null;
            throw new Win32Exception(error);
        }
        try
        {
            var credential = Marshal.PtrToStructure<Credential>(ptr);
            if (credential.CredentialBlobSize is 0 or > MaxBlob || credential.CredentialBlob == IntPtr.Zero)
                throw new FormatException("本機 FF Logs 金鑰格式無效，請重新設定。");
            var bytes = new byte[credential.CredentialBlobSize];
            try
            {
                Marshal.Copy(credential.CredentialBlob, bytes, 0, bytes.Length);
                var id = credential.UserName ?? "";
                var secret = Encoding.UTF8.GetString(bytes);
                return (id, secret);
            }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
        finally { CredFree(ptr); }
    }

    internal static void Write(string id, string secret, string target = Target)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("需要 Windows 認證管理員。");
        var bytes = Encoding.UTF8.GetBytes(secret);
        if (bytes.Length is 0 or > MaxBlob || string.IsNullOrWhiteSpace(id) || id.Length > 512)
        {
            CryptographicOperations.ZeroMemory(bytes);
            throw new FormatException("Client ID 或 Secret 長度不正確。");
        }
        var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var credential = new Credential
            {
                Type = Generic, TargetName = target, UserName = id, Persist = LocalMachine,
                CredentialBlobSize = (uint)bytes.Length, CredentialBlob = pin.AddrOfPinnedObject()
            };
            if (!CredWrite(ref credential, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { CryptographicOperations.ZeroMemory(bytes); pin.Free(); }
    }

    // Explicitly requested by the user from the modal only.
    internal static void Forget(string target = Target)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        if (!CredDelete(target, Generic, 0))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != NotFound) throw new Win32Exception(error);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags, Type;
        [MarshalAs(UnmanagedType.LPWStr)] public string? TargetName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist, AttributeCount;
        public IntPtr Attributes;
        [MarshalAs(UnmanagedType.LPWStr)] public string? TargetAlias;
        [MarshalAs(UnmanagedType.LPWStr)] public string? UserName;
    }

    [DllImport("advapi32.dll", EntryPoint="CredReadW", CharSet=CharSet.Unicode, SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);
    [DllImport("advapi32.dll", EntryPoint="CredWriteW", CharSet=CharSet.Unicode, SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWrite(ref Credential credential, uint flags);
    [DllImport("advapi32.dll", EntryPoint="CredDeleteW", CharSet=CharSet.Unicode, SetLastError=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDelete(string target, uint type, uint flags);
    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr buffer);
}
