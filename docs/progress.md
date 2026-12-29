# DBGC 开发进度

## 2026-12-28 · 阶段 00 通过

Windows 10 19045 x64，.NET SDK 10.0.405，Staging 0.83.1 (8888e)。NuGet 临时项目还原通过。

- 从仓库根目录运行 `pwsh -File scripts/Test-Staging.ps1` 验证挂载和隔离，加 `-Koukai2` 通过副本验证游戏。样本见 [PROBE.BAT](../tests/fixtures/dos/PROBE.BAT)，执行入口见 [测试脚本](../scripts/Test-Staging.ps1)。
- [命令、CONF、日志及验收证据](staging-baseline.md)记录两轮共五次 Staging 启动，均退出 0。两轮样本和对照均通过，游戏由 KOUKAI2.COM 进入 MAIN.EXE 主菜单。游戏原目录无 Git 变更。
- Windows MIDI 端口打开失败，声音留待 05C。存读档、Mac 和干净机发布待对应阶段验证。
- 产品约定：成品随附模拟器，解压即用。PAVM 仅供技术参考，界面独立设计。开发机使用外部 Staging，未将二进制或游戏副本加入仓库。
- 下一步为阶段 01，建立 .NET 10 解决方案及 DBGC.Desktop、DBGC.Core、DBGC.Tests，先将本阶段样本的工作目录、入口和参数顺序写成自动测试。

## 2026-12-28 · 阶段 01 通过

Windows 10 19045 x64，.NET SDK 10.0.405，Avalonia 12.2.2，Staging 0.83.1 (8888e)。

- [解决方案](../DBGC.slnx)包含 Desktop、Core 和 Tests。桌面启动页支持选择和修改路径、预览、运行、打开日志。[启动计划](../src/DBGC.Core/LaunchPlan.cs)和[进程服务](../src/DBGC.Core/StagingRunner.cs)独立于界面。项目内 local/Emulators/Staging 为本机副本，已忽略。程序自动发现构建输出目录中的模拟器。
- 根目录实跑 `dotnet restore`、`dotnet build -c Debug --no-restore`、`dotnet test -c Debug --no-build`、`dotnet run --project src/DBGC.Desktop`。首轮编译发现 TextBox 不支持直接设置主题，改用 ThemeVariantScope。最终生成 0 警告、0 错误，[11 项测试](../tests/DBGC.Tests/LaunchTests.cs)全部通过，含无效程序启动失败后重试、路径边界和配置一致性。
- 真机操作按 [README](../README.md) 复现。载入样本后将 dosbox.exe 改成 dosbox.ex，看到“找不到模拟器，请重新选择 DOSBox Staging。”且禁止运行。修正后运行，运行中选项和按钮禁用。退出后显示退出码 0，运行及日志按钮可用。
- 证据位于本机 %LOCALAPPDATA%\DBGC\Cache。d6e74d8089a14749a3b302cf2f26f22e.log 记录 09:39:57 加载同名 CONF，09:40:06 从输出目录 Emulators\Staging 加载内置 y.conf，最后 exit=0。Samples\de5dab02669e4ad981dc15c9e5389cfd\RESULT.TXT 内容为 DBGC_STAGE00_OK。
- 尚未验证 macOS、长文件名映射及从此界面运行商业游戏。本机 MIDI 端口仍打开失败，留待 05C。开发版需要 .NET 10 运行时，干净机自包含包在阶段 08 验证。
- 下一步为阶段 02，先建立 Microsoft.Data.Sqlite 初始结构和迁移，在临时数据库中验证重开、重复扫描和回滚。

## 2026-12-28 · 阶段 02 通过（Windows x64）

**存储约定**　单游戏档案以 .dbgc/game.json 为准，SQLite 保存可重建索引与本库私有数据。后续参数编辑必须保留未知字段，按档案保存单游戏覆盖，运行时按当前机器路径生成临时 CONF。模板绑定及全局偏好属于当前库。PAVM 仅供技术参考。

**资源命名**　稳定入口保留 game.json。新导入的海报用目录名作前缀，如 sea2-poster.jpg、sea2-poster-2.jpg，已有 poster.jpg 继续按档案引用。以后采用 sea2-background.jpg、screenshots/sea2-001.png、manuals/sea2-manual.pdf 等文件名。改名和迁移不重命名存量资源。当前未创建可选空目录。

