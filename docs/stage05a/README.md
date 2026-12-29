# 05A · 显示验证

Windows 10 x64，DOSBox Staging 0.83.1 (8888e)，Intel OpenGL 3.3。测试卡由 [Verify-Stage05A.cs](../../scripts/Verify-Stage05A.cs) 在临时目录中生成。DOS 程序将 320×200 测试图写入 VGA 模式 13h，外圈按 4:3 校正后的比例设计。相同的源画面便于比较像素形状、扫描线与色彩。

## 覆盖与限制

| 分类 | 主要内容 | 依据和限制 |
|---|---|---|
| 窗口与屏幕 | 输出后端、显示器、启动全屏、全屏模式、窗口尺寸位置、边框、透明度、帧呈现和同步 | [官方手册](https://www.dosbox-staging.org/0.83/manual/graphics/display-and-window/)。forced-borderless 仅 Windows 可选。未连接第二块屏幕。 |
| 比例与缩放 | aspect、integer_scaling、viewport | [比例和视口](https://www.dosbox-staging.org/0.83/manual/graphics/rendering/aspect-ratios-and-scaling/)。桌面百分比 1–100，relative 两轴各 20–300。固定尺寸用正整数和小写 x。 |
| 着色器与 CRT | 着色器、去隔行、消除抖色、色彩空间、图像调整、CRT 色彩 | [着色器](https://www.dosbox-staging.org/0.83/manual/graphics/rendering/shaders/)及本机 --list-shaders。提供内置名称，不执行用户目录中的任意着色器路径。 |
| 图像微调 | 亮度、对比度、数字对比度、伽马、黑电平、饱和度、色温和亮度保留、RGB 增益 | [色彩与图像调整](https://www.dosbox-staging.org/0.83/manual/graphics/rendering/colour-and-image-adjustments/)。非 OpenGL 或关闭图像调整时跳过这些值。 |

[参数矩阵](../parameter-matrix.md)逐项列出键名。30 个显示键在以下五套配置中至少传入一次。传参和日志验证不等于每个选项都做过独立视觉或硬件测量。自定义 GLSL 文件、标题栏字符串、强制选择 SDL 底层驱动以及专用显卡模拟不在本次控件内。

## 真实进程与日志

以下配置是从启动计划生成的 CONF 摘出，去掉测试专用的临时截图目录，使用 <GAME_ROOT> 代替绝对路径。日志摘录显示、渲染及截图信息，用 <TEMP> 代替测试目录。每组卡片程序均退出 0。

| 测试 | 观察 | 证据 |
|---|---|---|
| 方形像素 | 960×720 窗口，nearest，320×200 放大至 960×600。渲染截图显示横向椭圆。 | [CONF](square.conf) · [日志](square.log.txt) · [截图](square.png) |
| 比例校正 | 相同窗口，sharp，像素比例 5:6，绘制至 960×720。 | [CONF](corrected.conf) · [日志](corrected.log.txt) · [截图](corrected.png) |
| 自适应 CRT | 文本模式使用 sharp，进入 13h 后切换到 crt/crt-hyllian:arcade-1080p，画面 933×700。 | [CONF](crt.conf) · [日志](crt.log.txt) · [截图](crt.png) |
| 全屏与后端切换 | fullscreen=on，texturenb，80% 视口上限 1536×864，垂直整数缩放输出 1067×800。无冲突着色器、亮度或 vsync 键。 | [CONF](fullscreen.conf) · [日志](fullscreen.log.txt) · [截图](fullscreen.png) |
| 调色与同步 | catmull-rom、相对视口 100% × 90%，输出 1067×720。60 Hz 主机同步，轻度去隔行，抖色消除强度 35。 | [CONF](color.conf) · [日志](color.log.txt) |

四张原始 PNG 的尺寸与对应日志一致。方形像素下测试环呈横向椭圆，校正后恢复为圆形。CRT 图中彩条和灰阶区可见水平扫描线，边缘变柔和。全屏配置下切换到 Direct3D 纹理输出，测试环仍为圆形，四角标记齐全，扫描线消失。

Staging 在初始化时会记录窗口模式的尺寸偏好，即使设置为全屏也可能出现这行日志。见 [0.83.1 窗口初始化源码](https://github.com/dosbox-staging/dosbox-staging/blob/v0.83.1/src/gui/sdl_gui.cpp#L1554)。仅凭此行不能判定最终窗口边界。

## 复测

从项目根目录运行：

```powershell
dotnet run --file scripts/Verify-Stage05A.cs
dotnet run --file scripts/Verify-Stage05A.cs -- --screenshots
```

第一条自动运行五组。第二条交互运行前四组，每张彩色测试图出现后按 Alt+F5 一次，程序检测到 PNG 后自动打开下一组。截图没有弹窗。按 Enter 可以退出当前卡片，未生成截图时该轮判失败。默认使用 local/Emulators/Staging/dosbox.exe。每次运行均创建独立临时目录，包含各次原始 CONF、日志和样本。渲染截图使用 Staging 本身的功能，包含后处理效果，不包含窗口边框。参见 [截图说明](https://www.dosbox-staging.org/0.83/manual/using-dosbox-staging/capture/)。
