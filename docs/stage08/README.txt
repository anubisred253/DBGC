DBGC · DOSBox Game Center  |  1.1
https://github.com/anubisred253/DBGC

DBGC 自有代码采用 Mozilla Public License 2.0，详见随附的 LICENSE 和 NOTICE。
本版对应源码 https://github.com/anubisred253/DBGC/tree/v1.1.0
第三方组件的许可信息见 Notices 目录。

启动与使用
1. 完整解压，Windows 打开 DBGC.exe，Mac 打开 DBGC.app。
   自包含包带有 .NET 运行时。请保留全部文件。
2. 公开版（-external）请另行下载 DOSBox Staging 0.83.1，见项目首页。
   Windows 将整个模拟器目录放到 DBGC.exe 旁的 Emulators/Staging 下，
   确认 Emulators/Staging/dosbox.exe 存在。Mac 将 DOSBox Staging.app
   放入 DBGC.app 旁的 Emulators/Staging。自用内置版可跳过此步。
   Mac 请将 DBGC.app 与 Emulators 一起放在可写目录中。外置版请在“全局设置”中
   选择自己安装的 Staging 主程序，选择后生效。Mac 可选择应用包内
   Contents/MacOS 下的可执行程序路径。
3. 每款游戏放在 Games 的独立子目录中。在左下角“游戏库管理”点“更新游戏库”。
   可添加其他父目录或移除默认目录。单入口自动收录，多个入口时选择启动程序。
   子目录和入口请使用英文 DOS 8.3 短文件名。只运行可信程序。
4. 在“编辑资料”修改入口、标签和海报，在“运行设置”调整参数并保存。若游戏要求固定路径（如 C:\DRA4），在“DOS 游戏目录”填 DRA4，留空使用根目录。
   双击封面或列表行启动，游戏内存读档。试运行也可能写回存档。
   退出码只反映模拟器状态，“全局设置”可打开日志。

便携目录与备份
• 解压至可写目录。Games、Data 位于 DBGC.exe 旁，Mac 在 DBGC.app 旁。
  Data/library.db 保存统一索引、目录列表、收藏和历史。旧 Games/library.db 不会自动导入。
• 退出程序后复制整个程序目录即可携带内置目录中的游戏。外部目录需单独复制。
  移动游戏请带上 .dbgc，再更新游戏库。移除来源不会删除文件。
• 游戏库管理内可备份和恢复数据库。恢复会替换当前数据库，替换前自动备份。
  数据库不含游戏、.dbgc 和存档，请另外备份。重建索引只读取已有档案。
• 拖放图片到游戏封面即可换海报。右键可删除海报或唯一的截图。
  单游戏设置点击滑杆图标，修改启动文件点击铅笔。Esc 逐层关闭浮层。

兼容性
Windows 10 x64 与 Staging 0.83.1 为开发环境。未安装 .NET 的干净机待测。
macOS arm64 为交叉构建，尚未真机验收。没有发行签名，Mac 版未公证。
两款测试游戏不随包分发。原配 BAT、实体手柄和外部音色资源仍待补测。
内置模拟器版仅供本地验证，请勿转发。Windows 模拟器许可见
Emulators/Staging/LICENSE.txt、doc/licenses。Mac 模拟器许可见
Emulators/Staging/DOSBox Staging.app/Contents/SharedSupport/LICENSE。
对应版本与源码入口
https://github.com/dosbox-staging/dosbox-staging/releases/tag/v0.83.1
再分发前需核对完整对应源码、依赖和发行条件。