**实现**　沿用阶段 01 的 LaunchPlan、StagingRunner 和启动工具。新增 [GameFiles](../src/DBGC.Core/GameFiles.cs) 负责路径检查、同目录临时写入及验证后原子替换，[GameScanner](../src/DBGC.Core/GameScanner.cs) 只读发现档案和候选，[GameLibrary](../src/DBGC.Core/GameLibrary.cs) 使用 Microsoft.Data.Sqlite 10.0.16，版本 1 迁移、事务及备份。新增 [列表窗口](../src/DBGC.Desktop/LibraryWindow.axaml) 和 [视图模型](../src/DBGC.Desktop/LibraryViewModel.cs)，含拖入、选库、确认、编辑、搜索、收藏、重定位、移除与启动。详情在选择时重新读取磁盘，检测外部改动并阻止过期草稿覆盖。最近库与模拟器路径单独保存在本机。

**环境与命令**　Windows 10 19045 win-x64，.NET 10.0.405，Staging 0.83.1 (8888e)。开发前重跑 11 项旧测试及原始 PROBE.BAT，成功写出 DBGC_STAGE00_OK，退出 0。最终执行：

```powershell
dotnet restore
dotnet build -c Debug --no-restore
dotnet test -c Debug --no-build
$r = Join-Path $env:TEMP ("DBGC02-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory "$r\sea2\BIN" | Out-Null
Copy-Item tests/fixtures/dos/PROBE.BAT "$r\sea2\BIN\PROBE.BAT"
dotnet run --no-build --project src/DBGC.Desktop -- --library "$r\lib"
```

以上临时目录命令供复现。添加 sea2，确认 BIN/PROBE.BAT，退出并用同一 $r 重开，点运行，核对 BIN/RESULT.TXT、退出码和次数。实际验收在独立测试库中通过核心 API 建档，重启桌面程序从持久化列表启动。自动测试见 [LibraryTests](../tests/DBGC.Tests/LibraryTests.cs)。最终构建 0 警告、0 错误，27 项通过，0 失败，0 跳过。

| 编号 | 验收结果 |
|---|---|
| 01 | 多入口扫描、取消、再次确认通过。无预先写入，首次只创建 .dbgc/game.json。 |
| 02 | 编辑中文名、重开、重扫两次均为一条。ID、海报引用、扩展字段及数字、布尔和空字符串覆盖值保留。 |
| 03 | 复制整目录到另一位置，打开全新数据库恢复档案，引用副本路径，不继承原库收藏与历史。 |
| 04 | 改名后自动关联，收藏与历史保留。多位置、原件副本并存及原父目录不可访问时未抢占关联，明确重定位成功。 |
| 05 | 同名异 ID、缺失入口修复、缺图占位及 BIN 子目录 BAT 通过。 |
| 06 | 损坏 JSON、未知版本、越界、只读档案、过期编辑和 SQLite 触发器注入失败通过。索引事务回滚后重扫恢复。另在临时目录实际拒绝写权限，确认未生成档案和幽灵记录并恢复权限。Windows 目录联接 OUT 被扫描跳过，OUT/PROBE.BAT 被拒绝。 |
| 07 | 移除后游戏、SAVE.DAT 和档案保留，主动重扫恢复原 ID 和本库记录。 |
| 08 | 从列表尝试缺失入口时提示重新选择，恢复文件后正常启动。首轮发现未回传退出码导致漏记历史，已修复并真机复测。 |

**实测证据**　临时目录 %TEMP%\DBGC02-d83eb0a67384433dbf2a85ea917b6cdb。测试游戏 7e42b4de-e51c-4e8e-b825-a6338b26fd48，sea2\BIN\RESULT.TXT 为 DBGC_STAGE00_OK。%LOCALAPPDATA%\DBGC\Cache\1bae1b3b3f8c4726ad81aa8f066b2951.log 记录 09:56:12 退出 0。独立查询 lib\library.db 中 history 确认记录开始与结束时间和退出码 0，界面显示运行 1 次，恢复按钮。未改变仓库 game-KOUKAI2 或使用用户原库。

**边界与待测**　空库恢复在同一台 Windows 的不同路径及数据库验证。跨物理机器、macOS、资源管理器实际拖放手势未实测。前端收录、取消和编辑通过 ViewModel 回归验证。阶段 01 的 DOS 短文件名限制仍在，MIDI 设备问题留待 05C。参数仅原样保存，未提前实现编辑器、模板、封面墙或专用迁移工具。

