using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace ExpressThat.LovelyGit.Services.Git.Cli;

[SupportedOSPlatform("windows")]
internal static class WindowsStagingCleanup
{
    private const uint DeleteAccess = 0x00010000;
    private const uint OpenExisting = 3;
    private const uint OpenReparsePoint = 0x00200000;
    private const int FileDispositionInfoEx = 21;
    private const uint Delete = 0x01;
    private const uint PosixSemantics = 0x02;
    private const uint IgnoreReadOnly = 0x10;

    // A local Git clone can hard-link objects from the source. Clearing the
    // read-only attribute through either link would modify the source too.
    internal static void TryUnlinkReadOnlyFiles(string staging)
    {
        try
        {
            if ((File.GetAttributes(staging) & FileAttributes.ReparsePoint) != 0)
            {
                return;
            }
            var options = new EnumerationOptions
            {
                AttributesToSkip = FileAttributes.ReparsePoint,
                RecurseSubdirectories = true,
            };
            foreach (var file in new DirectoryInfo(staging).EnumerateFiles("*", options))
            {
                if ((file.Attributes & FileAttributes.ReadOnly) != 0)
                {
                    TryUnlink(file.FullName);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // The next directory deletion reports persistent failures.
        }
    }

    private static void TryUnlink(string path)
    {
        using var handle = CreateFileW(
            path, DeleteAccess, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero,
            OpenExisting, OpenReparsePoint, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            return;
        }

        // Unsupported filesystems and locked files fall back to the bounded
        // cleanup retries. Never change shared attributes to force deletion.
        uint disposition = Delete | PosixSemantics | IgnoreReadOnly;
        _ = SetFileInformationByHandle(handle, FileDispositionInfoEx, ref disposition, sizeof(uint));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(
        string path, uint access, FileShare share, IntPtr securityAttributes,
        uint creationDisposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(
        SafeFileHandle handle, int informationClass, ref uint information, uint bufferSize);
}
