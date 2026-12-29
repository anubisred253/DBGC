# 05C · 声音与输入验收

2026-12-28，Windows 10 x64，DOSBox Staging 0.83.1。新增 47 项，连同既有声卡型号共 48 项。见[参数矩阵](../parameter-matrix.md)。

| 测试 | 实际结果 | 证据 |
|---|---|---|
| SB16、混音与输入 | 回读 42 项，A220 I7 D1 H5 T6，48 kHz 立体声，OPL3，Win32 MIDI 打开 | [CONF](sb16.conf) · [回读及日志](sb16.log.txt) |
| 游戏独立映射 | 回读 43 项，Staging 从 .dbgc 加载 143 条绑定。随附 abreed.map 的 hand_decfskip、hand_incfskip、key_lessthan 三个旧事件无法识别 | [CONF](mapped.conf) · [日志](mapped.log.txt) |
| 关闭对照 | 回读 7 项，声卡关闭，无 BLASTER 地址，MIDI、混音、鼠标、手柄关闭，键盘布局切至 uk | [CONF](off.conf) · [日志](off.log.txt) |
| 炎龙骑士团 2 | [SETSOUND](setup.conf) 启动前回读 38 项，检测两种设备成功，键盘鼠标均能操作，退出码 0。没有试听选项。用同一副本启动 [FD2.EXE](fd2.conf)，用户分别确认音乐与音效可听 | [设置程序日志](setup.log.txt) |

游戏配置为 SB16.DIG 和 SBPRO2.MDI，端口均为 220h，IRQ 与 DMA 在游戏 INI 中为 -1。模拟器实际 IRQ 7、DMA 1、高位 DMA 5。游戏音乐实听与 Windows MIDI 端口初始化分别记录，未验证外接 MIDI 乐器、实体手柄、FluidSynth 音色库实听、MT-32 和 Sound Canvas 资源、macOS 及映射器手工编辑保存。鼠标提供统一灵敏度，启动静音提供 0–1000 ms 常用范围。

## 使用与复测

运行设置中选择“运行游戏设置程序”可临时启动同一游戏内的 EXE、COM 或 BAT，保留原入口。设置程序可能写回游戏文件。声卡设为 none 或 off 后相关覆盖保留但不输出。选 fluidsynth 后请在单游戏 MIDI 页导入 SF2 或 SF3。键盘与映射页可选择 .map 或打开 Staging 映射器，使用 Save、Exit 后再保存游戏设置。导入会立即复制到 .dbgc，关闭草稿后副本仍保留。文件绑定使用相对文件名，不随批量覆盖和跨游戏复制传递。

从仓库根目录运行 `dotnet run --file scripts/Verify-Stage05C.cs` 验证三组自动样本。追加 `-- --setup` 复测游戏临时副本，退出 SETSOUND 后试听 FD2。CONF 用 <GAME_ROOT> 代替临时路径。RUN.BAT 由脚本生成，用于读取 CONFIG、MIXER 和 BLASTER 后启动测试。测试副本不参与发布。