**暂停点**　下一阶段 03 首先核对 Staging 0.83.1 参考配置和官方资料，建立参数矩阵。

## 2026-12-28 · 阶段 03 通过（Windows x64）

**产品方向优先于 v2.2 旧界面和选库约定。** 只有一个 Games 游戏库，多标签分类，游戏可属于多个标签。新用户自动使用 %LOCALAPPDATA%\DBGC\Games，已有用户沿用旧索引位置，不迁移、不清库。保留 --library 作为隔离测试入口。当前左列表右编辑区是阶段性验证页。阶段 07 以 Plex、Emby 式海报浏览为主，重点设计大图详情、按标签浏览和直接启动。PAVM 只作技术参考，不沿用其布局。

**交付**　[0.83 定义](../schemas/staging/0.83.json)与[矩阵](parameter-matrix.md)以本机 0.83.1 (8888e) 的 CONFIG -writeconf、同版手册和源码为依据。193 键清单中正式启用 sdl.fullscreen、cpu.cpu_cycles、dosbox.memsize、sblaster.sbtype。未实现项列出参考值形态，具体类型及范围在后续批次核对。构建与发布均复制外部 JSON。新增 [核心校验及排序](../src/DBGC.Core/ParameterSchema.cs)、[编辑草稿](../src/DBGC.Desktop/SettingsViewModel.cs)和[动态模板](../src/DBGC.Desktop/SettingsWindow.axaml)。预览、导出和正式运行共用 LaunchPlan 生成逻辑。单游戏 overrides 写回 .dbgc/game.json，保留扩展键及原生类型，恢复继承移除对应覆盖。

**复现**　根目录执行 `dotnet restore`、`dotnet build -c Debug --no-restore`、`dotnet test -c Debug --no-build`。Windows 10 19045 x64，.NET 10.0.405。0 警告，0 错误，50 通过，0 失败，0 跳过。新增 [23 项测试](../tests/DBGC.Tests/ParameterTests.cs)，覆盖无效定义、边界、草稿保留、原生类型、动态扩展、导出及精确标签过滤。执行 `dotnet publish src/DBGC.Desktop -c Debug --no-restore --no-build --self-contained false -o "$env:TEMP\DBGC03-4ea136a0\publish"`，发布定义与源码 SHA256 一致。仅验证资源复制。

**新增控件实验**　将 Debug 输出复制到 %TEMP%\DBGC03-4ea136a0\app，使用临时 Games 和 PROBE.BAT。运行 app\DBGC.Desktop.exe --library 指向该临时 Games，打开“航海测试”的运行设置。仅在副本的 schemas/staging/0.83.json 的 parameters 末尾追加 [xms.json](../tests/fixtures/xms.json) 中的对象。点重新加载，出现 XMS 开关。关闭并保存，JSON 记录 false。重启应用后从持久化列表运行，重新打开设置确认仍为关闭。点击恢复继承、保存，档案与预览均移除 dos.xms。导出由自动测试直接调用窗口使用的导出方法，核对文件内容及拒绝覆盖。正式定义仍为四项。

**真机证据**　%LOCALAPPDATA%\DBGC\Cache\a0ccdaa218774ac48372412be1e0a0c6.conf 与独立生成的预期字符串逐字符一致。cpu_cycles=12000、xms=off、memsize=24、sbtype=sbpro2、fullscreen=off。对应日志 10:09:16 加载自定义配置，识别 24 MB、SBPRO2，无未知键或非法值警告。sample\RESULT.TXT 为 DBGC_STAGE00_OK，退出 0。首轮 CONFIG -writeconf 使用 DOS 盘路径未生成文件，改用宿主绝对路径成功。

**待实测**　Windows MIDI 端口仍打开失败，留待 05C。此次实跑一组组合值，未逐一验证全屏切换效果、每种硬件选项及 macOS。高级参数和其他内核版本兼容性未验收。

**暂停点**　阶段 04 从 v2.2 第 3.2 节的配置合并表与自动测试开始，继续遵守单游戏档案优先、一个 Games 库和标签分类。

## 2026-12-28 · 阶段 04 通过（Windows x64）

沿用阶段 02 的单游戏目录规范与阶段 03 的单 Games 库、标签分类约定。正式海报浏览界面仍安排在阶段 07。

