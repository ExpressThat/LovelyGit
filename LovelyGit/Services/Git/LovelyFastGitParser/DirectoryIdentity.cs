using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ExpressThat.LovelyGit.Services.Git.LovelyFastGitParser;

// Identify directories instead of HEAD, the index, or refs. Those files are
// routinely replaced even for an unchanged checkout. No live handles are retained.
internal readonly record struct DirectoryIdentity(char Kind, ulong First, ulong Second, ulong Third)
{
    internal const int Width = 49;

    internal const int CheckoutWidth = 3 * DirectoryIdentity.Width;

    internal static int CaptureCheckout(GitRepositoryPaths paths, Span<char> buffer)
    {
        if (DirectoryIdentity.Read(paths.WorkTreeDirectory) is not { } root ||
            DirectoryIdentity.Read(paths.WorktreeGitDirectory) is not { } admin) return 0;
        root.Write(buffer);
        admin.Write(buffer[DirectoryIdentity.Width..]);
        if (paths.GitDirectory == paths.WorktreeGitDirectory) return 2 * DirectoryIdentity.Width;
        if (DirectoryIdentity.Read(paths.GitDirectory) is not { } common) return 0;
        common.Write(buffer[(2 * DirectoryIdentity.Width)..]);
        return CheckoutWidth;
    }

    internal void Write(Span<char> destination)
    {
        if (!destination.TryWrite($"{Kind}{First:X16}{Second:X16}{Third:X16}", out var written) || written != Width)
            throw new InvalidOperationException("Could not encode directory identity.");
    }

    public static DirectoryIdentity? Read(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            const uint backupSemantics = 0x02000000;
            const uint openExisting = 3;
            const int fileIdInfo = 18;
            using var handle = CreateFileW(path, 0, FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero, openExisting, backupSemantics, IntPtr.Zero);
            if (handle.IsInvalid) return null;
            if (GetFileInformationByHandleEx(handle, fileIdInfo, out var id, 24)
                && (id.Low | id.High) != 0)
                return new('w', id.Volume, id.High, id.Low);

            // FileIdInfo is unavailable on some removable and remote filesystems.
            if (GetFileInformationByHandle(handle, out var legacy) && (legacy.Low | legacy.High) != 0)
                return new('v', legacy.Volume, legacy.High, legacy.Low);
        }
        else if (OperatingSystem.IsLinux())
        {
            const int currentDirectory = -100;
            const uint inode = 0x100;
            const uint birth = 0x800;
            try
            {
                if (Statx(currentDirectory, path, 0, inode | birth, out var info) != 0 ||
                    (info.Mask & inode) == 0) return null;
                // Device numbers can change across boots. Prefer birth time where available.
                return (info.Mask & birth) != 0
                    ? new('l', info.Inode, (ulong)info.BirthSeconds, info.BirthNanoseconds)
                    : new('d', info.Inode, info.DeviceMajor, info.DeviceMinor);
            }
            catch (EntryPointNotFoundException)
            {
                return null;
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            DarwinStat info;
            var result = RuntimeInformation.ProcessArchitecture == Architecture.X64
                ? StatInode64(path, out info) : Stat(path, out info);
            if (result == 0) return new('m', info.Inode, (ulong)info.BirthSeconds, (ulong)info.BirthNanoseconds);
        }

        return null;
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct FileId
    {
        [FieldOffset(0)] public ulong Volume;
        [FieldOffset(8)] public ulong Low;
        [FieldOffset(16)] public ulong High;
    }

    [StructLayout(LayoutKind.Explicit, Size = 52)]
    private struct HandleInfo
    {
        [FieldOffset(28)] public uint Volume;
        [FieldOffset(44)] public uint High;
        [FieldOffset(48)] public uint Low;
    }

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct LinuxStat
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(32)] public ulong Inode;
        [FieldOffset(80)] public long BirthSeconds;
        [FieldOffset(88)] public uint BirthNanoseconds;
        [FieldOffset(136)] public uint DeviceMajor;
        [FieldOffset(140)] public uint DeviceMinor;
    }

    // Both supported macOS architectures use the 64-bit inode layout.
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct DarwinStat
    {
        [FieldOffset(8)] public ulong Inode;
        [FieldOffset(80)] public long BirthSeconds;
        [FieldOffset(88)] public long BirthNanoseconds;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(
        string path, uint access, FileShare share, IntPtr securityAttributes,
        uint creationDisposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(
        SafeFileHandle handle, int informationClass, out FileId id, uint size);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out HandleInfo info);

    [DllImport("libc", EntryPoint = "statx")]
    private static extern int Statx(int dirfd, string path, int flags, uint mask, out LinuxStat info);

    [DllImport("libSystem.dylib", EntryPoint = "stat$INODE64")]
    private static extern int StatInode64(string path, out DarwinStat info);

    [DllImport("libSystem.dylib", EntryPoint = "stat")]
    private static extern int Stat(string path, out DarwinStat info);
}
