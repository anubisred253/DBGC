# DBGC · DOSBox Game Center

**1.0 · 简体中文 · Windows x64 / macOS Apple Silicon**

DBGC 是一款离线使用的 DOS 游戏管理器。你可以把分散在不同硬盘上的游戏放到同一面海报墙上，用中文名、别名和标签查找，双击封面启动。每款游戏都能记住自己的启动程序、模拟速度、画面、声卡和输入设置。

DBGC 负责整理收藏、生成配置和启动游戏，实际模拟由 [DOSBox Staging](https://www.dosbox-staging.org/) 完成。公开下载包自带 .NET 运行时，模拟器从官方单独下载。无需编译或注册账号。

**[下载 DBGC 1.0](https://github.com/anubisred253/DBGC/releases/tag/v1.0.0)** · [报告问题](https://github.com/anubisred253/DBGC/issues) · [留言交流](https://github.com/anubisred253/DBGC/discussions)

[快速开始](#快速开始) · [游戏库](#管理游戏库) · [运行设置](#调整运行设置) · [备份与迁移](#备份与迁移) · [常见问题](#常见问题) · [源码与构建](#源码与构建)

## 反馈与交流

DBGC 由作者独立开发和维护，暂不接受外部代码贡献或 Pull Request。

- 在 [Issues](https://github.com/anubisred253/DBGC/issues) 报告问题或提出功能建议。反馈兼容性问题时，请附上操作系统、DBGC 与 DOSBox Staging 版本、游戏名称和复现步骤。
- 在 [Discussions](https://github.com/anubisred253/DBGC/discussions) 留言、提问或分享配置经验。

请勿上传游戏本体、存档或密钥。粘贴日志或截图前，请先遮挡用户名和个人目录。

## 快速开始

### 1. 选择平台并完整解压

| DBGC 压缩包 | DOSBox Staging 0.83.1 | 启动方式 |
| --- | --- | --- |
| [Windows x64](https://github.com/anubisred253/DBGC/releases/download/v1.0.0/DBGC-win-x64-external.zip) | [官方 Windows ZIP](https://github.com/dosbox-staging/dosbox-staging/releases/download/v0.83.1/dosbox-staging-windows-x64-v0.83.1.zip) | 打开 `DBGC.exe` |
| [Apple Silicon Mac](https://github.com/anubisred253/DBGC/releases/download/v1.0.0/DBGC-osx-arm64-external.zip) | [官方 Mac DMG](https://github.com/dosbox-staging/dosbox-staging/releases/download/v0.83.1/dosbox-staging-macOS-v0.83.1.dmg) | 打开 `DBGC.app` |

下载同一行的两个文件。首次启动前按下面的方式放好模拟器，DBGC 就能自动识别。

- **Windows**　在 `DBGC.exe` 旁创建 `Emulators/Staging`，将模拟器 ZIP 内含 `dosbox.exe` 的目录中的全部内容放入其中。确认路径为 `Emulators/Staging/dosbox.exe`。
- **Mac**　在 `DBGC.app` 旁创建 `Emulators/Staging`，打开 DMG，将整个 `DOSBox Staging.app` 拖入该目录，随后推出镜像。

将全部文件解压到自己有写入权限的目录。首次运行时，DBGC 在程序旁创建 `Games` 和 `Data`。在 Mac 上，Finder 会把 `DBGC.app` 显示为一个应用，游戏和数据放在它旁边。

> Windows 版已在 Windows 10 x64 上测试。Mac 版为交叉构建，尚未完成真机验收、开发者签名和公证。DBGC 的 Mac 包仅面向 Apple Silicon。

### 2. 放入游戏

请自备已解压、能从本地目录直接运行的 DOS 游戏。每款游戏放在一个独立的子目录，保留其原有文件结构。DBGC 1.0 不负责下载、安装、解压游戏或挂载光盘镜像。

~~~text
Games/
├── sea2/
│   ├── KOUKAI2.COM
│   └── …其他游戏文件
└── fd2/
    ├── FD2.EXE
    ├── SETSOUND.EXE
    └── …其他游戏文件
~~~

游戏已经整理在其他硬盘上时，直接把包含这些游戏的**父目录**添加为来源即可，无需搬到 `Games`。

### 3. 更新、选入口、开始玩

1. 打开左下角的 **游戏库管理**。默认来源为 `Games`。如需使用其他位置，点 **添加目录**。
2. 点 **更新游戏库**。已有档案按游戏 ID 识别。新游戏只有一个入口时自动建档，多个入口时选择要启动的 EXE、COM 或 BAT，再点 **确认入口**。不确定时可跳过剩余项目，以后再更新。
3. 以 `fd2` 为例，选 `FD2.EXE` 启动游戏。`SETSOUND.EXE` 用来设置声音，可在运行设置中单独运行。若游戏要求先执行初始化脚本，请选游戏随附的启动 BAT。
4. 关闭浮窗，双击海报或列表行启动。第一次确认能正常运行后，在游戏内保存，退出再打开同一款游戏读档。

更新游戏库会为新收录的游戏写入 `.dbgc/game.json`，不会运行候选程序。**只运行可信游戏，并在试运行前备份重要存档。**

## 管理游戏库

### 一个库，多个来源

所有来源共用搜索、标签、收藏、最近运行和设置模板。来源应互不重叠，不能同时添加一个目录和它的子目录。可以移除默认来源，之后点 **使用默认目录** 加回。

| 想做的事 | 操作及结果 |
| --- | --- |
| 新增游戏 | 把完整游戏文件夹放入任一来源，再点 **更新游戏库**。直接放在来源根部的散装程序不会收录 |
| 移动或改名 | 连同隐藏的 `.dbgc` 一起移动，再更新。原位置和新位置都可读取时，DBGC 可以按 ID 找回游戏 |
| 让一款游戏退出海报墙 | 将它移出所有来源，保持原来源在线，再更新。界面不提供单款游戏删除操作 |
| 停用一整个目录 | 在 **游戏库管理** 里点 **移除目录**。磁盘文件、存档、收藏和运行历史保留 |
| 移动硬盘暂时未连接 | 离线来源保留索引，重新连接后更新即可。不要为同一游戏反复创建副本 |
| 资料已存在但索引需要修复 | 点 **重建索引**，从可用来源的 `.dbgc` 重新读取。发现没有档案的新游戏仍需 **更新游戏库** |

### 浏览与编辑

- **找游戏**　左侧切换全部游戏、我的收藏或最近运行，配合标签和类型筛选。按 `Ctrl+F` 搜索名称、别名、简介、厂商、年份或标签。可按名称、最近运行、发行年份或运行次数排序。
- **切换视图**　海报墙可用右下角滑块调整大小。紧凑列表支持拖动名称列分隔线。正常关闭后保留视图、排序、列宽、海报大小及窗口布局。
- **操作游戏**　单击查看详情，双击启动。游戏区域获得焦点后可用方向键选择、回车运行。详情区四个图标依次为运行游戏、运行设置、编辑资料、打开目录。`Esc` 逐层关闭浮窗。
- **改资料或入口**　在 **编辑资料** 中修改名称、别名、年份、发行商、类型、标签、简介和启动文件。保存档案后生效。启动文件须在当前游戏目录内。
- **海报和截图**　将 JPG 或 PNG 拖到封面或截图位置，也可点击添加。空白加号代表尚未设置图片。海报墙和详情使用 3∶4 裁切，详情保留一张截图。右键可更换或删除导入的副本，原始图片保留。

## 调整运行设置

只想调整一款游戏时，从详情进入 **运行设置**。希望多款游戏共享同一套参数时，使用模板。希望改变整个库的基础配置时，进入左下角 **全局设置**。

### 参数从哪里来

从低到高依次为 **默认值 → 全局设置 → 一个绑定模板 → 单游戏覆盖 → 本次试运行**。同一个参数取优先级最高的显式值，明确关闭某项也算覆盖。

例如，全局内存为 16 MB，模板设为 32 MB，某款游戏单独设为 24 MB。这款游戏使用 24 MB。点该字段的 **恢复继承** 并保存，就回到模板的 32 MB。**本页恢复继承** 作用于当前分类或搜索结果，保留模板绑定。

1. 按分类浏览，或按中文名、原生参数键名搜索。查看字段来源和右侧 CONF 预览，核对哪些值会生效。
2. 点 **试运行** 使用当前草稿。退出后临时配置失效，草稿仍在，便于继续调整。试运行不计入游玩记录，但游戏仍可能改写真实存档。
3. 满意后点 **保存设置**。**导出 CONF** 可保存当前机器上的配置供排查问题，换机时请迁移档案和数据库。

### 模板与批量设置

- 初始模板“默认”不指定速度。“较慢”“适中”“较快”分别以 1500、6000、12000 cycles/ms 作为调试起点。在游戏的运行设置中选择模板并保存即可绑定。
- 模板可以新建、复制、编辑或删除。修改前查看影响范围。删除时可解除绑定、改绑其他模板，或把需要的值写入游戏自己的覆盖项。
- **从游戏复制** 将另一款游戏受支持的有效覆盖载入当前草稿，保留当前游戏的入口、资料和模板绑定。
- **批量应用覆盖** 只把草稿中的显式设置写入选中的其他游戏。先检查逐款差异再确认。当前游戏的草稿仍需单独保存。

### 常用调试方法

| 遇到的问题 | 建议先试 |
| --- | --- |
| 游戏跑得太快 | 逐步降低 CPU 实模式速度。DOS/4G 等保护模式程序可单独调整保护模式速度，`auto` 会沿用实模式速度 |
| 游戏报告内存不足 | 先看游戏要求，再调整模拟内存、XMS、EMS、UMB。不同游戏对扩展内存的要求不同 |
| 画面比例异常或发虚 | 320×200 游戏先试 `auto`。`square-pixels` 保留方形像素，`stretch` 拉伸填充。选择 OpenGL 后可尝试 `sharp` 或 `crt-auto` |
| 换屏幕后无法全屏 | 检查屏幕编号、输出后端、窗口尺寸和帧同步。屏幕编号从 0 开始，换机可先恢复继承 |
| 有音乐但没有音效 | 在 **运行设置 → 运行游戏设置程序** 中打开游戏自带的 SETUP 或 SETSOUND。分别核对数字音效和 MIDI 音乐，确认游戏与模拟器声卡参数一致 |
| 键盘、鼠标或手柄不合适 | 检查键盘布局、鼠标灵敏度、手柄模式和映射器。为单款游戏保存专用映射，换设备后重新核对 |

以 Sound Blaster 16 为例，若模拟器使用端口 `220h`、IRQ `7`、低位 DMA `1`、高位 DMA `5`，游戏内部也应按同一组值设置。不同游戏可以使用不同参数。

进一步阅读 [显示、缩放与 CRT](docs/stage05a/README.md) · [CPU 与内存](docs/stage05b/README.md) · [声卡、MIDI 与输入设备](docs/stage05c/README.md) · [参数矩阵](docs/parameter-matrix.md)

## 目录结构与数据归属

下面展示内置版的主要文件。Windows 与 Mac 各有一个启动项和一套对应的模拟器。`sea2` 仅为目录示例。

~~~text
DBGC/
├── DBGC.exe 或 DBGC.app
├── Emulators/
│   └── Staging/
│       └── dosbox.exe 或 DOSBox Staging.app
├── Games/                        默认来源，可换成其他目录
│   └── sea2/
│       ├── KOUKAI2.COM
│       ├── …游戏文件和游戏自身的存档
│       └── .dbgc/
│           ├── game.json         资料、游戏 ID、入口、单游戏参数
│           ├── sea2-poster.jpg   可选海报
│           └── screenshots/
│               └── sea2-001.png  可选截图
└── Data/
    ├── library.db                SQLite 游戏库
    ├── machine.json              本机模拟器选择
    ├── layout.json               窗口与浏览偏好
    └── Cache/                    运行配置和日志
~~~

**游戏资料跟着游戏走。** `.dbgc/game.json` 使用 UTF-8 JSON，`entry` 相对于游戏根目录，`poster` 相对于 `.dbgc`，路径分隔符使用 `/`。单游戏显式参数保存在 `overrides`。导入图片以游戏目录名作为前缀，重名时加序号。目录改名后无需手工修改图片名。

**收藏和共享设置跟着库走。** `Data/library.db` 保存来源列表、可重建的索引、收藏、运行历史、全局参数、模板和绑定。程序目录内的路径相对保存，外部来源使用绝对路径。仅复制游戏文件夹可以恢复单游戏资料，无法还原原库的模板或收藏。

## 备份与迁移

| 目标 | 操作 |
| --- | --- |
| 备份一款游戏 | 退出游戏，复制整个游戏目录，包含隐藏的 `.dbgc` 和存档。在目标来源中放好后点 **更新游戏库** |
| 备份库的设置和记录 | 在 **游戏库管理 → 备份数据库** 中选择保存目录。另行备份游戏目录，数据库备份不含游戏、图片和存档 |
| 恢复数据库 | 选择 **恢复数据库**，打开相应的 `.bak` 文件并确认。DBGC 会先备份当前数据库，再用备份替换当前库。核对来源目录后再更新 |
| 同平台整库搬家 | 退出 DBGC 和模拟器，复制整个程序目录。外部来源需单独迁移。路径已改变时移除旧来源、添加新来源，再更新 |
| 跨平台迁移 | 解压目标平台的程序包，保留对应平台的模拟器。复制游戏目录与库备份，恢复后核对外部路径、屏幕编号、音频设备和映射 |
| 升级程序 | 先备份 `Data`、`Games` 和外部来源。将新版解压到新目录，退出旧版后迁入数据和游戏，再检查启动和读档 |

**重建索引不能替代备份。** 如果丢失 `library.db`，仍可从游戏目录恢复资料和单游戏参数，但原库的收藏、历史、模板与绑定需要数据库备份才能找回。早期测试版的 `Games/library.db` 不会自动导入。

## 常见问题

**更新后为什么没有游戏？**

确认添加的是包含各款游戏的父目录，游戏已经解压，目录内存在 EXE、COM 或 BAT，游戏目录允许写入。若看到重复 ID 提示，检查是否把含有同一份 `.dbgc` 的两个副本都放进了来源。

**为什么能找到游戏，却无法启动？**

先到 **编辑资料** 核对入口。游戏根目录支持中文，根目录以下的子目录和文件名请使用 DOS 8.3 短名，例如 `BIN/PLAY.BAT`。入口不能通过符号链接跳到其他位置。默认情况下，DBGC 把游戏根目录挂载为 C 盘，再进入入口所在目录执行程序。

**源码版**　如果游戏提示找不到 `C:\DRA4\UNIT.DAT`，而 `UNIT.DAT` 就在游戏根目录，请打开这款游戏的 **运行设置 → DOS 游戏目录**，填写 `DRA4` 并保存。也可填写多层目录，如 `KOEI\SEA2`。留空可恢复默认挂载方式。

该设置随游戏保存在 `.dbgc/game.json`。DBGC 在运行时临时映射目录，无需移动文件，也不会挂载整个游戏库。写入映射目录的存档会保存在原游戏目录。Windows 需要本地游戏目录和支持目录联接的缓存盘（如 NTFS）。

**找不到 DOSBox Staging 怎么办？**

按快速开始放好 `Emulators` 后，在 **全局设置** 中点 **使用内置**。若模拟器已安装在别处，点 **选择模拟器**，Windows 选择 `dosbox.exe`，Mac 选择 `DOSBox Staging.app/Contents/MacOS/dosbox`。

**怎么找存档和运行日志？**

存档由游戏自己管理，点击详情的文件夹图标检查游戏目录。请在游戏内完成保存后正常退出。启动失败时从 **全局设置 → 运行日志** 查看实际启动参数和模拟器输出。模拟器退出码无法单独说明游戏是否正常完成了存档。

## 源码与构建

### 项目结构

| 位置 | 职责 |
| --- | --- |
| [src/DBGC.Desktop](src/DBGC.Desktop) | C#、Avalonia 12、CommunityToolkit.Mvvm 实现桌面窗口、海报墙、资料编辑、设置浮窗和启动交互 |
| [src/DBGC.Core](src/DBGC.Core) | .NET 10 核心库，负责游戏发现、档案读写、SQLite 索引、配置合并、路径校验和模拟器进程 |
| [schemas/staging/0.83.json](schemas/staging/0.83.json) | 参数类型、默认值、范围、可见性、依赖和冲突规则，供设置界面、校验与 CONF 输出共用 |
| [tests/DBGC.Tests](tests/DBGC.Tests) | 自动化测试，覆盖档案、库管理、配置、启动和便携路径等行为 |
| [scripts](scripts) | 打包、运行样本、模拟器回读与回归验证 |
| [docs](docs) | 参数说明、专题实测和[开发验收记录](docs/progress.md) |
| `local/`、`artifacts/` | 本机准备的模拟器及工具、生成的压缩包和校验文件，均不纳入 Git |

启动时先重新读取档案，校验入口和路径，再按配置优先级生成启动计划。DBGC 将当前机器所需的参数和 `[autoexec]` 写入临时 CONF，调用 Staging 时使用 `--noprimaryconf --nolocalconf --conf`，避免其他配置文件干扰。未知的档案扩展字段会保留，当前定义不支持的覆盖值不会写入运行配置。

### 本地开发

安装 .NET 10 SDK，在仓库根目录执行以下命令。普通编译和单元测试无需准备两个平台的模拟器。

~~~sh
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet run --project src/DBGC.Desktop
~~~

Windows 开发构建会把 `local/Emulators/Staging/` 复制到输出目录。也可以在全局设置选择外部程序。需要隔离测试数据时，用 `dotnet run --project src/DBGC.Desktop -- --library "D:\TestLibrary"` 指定专用测试目录，避免指向日常库。

### 生成便携包

使用 Python 3.12 或更新版本运行 [scripts/package.py](scripts/package.py)。打包内置版需要准备两个平台的 [DOSBox Staging 0.83.1](https://github.com/dosbox-staging/dosbox-staging/releases/tag/v0.83.1) 文件。只打一个平台时只需准备对应文件。

1. **Windows**　将完整的解压版放到 `local/Emulators/Staging/`，确保该目录直接包含 `dosbox.exe`、DLL、`resources`、`doc` 和许可文件。
2. **Mac**　将官方 DMG 放到 `local/Emulators/Staging-Mac/dosbox-staging-macOS-v0.83.1.dmg`。脚本会校验 SHA-256 并提取完整的模拟器应用。Windows 构建机需支持 APFS 的完整版 7-Zip，安装到默认目录、加入 PATH，或将 `7z.exe` 和 `7z.dll` 放入 `local/tools/7zip/`。macOS 构建机使用 `hdiutil` 只读挂载。

~~~sh
# 一次生成 Windows x64 和 macOS Apple Silicon 两个内置版
python scripts/package.py

# 仅生成指定平台
python scripts/package.py --rid win-x64
python scripts/package.py --rid osx-arm64

# 生成不含模拟器的两个版本
python scripts/package.py --external
~~~

输出位于 `artifacts/`，每个 ZIP 附带 `.sha256` 校验文件。`--local` 为内置包追加 `-local` 后缀。Windows 下可执行 `dotnet run --file scripts/Verify-Stage08.cs`，用默认 Windows 包验证临时游戏、配置、存档和数据库恢复。验证 `-local` 包时追加 `-- --local`。

### 发布注意事项

游戏和存档由玩家自行准备，打包脚本不收录个人游戏库。内置模拟器包供本地验证。对外分发前请核对 DOSBox Staging 及其依赖的许可、版权声明和对应源码提供要求。Mac 版还需要在真机验证启动、读写和退出流程，并完成签名与公证。
