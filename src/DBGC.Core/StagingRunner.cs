using System.Diagnostics;

namespace DBGC.Core;

public sealed class StagingRunner
{
    private int busy;
    public static string LogPath(LaunchPlan plan) => Path.ChangeExtension(plan.ConfigPath, ".log");

    public async Task<int> RunAsync(LaunchPlan plan)
    {
        if (Interlocked.Exchange(ref busy, 1) != 0)
            throw new InvalidOperationException("模拟器仍在运行。");
        try
        {
            var cache = Path.GetDirectoryName(plan.ConfigPath)!;
            Directory.CreateDirectory(cache);
            await using var log = new StreamWriter(LogPath(plan)) { AutoFlush = true };
            await log.WriteLineAsync($"{DateTimeOffset.Now:O}\n{plan.Emulator}\n{plan.WorkingDirectory}\n{string.Join(" ", plan.Arguments)}\n{plan.Config}");
            try
            {
                // Revalidate files that may have moved since preview.
                LaunchPlan.Create(plan.Emulator, plan.Root, plan.Entry, cache);
                using var drive = DosMount.Prepare(plan);
                await File.WriteAllTextAsync(plan.ConfigPath, plan.Config);
                var start = new ProcessStartInfo(plan.Emulator)
                {
                    WorkingDirectory = plan.WorkingDirectory,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                foreach (var arg in plan.Arguments) start.ArgumentList.Add(arg);
                using var process = Process.Start(start) ?? throw new IOException("模拟器未能启动。");
                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                var stdout = await output;
                var stderr = await errors;
                await log.WriteLineAsync(stdout);
                await log.WriteLineAsync(stderr);
                await log.WriteLineAsync($"exit={process.ExitCode}");
                const string mountFailure = "MOUNT: Can't create drive from file";
                if (stdout.Contains(mountFailure) || stderr.Contains(mountFailure))
                    throw new IOException("Staging 未能挂载游戏目录，请检查路径和权限并查看日志。");
                return process.ExitCode;
            }
            catch (Exception ex)
            {
                await log.WriteLineAsync(ex.Message);
                throw;
            }
        }
        finally
        {
            Interlocked.Exchange(ref busy, 0);
        }
    }
}