### 实现

- [SettingsStore.cs](../src/DBGC.Core/SettingsStore.cs) 与 [GameLibrary.cs](../src/DBGC.Core/GameLibrary.cs) 将 library.db 从版本 1 迁移至版本 2。已有库迁移前生成 UUID 命名的 .bak。新增 settings、bindings，分别保存全局和模板差异、单一模板绑定。已有索引、收藏、历史保留。单游戏差异与未知字段保留在 .dbgc/game.json。
- [SettingsActions.cs](../src/DBGC.Desktop/SettingsActions.cs)、[设置窗口](../src/DBGC.Desktop/SettingsWindow.axaml) 及 [游戏库](../src/DBGC.Desktop/LibraryViewModel.cs) 接入参数来源、单项与整组恢复、全局入口、模板增删改复制、影响预览、跨游戏复制、批量确认和临时试运行。删除可选固化或重新绑定。正常运行使用保存值，试运行使用编辑草稿，不写历史。操作见 [README](../README.md)。
- 批量应用使用 SQLite 事务并为已替换的档案保留原始字节，遇到异常逆序恢复。单份档案使用同目录原子替换。数据库和外部文件不能共享同一原子提交，进程被强杀或断电时不保证跨文件回滚。若出现恢复错误需核对相应档案。

### 复测与证据

Windows 10 19045 win-x64，.NET SDK 10.0.405，DOSBox Staging 0.83.1 (8888e)。从仓库根目录执行：

```powershell
dotnet restore
dotnet build -c Debug --no-restore
dotnet test -c Debug --no-build
dotnet run --file scripts/Verify-Stage04.cs
```

构建 0 错误、0 警告。64 项通过，0 失败，0 跳过。[新增 14 项测试](../tests/DBGC.Tests/InheritanceTests.cs)逐行验证 3.2 表格，另覆盖显式 false、0、空字符串、取消、非法输入、整组恢复、模板生命周期、复制、影响范围、空库全局设置、数据库升级和回滚。用过期的第二份档案及 SQLite 拒绝删除触发器分别验证已写档案与绑定回滚。临时应用窗口实看模板来源、编辑页、影响确认与取消。批量和重绑流程通过代码测试覆盖，未逐一人工点击。

| 操作 | A 的 CPU 速度 | 来源 | B 的 CPU 速度 |
|---|---:|---|---:|
| 全局 8000、共用模板 12000 | 12000 | 模板 | 12000 |
| A 单独设置 | 16000 | 游戏 | 12000 |
| 模板改为 10000 | 16000 | 游戏 | 10000 |
| A 恢复继承 | 10000 | 模板 | 10000 |
| A 试运行 | 6000 | 本次试运行 | 10000 |
| 退出后正常启动 | 10000 | 模板 | 10000 |

[真机脚本](../scripts/Verify-Stage04.cs)使用临时库与 PROBE.BAT。最终一轮的四个预设日志在 %TEMP%\DBGC04-pcbjolxy.wbk，分别为默认不输出速度、1500、6000、12000。试运行日志 %LOCALAPPDATA%\DBGC\Cache\085794f047e942739cee386d964e2447.log 为 6000，随后正式启动 e2b5f4d8050d40798f75777c1264abba.log 为 10000。六次均写出 DBGC_STAGE00_OK，退出码 0。试运行后游戏覆盖为空，运行记录 0，正式启动后运行记录 1。未修改仓库中的商业游戏或用户原库。

尚未在 macOS 或多款真实游戏中对比速度体验。Windows MIDI 端口仍无法打开，阶段 05C 再核对。下一步为阶段 05A，先核对窗口与全屏、比例、缩放、显示设备及着色器参数。本次在阶段 04 暂停。

## 阶段 05A · 2026-12-28 · 显示设置与验证

在阶段 04 继承、模板、批量设置和试运行的基础上，扩展 schemas/staging/0.83.json、DBGC.Core 参数验证和 DBGC.Desktop 设置页。共 33 个正式参数，其中 30 个控制显示。支持分类筛选、搜索、分组恢复、依赖禁用与保留原值。启动前检查显示器编号，生成 CONF 时省略当前无效的依赖项。参见[参数矩阵](parameter-matrix.md)和[五组 CONF、日志及复测说明](stage05a/README.md)。

