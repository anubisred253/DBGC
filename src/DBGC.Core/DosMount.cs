using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace DBGC.Core;

/// <summary>A private DOS drive containing just the requested path to one game.</summary>
public sealed class DosMount : IDisposable
{
    private readonly Stack<string> directories = new();
    private DosMount() { }

    public static string? Normalize(string? input)
    {
        if (input == null) return null;
        if (input.Any(char.IsControl)) throw new InvalidDataException("DOS 游戏目录不能含控制字符。");
        var path = input.Trim().Replace('\\', '/');
        if (path.StartsWith("C:/", StringComparison.OrdinalIgnoreCase)) path = path[3..];
        path = path.TrimEnd('/');
        if (path.Length == 0) return null;
        if (path.Length > 63 || path.Split('/').Any(part =>
            !Regex.IsMatch(part, @"\A[A-Za-z0-9_~-]{1,8}(\.[A-Za-z0-9_~-]{1,3})?\z") ||
            Regex.IsMatch(part, @"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
            throw new InvalidDataException(@"DOS 游戏目录请使用英文 8.3 短名，如 DRA4 或 KOEI\SEA2，最长 63 个字符。");
        return path.ToUpperInvariant();
    }

    public static DosMount? Prepare(LaunchPlan plan)
    {
        if (plan.DosDirectory == null) return null;
        var drive = new DosMount();
        try
        {
            var folder = plan.WorkingDirectory;
            var relative = Path.GetRelativePath(plan.Root, folder);
            if (!Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new IOException("缓存目录不能位于游戏目录内。");
            if (Path.Exists(folder)) throw new IOException("临时目录已存在，请重新启动游戏。");
            foreach (var name in plan.DosDirectory.Split('/'))
            {
                Directory.CreateDirectory(folder);
                drive.directories.Push(folder);
                folder = Path.Combine(folder, name);
            }
            if (OperatingSystem.IsWindows()) CreateJunction(folder, plan.Root);
            else Directory.CreateSymbolicLink(folder, plan.Root);
            drive.directories.Push(folder);
            return drive;
        }
        catch (Exception ex)
        {
            drive.Dispose();
            throw new IOException($"不能创建 DOS 游戏目录。请检查缓存目录权限和文件系统，或清空此设置。{ex.Message}", ex);
        }
    }

    public void Dispose()
    {
        // Never recurse through a link. Keep any new files written outside the game.
        while (directories.TryPop(out var folder))
        {
            try { Directory.Delete(folder, recursive: false); }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { break; }
            catch (UnauthorizedAccessException) { break; }
        }
    }

    // A local junction works on Windows without Developer Mode or elevation.
    private static void CreateJunction(string link, string target)
    {
        if (target.StartsWith(@"\\", StringComparison.Ordinal))
            throw new IOException("Windows 目录联接需要本地磁盘上的游戏。");
        var substitute = Encoding.Unicode.GetBytes(@"\??\" + target);
        var display = Encoding.Unicode.GetBytes(target);
        // REPARSE_DATA_BUFFER with two NUL-terminated UTF-16 paths.
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write(0xA0000003u); // IO_REPARSE_TAG_MOUNT_POINT
        writer.Write(checked((ushort)(12 + substitute.Length + display.Length)));
        writer.Write((ushort)0);
        writer.Write((ushort)0);
        writer.Write((ushort)substitute.Length);
        writer.Write((ushort)(substitute.Length + 2));
        writer.Write((ushort)display.Length);
        writer.Write(substitute);
        writer.Write((ushort)0);
        writer.Write(display);
        writer.Write((ushort)0);
        Directory.CreateDirectory(link);
        try
        {
            using var handle = CreateFileW(link, 0x40000000, 7, IntPtr.Zero, 3,
                0x02000000 | 0x00200000, IntPtr.Zero); // BACKUP_SEMANTICS | OPEN_REPARSE_POINT
            if (handle.IsInvalid || !DeviceIoControl(handle, 0x000900A4, buffer.ToArray(),
                (int)buffer.Length, IntPtr.Zero, 0, out _, IntPtr.Zero)) // FSCTL_SET_REPARSE_POINT
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        catch { Directory.Delete(link, false); throw; }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security,
        uint mode, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle handle, uint code, byte[] input, int length,
        IntPtr output, int outputSize, out int returned, IntPtr overlapped);
}
