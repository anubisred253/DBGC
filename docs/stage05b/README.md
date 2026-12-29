# 05B · CPU 与内存验收

2026-12-28 在 Windows 10 x64 上使用 DOSBox Staging 0.83.1 (8888e) 验证。两款游戏使用同一临时 Games 库、不同游戏目录和各自的 .dbgc/game.json。测试采用刻意区分的数值，供验证覆盖和隔离，未评测最佳游戏速度。

## 参数覆盖与实际回读

| 原生键 | 可选值 | 默认 | 大航海时代 II | 炎龙骑士团 2 |
|---|---|---|---|---|
| cpu.core | auto、normal、simple、dynamic | auto | normal | dynamic |
| cpu.cputype | auto、386、386_fast、386_prefetch、486、pentium、pentium_mmx | auto | 386 | 486 |
| cpu.cpu_cycles | 50–2000000、max | 3000 | 3000 | 12000 |
| cpu.cpu_cycles_protected | 50–2000000、auto、max | 60000 | auto | 80000 |
| cpu.cpu_throttle | on、off | off | off | on |
| cpu.cycleup | 1–1000000 | 10 | 10 | 500 |
| cpu.cycledown | 1–1000000 | 20 | 20 | 100 |
| cpu.cpu_idle | on、off | on | on | off |
| dosbox.memsize | 1–3072 MB | 16 | 8 | 24 |
| dos.xms | on、off | on | off | on |
| dos.ems | on、off、emsboard、emm386 | on | off | emm386 |
| dos.umb | on、off | on | off | on |

以本机发行版的配置说明为基准，参考 [CPU 手册](https://www.dosbox-staging.org/0.83/manual/system/cpu/)、[0.83.1 核心与步长范围](https://github.com/dosbox-staging/dosbox-staging/blob/v0.83.1/src/cpu/cpu.cpp)、[内存手册](https://www.dosbox-staging.org/0.83/manual/system/memory/)和[参数矩阵](../parameter-matrix.md)。速度单位为 cycles/ms。热键步长小于 100 时按百分比计算。保护模式 auto 沿用实模式速度。仅在存在固定速度时输出显式配置的 cpu_throttle。386_prefetch 将输出核心限定为 normal，原核心覆盖值保留。

## 运行证据

- **大航海时代 II**　[CONF](sea2.conf) · [回读、MEM 与日志](sea2.log.txt)。KOUKAI2.COM 进入 OPEN.EXE，窗口标题显示 3000 cycles/ms，日志记录 640×480 16 色模式。MEM 只列出常规内存。退出码 0。
- **炎龙骑士团 2**　[CONF](fd2.conf) · [回读、MEM 与日志](fd2.log.txt)。按原包 .jsdos 配置中的入口运行 FD2.EXE，窗口标题显示 80000 cycles/ms (throttled)，与保护模式设定相符。日志记录 320×200 256 色模式。MEM 列出 UMB 64K、XMS 23552K、EMS 24576K。退出码 0。

CONF 中的 <GAME_ROOT> 代替临时副本路径。RUN.BAT 先执行 MEM，并用 CONFIG -get 逐项读取生效值，再启动游戏。报告给每个回读值补上对应键名，保留 MEM 输出和相关日志行。两份 CONF 均由保存后重新打开的库生成。第一款运行后才收到第二款，实测时在原临时库追加第二款，重开库后在第二款启动前后再次核对两份设置。两款各 12 项回读均与预期一致，原游戏目录未写入设置或存档。

## 复测

从项目根目录执行以下命令。带 --games 的命令要求本地存在 game-KOUKAI2 和 Flame Dragon Knights 2 两个平铺目录。每款游戏出现画面后关闭模拟器窗口，脚本在进程退出后检查回读、内存和图形模式。临时目录含本机游戏副本，不应随程序发布。

```powershell
dotnet test -c Debug
dotnet run --file scripts/Verify-Stage05B.cs -- --games
```

不传 --games 时，脚本用 DOS 的 VER 和自制 DASH.COM 自动复测参数隔离，适用于没有游戏文件的开发环境。此模式不会启动商业游戏。

两款游戏首次启动时 Windows MIDI 端口打开失败，模拟器回退到 none。同期 WASAPI 找不到音频输出设备。接入耳机后不改配置，用 VER 和 DASH 各复测一次，均成功初始化 48 kHz 立体声并打开 win32 MIDI 设备。见[前后日志](audio.log.txt)。实际游戏音乐和音效仍留待 05C 分别验证。未验证 macOS、所有核心和型号组合、热键操作、极限内存分配和长时间游戏表现。窗口标题显示的是模拟速度设置，未测量实际每秒执行指令数。