Windows 10 x64 19045，.NET SDK 10.0.405，Staging 0.83.1 (8888e)，Intel OpenGL 3.3，单屏 display-0。执行 dotnet restore、dotnet build -c Debug --no-restore、dotnet test -c Debug --no-build。构建 0 警告、0 错误，87 项通过，含新增 23 项。测试覆盖格式、边界、依赖、分类恢复和显示器编号。阶段 04 验证脚本及既有测试改为按参数 ID 定位。

scripts/Verify-Stage05A.cs 在临时目录生成独立测试卡，未修改用户游戏。方形像素、比例校正、CRT、全屏纹理输出和调色五组全部进入 320×200 并以 0 退出。已核对输出尺寸、着色器和日志。四张渲染截图已归档并逐张核对。比例校正恢复圆形，CRT 扫描线清晰，全屏配置下纹理输出保持比例且四角完整。全屏窗口边界、实际多屏切换、macOS 和桌面设置页交互尚未人工验证。阶段 05A 在本机单屏环境下通过验收，按约定暂停，未进入 05B。

## 阶段 05B · 2026-12-28 · CPU 和内存

Windows 10 x64，.NET 10，DOSBox Staging 0.83.1。新增 10 项正式定义，连同既有实模式速度和内存容量共 12 项。参数定义、CONF 与设置页共用锁定条件，386_prefetch 输出 normal 核心，双 max 省略负载降速，切换后恢复原覆盖。新增 23 个测试用例，更新原 XMS 热加载用例。dotnet test -c Debug --no-restore 共 110 项通过。

在 %TEMP%\DBGC05B-l3buhms0.0ln 的临时 Games 库中分别保存两款游戏的设置。大航海时代 II 进入 OPEN.EXE，实模式 3000 cycles/ms，8 MB。随后在同库追加用户提供的炎龙骑士团 2，重开库并启动 FD2.EXE，保护模式 80000 cycles/ms，24 MB。两款游戏均进入图形模式，退出码 0。逐项回读和 MEM 报告符合预期，重开库与切换游戏后设置保持独立。原件未修改，新增的本机游戏目录已加入 Git 忽略清单。验收脚本 scripts/Verify-Stage05B.cs 默认使用 VER、DASH 自动复测，--games 依次使用两款本机游戏副本。

[参数矩阵](parameter-matrix.md) · [典型 CONF、实际回读和日志](stage05b/README.md)。首次运行因 WASAPI 找不到输出设备而关闭声音，Win32 MIDI 也未打开。接入耳机后两个自动样本均成功初始化立体声和 MIDI。未验证 macOS、极限内存分配及游戏内音效和音乐。05B 双游戏验收通过，按约定暂停，未开始 05C。

## 阶段 05C · 2026-12-28 · 声音与输入

新增 47 个定义，合计 90 项。支持声卡依赖、混音、MIDI、游戏专用资源导入、键鼠与手柄配置、映射器及临时运行游戏设置程序。Windows x64 构建零警告零错误，dotnet test -c Debug --no-build 通过 138 项。Verify-Stage05C.cs 三组自动回读 42、43、7 项。炎龙骑士团 2 临时副本的 SETSOUND 检测成功，用户确认键鼠可操作，FD2 游戏音乐及独立音效可听。现有环境验收通过，实体手柄、外部音色资源和 macOS 等限制见[验收记录](stage05c/README.md)。暂停，未进入阶段 06。

## 阶段 06 · 2026-12-28 · 启动与存档（Windows 核心验收通过）

[游戏库窗口](../src/DBGC.Desktop/LibraryWindow.axaml.cs)仅响应选中行的双击。[启动检查](../src/DBGC.Desktop/LibraryViewModel.cs)遇到缺失入口会提示重新选择并保存，不回退到其他程序。外部更改入口或根目录后先刷新供用户核对。[回归测试](../tests/DBGC.Tests/LibraryTests.cs)覆盖缺失、改选、重开及外部更改。操作说明见 [README](../README.md)。

Windows 10 19045 x64，.NET SDK 10.0.405，DOSBox Staging 0.83.1 (8888e)。根目录执行以下命令，构建零警告零错误，140 项通过，0 失败，0 跳过。

~~~powershell
dotnet restore
dotnet build -c Debug --no-restore
dotnet test -c Debug --no-build
dotnet run --file scripts/Verify-Stage06.cs
dotnet run --file scripts/Verify-Stage06.cs -- --games
~~~

