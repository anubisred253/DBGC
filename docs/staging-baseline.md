# 阶段 00 · DOSBox Staging 启动基线

2026-12-28，Windows 10 19045，win-x64。执行环境为 PowerShell 7.7.0。以下命令从仓库根目录运行。

```powershell
git --version
dotnet --info
dotnet nuget list source
& D:\soft\DOSBox-Staging\dosbox.exe --version
& D:\soft\DOSBox-Staging\dosbox.exe --help
.\scripts\Test-Staging.ps1
.\scripts\Test-Staging.ps1 -Koukai2
```

默认只跑自制样本和对照。加开关才复制并启动本机 game-KOUKAI2 目录下的这份平铺样本。观察窗口后退出游戏，脚本等进程结束再写日志。两项无人值守测试各限时 30 秒。每次运行都会新建临时目录，控制台 Evidence 行给出路径。不要把该目录打进发布包，里面可能有游戏副本。

## 工具核对

- Git 2.56.0.windows.4，位于 `%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe`。
- `C:\Program Files\dotnet\dotnet.exe`，SDK 10.0.405，MSBuild 18.9.25。nuget.org 已启用。实际执行 `dotnet restore "$env:TEMP\DBGC-check-0acd1c96-35c2-41f9-b958-3e53d8f10b80\Check.csproj" --force` 成功。该临时探针引用 Avalonia.Desktop 和 Avalonia.Themes.Fluent 12.2.2、CommunityToolkit.Mvvm 8.4.2、Microsoft.Data.Sqlite 10.0.16。尚未建立 DBGC 解决方案。
- `D:\soft\DOSBox-Staging\dosbox.exe` 报告 0.83.1 (8888e)。本机 --help 确认 --noprimaryconf 禁用主配置读写，--nolocalconf 跳过工作目录配置。未修改用户主配置。

## 启动计划与证据

首次实测执行了带 -Koukai2 的命令。以下为脚本通过 ProcessStartInfo.ArgumentList 逐项传入的等效命令。工作目录为 $r\work，独立于模拟器目录和挂载目录。

```powershell
$r = "$env:TEMP\DBGC-00-b46062361783479980ed721ff8fd2b30"
$exe = 'D:\soft\DOSBox-Staging\dosbox.exe'
Set-Location "$r\work"
& $exe --noprimaryconf --nolocalconf --conf "$r\probe.conf"
& $exe --noprimaryconf
& $exe --noprimaryconf --nolocalconf --conf "$r\game.conf"
```

以下以 <R> 代替 $r 展开的绝对路径。脚本生成真实 CONF，DOS 不需要解析宿主变量。

**probe.conf**

```ini
[autoexec]
mount c "<R>\sample"
c:
call PROBE.BAT
exit
```

**work\dosbox.conf**

```ini
[autoexec]
mount c "<R>\sample"
c:
echo LOCAL_CONF>LOCAL.TXT
exit
```

**game.conf**

```ini
[autoexec]
mount c "<R>\game"
c:
KOUKAI2.COM
exit
```

Windows 的 <R>\game 是物理目录。DOS 的 C:\ 只映射到这份副本，C:\KOUKAI2.COM 对应 <R>\game\KOUKAI2.COM。宿主 C 盘和整个游戏库均未挂载。样本使用 call 以便批处理返回后继续执行 exit。

| 运行 | 退出码 | 实测证据 |
|---|---|---|
| probe | 0 | sample\RESULT.TXT 内容为 DBGC_STAGE00_OK，LOCAL.TXT 不存在，自动退出 |
| control | 0 | 工作目录配置单独生效，生成 LOCAL.TXT，内容 LOCAL_CONF，脚本移到 <R>\control.txt 留证，自动退出 |
| game | 0 | 人工观察到 OPEN.EXE 片头、MAIN.EXE 密码提示及繁体中文主菜单，含“開始新航海”和“結束遊戲”。验证入口，不承诺自动通过游戏内提示或存读档 |

原始输出保存在 <R> 下各次运行的 *.stdout.log 和 *.stderr.log。临时目录可能被系统清理。以下摘录保留关键证据。

```text
09:33:06.084 | CONFIG: Loaded custom config file '<R>\probe.conf'
09:33:14.972 | atexit
09:33:15.123 | CONFIG: Loaded local config file 'dosbox.conf'
09:33:24.313 | CONFIG: Loaded custom config file '<R>\game.conf'
09:33:32.748 | MIDI:WIN32: Error opening device
09:33:32.749 | MIDI: Error opening MIDI device 'port'; using 'none' (disabling MIDI output)
09:34:39.767 | atexit
```

本机 Windows MIDI 端口打开失败，Staging 禁用了 MIDI 输出。根因待查，不据此判断游戏音效或音乐是否正常。阶段 05C 在有可用 MIDI 输出的环境核对设备、音效和音乐。游戏首次实测设有 5 分钟超时，未触发。最终脚本已取消交互游戏超时，避免中断玩家。

## 便携性预检

将 D:\soft\DOSBox-Staging 的完整内容复制到临时目录后执行第二轮。

```powershell
$p = "$env:TEMP\DBGC portable 34e1088531b0446ca6dcf95864c09ade\Emulators\Staging"
.\scripts\Test-Staging.ps1 -Emulator "$p\dosbox.exe"
```

证据目录为 `%TEMP%\DBGC-00-dc8f10b5550148d2a5132ce0edaa4818`。probe 和 control 均通过，退出码均为 0。09:34:57.920 的 probe.stderr.log 显示自动挂载的 y.conf 来自副本的 resources\drives。这是模拟器内置资源，工作目录 dosbox.conf 未参与 probe。

发布目标为解压即用。按应用所在目录定位随附的模拟器、依赖和资源，用户无需配置本机路径。开发机路径仅用于基线脚本。阶段 08 仍需核对许可证、对应源码提供方式、签名及干净机器离线运行。原仓库已跟踪 game-KOUKAI2 文件，发布只收集明确的构建产物，公开源码前另行处理已有游戏文件与历史。