[验收脚本](../scripts/Verify-Stage06.cs)默认在临时库交替启动 Alpha、Beta 的同名 BIN/PLAY.BAT。各自读取相对路径 DATA.TXT 并写 SAVE.DAT，重开库再读到各自名称，内存分别回读 8、24 MB，四次退出码 0。实测目录为 %TEMP%\DBGC06-nwpkdu35.f2j。随后脚本加强了逐轮内存回读检查。

带 --games 仅准备两款本机游戏的临时副本和独立库。将输出的 Games 路径传给 dotnet run --no-build --project src/DBGC.Desktop -- --library "<Games 路径>"，重启时沿用同一路径。本次使用 %TEMP%\DBGC06-v5f2b0lr.vkj\Games，以下日志位于 %LOCALAPPDATA%\DBGC\Cache。

- 双击 FD2.EXE（24 MB），用户保存到第 2 格，副本 FD2.SAV 有 144 字节变化，原件 SHA256 保持 1ED49D72 开头。关闭模拟器和 DBGC，重启后再次双击，用户确认 LOAD 第 2 格成功，观察到城镇画面。两次退出码均为 0，日志为 c69cf4db18774f259e60909c2e21fa27.log、c6eb7b026fea4cb9b19b3f2a152bf55b.log。
- 在同一窗口双击 Sea2，日志 f3dac3eb04e648c29f87a250522478f2.log 仅挂载 Sea2，使用 8 MB 和 KOUKAI2.COM。确认进入 OPEN.EXE 的 KOEI 片头，再到 MAIN.EXE。

两款样本均无游戏自带 BAT，仅自制 BAT 实测通过。待取得自带 BAT 的已解压游戏后，选择原 BAT 启动，核对资源加载与退出。macOS 待实测。阶段 06 暂停。阶段 07 先按单 Games 库与多标签约定设计海报墙和详情页。

## 阶段 07 · 2026-12-28 · 游戏库界面（Windows x64 通过，macOS 待实测）

[主窗口](../src/DBGC.Desktop/LibraryWindow.axaml)、[窗口交互](../src/DBGC.Desktop/LibraryBrowser.cs)、[浏览模型](../src/DBGC.Desktop/BrowseLibrary.cs)沿用单 Games 库、游戏目录内档案与 SQLite 私有记录。支持收藏、最近运行、标签、类型、组合搜索、排序、详情、编辑、右键、键盘与双击启动。海报墙按行虚拟化，列表按条目虚拟化。[缩略图](../src/DBGC.Desktop/CoverArt.cs)随可见行加载，限制三路并发，缺图显示像素标题图。正常关闭后用本机 layout.json 记忆窗口、视图、列宽、排序与封面大小。隔离测试库独立保存布局。

游戏档案新增可选 year、publisher、category，保留别名、标签、参数和扩展字段。[本地资料](../src/DBGC.Core/GameMedia.cs)随 .dbgc 保存。[扫描](../src/DBGC.Core/GameScanner.cs)支持取消，已建档游戏按 ID 分组，每批最多 32 个 ID 更新索引和列表。取消保留已完成批次。原有候选确认流程继续使用。操作见 [README](../README.md)。

Windows 10 19045 x64，.NET SDK 10.0.405，Avalonia 12.2.2，Staging 0.83.1 (8888e)。从仓库根目录复测，后面几步用同一个临时库。

~~~powershell
dotnet build -c Debug --no-restore
dotnet test -c Debug --no-build
dotnet run --file scripts/Verify-Stage07.cs
# $lib 取上一条命令最后一行的 Games 路径
dotnet run --no-build --project src/DBGC.Desktop -- --library "$lib"
dotnet run --file scripts/Render-Stage07.cs -- --library "$lib"
$env:DBGC_TEST_96DPI = "1"
dotnet run --file scripts/Render-Stage07.cs -- --library "$lib"
Remove-Item Env:DBGC_TEST_96DPI
~~~

- 最终构建零警告零错误，146 项通过，无失败或跳过。[新增测试](../tests/DBGC.Tests/BrowseTests.cs)覆盖资料重建、组合筛选、非法年份、历史排序、选中保持、资料边界、取消和失效目录重绑。首轮旧库样本的非日期时间值导致读取失败，已修正并保留历史计数。
- [500 条样本](../scripts/Verify-Stage07.cs)最终一次扫描和导入 1051 ms，双人加策略筛出 50 条，再查 sample-500 仅一条，组合操作 5 ms。此为单次本机测量。实窗分别滚动海报墙与列表，看到 229、245 等后续条目。切换列表后重开恢复列表。样本使用标题图，未压测 500 张高分辨率原图。
- 真实游戏使用阶段 06 的临时库。修正海报首次双击只选中问题后，从 FD2 切换并双击 Sea2，KOUKAI2.COM 进入 OPEN.EXE 片头，退出码 0。返回保留 Sea2，显示运行 2 次，打开并关闭 Sea2 运行设置后仍选中。日志 %LOCALAPPDATA%\DBGC\Cache\476b048a580f4b21bb4167d1243cbc72.log。
- [布局检查脚本](../scripts/Render-Stage07.cs)在本机原生 150% 检查最小窗口的[海报墙](stage07/wall-150.png)和[列表](stage07/list-150.png)，另用独立进程的 96 DPI 模式检查[100% 海报墙](stage07/wall-100.png)。未切换系统缩放。未实测物理 100% 显示器、跨屏拔插、macOS 高分屏和外部手册阅读器。待有对应设备时按相同命令核对缩放与恢复位置。阶段 06 的游戏原配 BAT 仍待样本。

暂停在阶段 07。下一步为阶段 08，先复制测试库到新目录并核对游戏重绑、备份恢复与升级失败回滚，之后再做发布。

## 阶段 08 · 2026-12-28 · 便携、回归与发布（部分通过）

Windows 10 19045 x64，.NET SDK 10.0.405，运行时 10.0.16，Staging 0.83.1 (8888e)。Windows 开发机验收通过。未在无开发工具的干净机及 Apple Silicon Mac 上运行，暂不宣布两平台正式发布。

**实现**　[库迁移与备份](../src/DBGC.Core/LibraryPortability.cs)和 [GameLibrary](../src/DBGC.Core/GameLibrary.cs) 将索引升级到 v3。升级前自动备份，事务转换库内绝对路径为 ./ 相对路径，库外保留原位置并按档案 ID 重绑。游戏档案格式未改变。通过游戏库管理可定位 Games、创建 SQLite 一致性快照、恢复到没有 library.db 的目录和查看关于信息。快照不包含游戏目录、.dbgc 或存档。请先在原位置升级再复制整库。程序可解压运行，库和本机设置由用户单独迁移。

[用户图标](../src/DBGC.Desktop/Assets/dbgc.ico) 从仓库根目录移入桌面项目，Windows 程序及窗口使用此资源，Mac ICNS 保留其 256 像素 PNG 图层。根目录 icon.png 未改动。开发构建继续发现本地模拟器，默认发布排除开发模拟器与测试样本。

**命令与证据**　见 [打包脚本](../scripts/package.py)、[回归脚本](../scripts/Verify-Stage08.cs)、[迁移测试](../tests/DBGC.Tests/PortabilityTests.cs)、[使用说明](stage08/README.txt)。根目录实跑如下。

~~~powershell
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
python scripts/package.py --local
dotnet run --file scripts/Verify-Stage08.cs -- --games
~~~

- Debug 与 Release 构建均为零警告、零错误，各 152 项通过。测试注入升级失败，检查回滚、升级前快照恢复、重试，以及恢复拒绝覆盖、损坏备份、库内相对路径、外部 ID 重绑、收藏、历史、模板及参数。
- 初次中文路径实测日志 612e716fbec14b83b9754112b644f53a.log 出现 MOUNT 失败但返回 0。已修复为非 ASCII 根目录使用宿主工作目录挂载当前目录，DOS 内再切换入口子目录。识别该错误时提示挂载失败。导出 CONF 依赖计划中的工作目录。
- 最终脚本从自用 ZIP 解压 Staging，使用项目的 ViewModel 添加“航海 demo/BIN/PLAY.BAT”、收藏、保存 24 MB，重开后读取 DBGC08 标记。从 C 盘备份数据库，向 D 盘新目录恢复并另行复制游戏，确认路径和设置。三次日志依次为 ac4a6cd81aff4f9eb20a2b0830caa0ce、15ec8c19f4364e53bd7c631aa071ddde、9945ac6b97d94757b8e5432495a5f777，位于 %LOCALAPPDATA%\DBGC\Cache，扩展名 .log。
- 另用解压后的 DBGC.exe 打开临时库，确认窗口图标、空库和管理菜单。指定不存在的 DOTNET_ROOT 时实际加载包内 hostfxr、coreclr、e_sqlite3。最终包启动《大航海时代 II》副本 KOUKAI2.COM，8 MB，看到 KOEI 片头，退出码 0。重启打开 D 盘迁移库，运行次数从 3 增至 4，读回 24 和 DBGC08。两次日志 8d7a724124de4795a913bc6cc0cfba66.log、e097bb871ed14b919b73c596c7ec87c9.log。用户原库及游戏原件未用于写入。
- 打包时发现增量构建残留本机路径，已改成独立构建目录。三份 ZIP 通过 CRC、SHA256、依赖和定义文件检查，扫描了当前用户和仓库路径。未随包分发游戏、存档、个人设置或外部音色库。artifacts 下的 ZIP 附 .sha256，另有解压目录。Windows 自用版与外置版 DBGC.exe 哈希一致。Win32 程序和本机 Staging 均无 Authenticode 签名。
- 自用版保留本机 Staging 资源、DLL、插件、LICENSE.txt 和 doc/licenses，仅供本地测试。已核对[上游版本与源码入口](https://github.com/dosbox-staging/dosbox-staging/releases/tag/v0.83.1)，未随附完整对应源码，未完成依赖再分发核验，标准版使用外部模拟器。未对外发布。
- macOS 仅从 Windows 交叉构建。已核对 DBGC.app 的 Info.plist、arm64 Mach-O 头、ICNS、ZIP 可执行位 0755、Avalonia、SQLite 和 JSON。未在 Mac 运行 codesign 或完成发行签名、公证。请在 Mac 上解压原始 ZIP，避免从 Windows 解压目录复制而丢失权限。

**暂停点**　下一步在干净 Windows 和 Apple Silicon Mac 上复测首次打开、添加、保存、重启、迁移、真实游戏、签名与缩放。前期遗留实物手柄、外部音色库和游戏原配 BAT 仍待对应样本。

## 2026-12-29 · Windows 便携版与游戏库试用反馈

程序旁固定 Games/library.db，Data 保存界面布局、模拟器选择、运行配置和日志。不读取用户目录内的旧偏好。随附 Staging 使用便携模式。程序本身不移动外部游戏文件。标题栏改为深色，海报墙与详情使用 3:4 封面，空白加号、拖放、右键操作、单截图、五个图标操作。缩放按列数和卡片尺寸更新并缓存缩略图。全局设置管理模拟器，单游戏入口在编辑资料里选择，设置和确认面板在主窗口中分层显示，Esc 返回。

Windows 实测标题栏、两种设置浮层、Esc、详情与四列切换三列。Release 155 项测试通过，包含图片替换删除、路径和尺寸复用。执行 python scripts/package.py --rid win-x64 --local 和 dotnet run --file scripts/Verify-Stage08.cs，随包模拟器三次运行均通过，含中文路径、重启、存档与异盘恢复。窗口外拖入图片和通过右键实际删除未逐项人工验证，macOS 未测试。

## 阶段 08 试用调整 · 多目录统一游戏库

以本节为准。Data/library.db 统一管理多个来源，默认 Games，可移除。左下角保留全局设置、游戏库管理、关于 DBGC。目录、更新、重建索引、数据库备份恢复在同一浮窗。取消单游戏添加、移除和手动重新关联，详情保留运行、运行设置、编辑、目录四个图标，入口仅在编辑时显示。旧 Games/library.db 不自动导入。

Windows Release 161 项通过，500 款游戏浏览测试通过。临时库界面验证单入口自动收录、多入口选择和详情。重新打包 win-x64-local，Verify-Stage08 三次运行通过，覆盖存档、重启与跨盘恢复。macOS 未复测。

## 单款游戏的 DOS 游戏目录

在运行设置中填写 DOS 相对目录，留空沿用原挂载方式。正式启动、试运行和游戏设置程序共用此映射。目录随游戏档案保存，不随模板或批量覆盖传播。

Windows Release 构建通过，171 项测试通过。将环境变量 `DBGC_TEST_STAGING` 设为 DOSBox Staging 可执行文件的绝对路径后运行 `dotnet test -c Release`，可额外执行单层和多层目录的模拟器读写验证。本次使用 Staging 0.83.1 和临时测试文件，未验证 macOS。
