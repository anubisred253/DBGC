# DOSBox Staging 0.83 参数矩阵

本次基线为 Windows x64、Staging 0.83.1 (8888e)。90 项正式定义用于 0.83.x，目标包括 Windows x64 和 macOS Apple Silicon。表内实测只适用于 Windows x64。其他平台及补丁版本需复核。[阶段 05A 显示验证与配置](stage05a/README.md)。

[阶段 05B 参数覆盖、两款游戏的 CONF 与实测结果](stage05b/README.md)。

[阶段 05C 声音与输入设置、CONF、回读和验收记录](stage05c/README.md)。

## 已核对的控件

| 节与键 | JSON 类型 | 原生默认值 | 接受值及输出 | 技术依据 | 结果 |
|---|---|---|---|---|---|
| sdl.fullscreen | 布尔 | off | true → on，false → off | [显示](https://www.dosbox-staging.org/0.83/manual/graphics/display-and-window/) | 正式，实跑 on 和 off |
| cpu.cpu_cycles | 整数或字符串 | 3000 | 50–2000000 或 max，实模式速度 | [CPU](https://www.dosbox-staging.org/0.83/manual/system/cpu/) | 正式，实跑 12000 |
| dosbox.memsize | 整数 | 16 | 1–3072 MB | [内存](https://www.dosbox-staging.org/0.83/manual/system/memory/)，[范围](https://github.com/dosbox-staging/dosbox-staging/blob/v0.83.1/src/hardware/memory.cpp)，[PCI 起址](https://github.com/dosbox-staging/dosbox-staging/blob/v0.83.1/src/hardware/pci_bus.h) | 正式，实跑 24 |
| sblaster.sbtype | 字符串枚举 | sb16 | gb、sb1、sb2、sbpro1、sbpro2、sb16、ess、none、off | [Sound Blaster](https://www.dosbox-staging.org/0.83/manual/sound/sound-devices/sound-blaster/) | 正式，实跑 sbpro2 |
| dos.xms | 布尔 | on | true → on，false → off | [XMS](https://www.dosbox-staging.org/0.83/manual/system/memory/) | 05B 实跑 on 和 off |

内存上限由 0.83.1 的 PciMemoryBase 除以 1 MiB 得到。大内存可能引发兼容性警告。速度 max 也可能影响流畅度。边界测试仅校验输入，未在模拟器中逐一分配极限内存。

## 参考文件与测试依据

用完整 Windows 发行包生成参考文件。CONFIG 的目标参数是宿主路径。PowerShell 示例中使用不含空格的临时路径。

```powershell
$exe = (Resolve-Path local/Emulators/Staging/dosbox.exe).Path
$r = Join-Path $env:TEMP 'DBGC03-4ea136a0'
& $exe --noprimaryconf --nolocalconf -c "mount c $r" -c 'c:' -c "config -writeconf $r\clean.conf" -c "config /? > help.txt" -c 'exit'
```

下面所有条目来源为本机隔离生成的 clean.conf，默认列与同版本初始 dosbox-staging.conf 交叉核对。运行中的 window_size、nosound、mididevice 分别被解析或回退为 1067x800、on、none，表中保留初始值。未实现行的类型是参考值在 CONF 中的文本形态，不能据此推断合法范围、全部可选项或跨平台支持。待核对参数不会生成控件。[autoexec] 由启动计划生成，不计入原生键。

## 全量清单 · 193 个键

| 节 | 键 | 类型或值形态 | 参考默认 | 实现和测试 |
|---|---|---|---|---|
| sdl | output | choice | opengl | 05A 实跑传参 |
| sdl | texture_renderer | 文本值 | auto | 未实现，待核对 |
| sdl | display | integer | 0 | 05A 实跑传参 |
| sdl | fullscreen | boolean | off | 05A 实跑传参 |
| sdl | fullscreen_mode | choice | standard | 05A 实跑传参 |
| sdl | window_size | text | default | 05A 实跑传参 |
| sdl | window_position | text | auto | 05A 实跑传参 |
| sdl | window_decorations | boolean | on | 05A 实跑传参 |
| sdl | window_titlebar | 文本值 | program=name dosbox=auto cycles=on mouse=full | 未实现，待核对 |
| sdl | window_transparency | integer | 0 | 05A 实跑传参 |
| sdl | vsync | choice | off | 05A 实跑传参 |
| sdl | presentation_mode | choice | auto | 05A 实跑传参 |
| sdl | mute_when_inactive | 开关值 | off | 未实现，待核对 |
| sdl | pause_when_inactive | 开关值 | off | 未实现，待核对 |
| sdl | keyboard_capture | 开关值 | off | 05C 回读 |
| sdl | mapperfile | 游戏资源 | mapper-sdl2-0.83.1.map | 05C 回读 |
| sdl | screensaver | 文本值 | auto | 未实现，待核对 |
| dosbox | language | 文本值 | en | 未实现，待核对 |
| dosbox | machine | 文本值 | svga_s3 | 未实现，待核对 |
| dosbox | memsize | 整数值 | 16 | 05B 双游戏实测回读 |
| dosbox | mcb_fault_strategy | 文本值 | repair | 未实现，待核对 |
| dosbox | vmemsize | 文本值 | auto | 未实现，待核对 |
| dosbox | vmem_delay | 开关值 | off | 未实现，待核对 |
| dosbox | dos_rate | 文本值 | default | 未实现，待核对 |
| dosbox | vesa_modes | 文本值 | compatible | 未实现，待核对 |
| dosbox | vga_8dot_font | 开关值 | off | 未实现，待核对 |
| dosbox | autoexec_section | 文本值 | join | 未实现，待核对 |
| dosbox | automount | 开关值 | on | 未实现，待核对 |
| dosbox | startup_verbosity | 文本值 | auto | 未实现，待核对 |
| dosbox | allow_write_protected_files | 开关值 | on | 未实现，待核对 |
| dosbox | shell_config_shortcuts | 开关值 | on | 未实现，待核对 |
| dosbox | hard_disk_speed | 文本值 | maximum | 未实现，待核对 |
| dosbox | floppy_disk_speed | 文本值 | maximum | 未实现，待核对 |
| render | shader | choice | crt-auto | 05A 实跑传参 |
| render | aspect | choice | auto | 05A 实跑传参 |
| render | integer_scaling | choice | auto | 05A 实跑传参 |
| render | viewport | text | fit | 05A 实跑传参 |
| render | monochrome_palette | 文本值 | amber | 未实现，待核对 |
| render | cga_colors | 文本值 | default | 未实现，待核对 |
| render | color_space | choice | srgb | 05A 实跑传参 |
| render | image_adjustments | boolean | on | 05A 实跑传参 |
| render | crt_color_profile | choice | auto | 05A 实跑传参 |
| render | brightness | integer | 45 | 05A 实跑传参 |
| render | contrast | integer | 65 | 05A 实跑传参 |
| render | gamma | integer | 0 | 05A 实跑传参 |
| render | digital_contrast | integer | 0 | 05A 实跑传参 |
| render | black_level | choiceOrInteger | auto | 05A 实跑传参 |
| render | saturation | integer | 0 | 05A 实跑传参 |
| render | color_temperature | choiceOrInteger | auto | 05A 实跑传参 |
| render | color_temperature_luma_preserve | integer | 0 | 05A 实跑传参 |
| render | red_gain | integer | 100 | 05A 实跑传参 |
| render | green_gain | integer | 100 | 05A 实跑传参 |
| render | blue_gain | integer | 100 | 05A 实跑传参 |
| render | deinterlacing | choice | off | 05A 实跑传参 |
| render | dedithering | choiceOrInteger | off | 05A 实跑传参 |
| composite | composite | 文本值 | auto | 未实现，待核对 |
| composite | era | 文本值 | auto | 未实现，待核对 |
| composite | hue | 整数值 | 0 | 未实现，待核对 |
| composite | convergence | 整数值 | 0 | 未实现，待核对 |
| cpu | core | 枚举 | auto | 05B 双游戏实测回读 |
| cpu | cputype | 枚举 | auto | 05B 双游戏实测回读 |
| cpu | cpu_cycles | 枚举或整数 | 3000 | 05B 双游戏实测回读 |
| cpu | cpu_cycles_protected | 枚举或整数 | 60000 | 05B 双游戏实测回读 |
| cpu | cpu_throttle | 开关值 | off | 05B 双游戏实测回读 |
| cpu | cycleup | 整数值 | 10 | 05B 双游戏实测回读 |
| cpu | cycledown | 整数值 | 20 | 05B 双游戏实测回读 |
| cpu | cpu_idle | 开关值 | on | 05B 双游戏实测回读 |
| voodoo | voodoo | 开关值 | on | 未实现，待核对 |
| voodoo | voodoo_memsize | 整数值 | 4 | 未实现，待核对 |
| voodoo | voodoo_threads | 文本值 | auto | 未实现，待核对 |
| voodoo | voodoo_bilinear_filtering | 开关值 | on | 未实现，待核对 |
| capture | capture_dir | 文本值 | capture | 未实现，待核对 |
| capture | default_image_capture_formats | 文本值 | upscaled | 未实现，待核对 |
| mouse | mouse_capture | 枚举 | onclick | 05C 回读 |
| mouse | mouse_middle_release | 开关值 | on | 05C 回读 |
| mouse | mouse_multi_display_aware | 开关值 | on | 05C 回读 |
| mouse | mouse_sensitivity | 整数值 | 100 | 05C 回读 |
| mouse | mouse_raw_input | 开关值 | on | 05C 回读 |
| mouse | builtin_dos_mouse_driver | 枚举 | on | 05C 回读 |
| mouse | builtin_dos_mouse_driver_model | 枚举 | 2button | 05C 回读 |
| mouse | builtin_dos_mouse_driver_move_threshold | 整数值 | 1 | 05C 回读 |
| mouse | builtin_dos_mouse_driver_options | 文本值 | 空 | 未实现，待核对 |
| mouse | ps2_mouse_model | 文本值 | explorer | 未实现，待核对 |
| mouse | com_mouse_model | 文本值 | wheel+msm | 未实现，待核对 |
| mouse | vmware_mouse | 开关值 | on | 未实现，待核对 |
| mouse | virtualbox_mouse | 开关值 | on | 未实现，待核对 |
| mixer | nosound | 开关值 | off | 05C 回读 |
| mixer | rate | 整数值 | 48000 | 05C 回读 |
| mixer | blocksize | 整数值 | 1024 | 05C 回读 |
| mixer | prebuffer | 整数值 | 25 | 05C 回读 |
| mixer | negotiate | 开关值 | off | 05C 回读 |
| mixer | compressor | 开关值 | on | 05C 回读 |
| mixer | crossfeed | 枚举 | off | 05C 回读 |
| mixer | reverb | 枚举 | off | 05C 回读 |
| mixer | chorus | 枚举 | off | 05C 回读 |
| mixer | denoiser | 开关值 | on | 05C 回读 |
| mt32 | model | 文本值 | auto | 未实现，待核对 |
| mt32 | romdir | 文本值 | 空 | 未实现，待核对 |
| mt32 | mt32_filter | 开关值 | off | 未实现，待核对 |
| fluidsynth | soundfont | 游戏资源 | default.sf2 | 05C 缺音色库，未实听 |
| fluidsynth | soundfont_dir | 文本值 | 空 | 未实现，待核对 |
| fluidsynth | soundfont_volume | 整数值 | 100 | 05C 缺音色库，未实听 |
| fluidsynth | fsynth_chorus | 枚举 | auto | 05C 缺音色库，未实听 |
| fluidsynth | fsynth_reverb | 枚举 | auto | 05C 缺音色库，未实听 |
| fluidsynth | fsynth_filter | 开关值 | off | 未实现，待核对 |
| soundcanvas | soundcanvas_model | 文本值 | auto | 未实现，待核对 |
| soundcanvas | soundcanvas_rom_dir | 文本值 | 空 | 未实现，待核对 |
| soundcanvas | soundcanvas_filter | 开关值 | on | 未实现，待核对 |
| midi | mididevice | 枚举 | port | 05C 回读 |
| midi | midiconfig | 文本值 | 空 | 05C 默认端口，未指定设备 |
| midi | mpu401 | 枚举 | intelligent | 05C 回读 |
| midi | raw_midi_output | 开关值 | off | 05C 回读 |
| sblaster | sbtype | 枚举 | sb16 | 05C 回读 |
| sblaster | sbbase | 枚举 | 220 | 05C 回读 |
| sblaster | irq | 枚举 | 7 | 05C 回读 |
| sblaster | dma | 枚举 | 1 | 05C 回读 |
| sblaster | hdma | 枚举 | 5 | 05C 回读 |
| sblaster | sbmixer | 开关值 | on | 05C 回读 |
| sblaster | sbwarmup | 整数值 | 100 | 05C 回读 |
| sblaster | sb_filter | 枚举 | modern | 05C 回读 |
| sblaster | sb_filter_always_on | 开关值 | off | 未实现，待核对 |
| sblaster | oplmode | 枚举 | auto | 05C 回读 |
| sblaster | opl_fadeout | 开关值 | off | 未实现，待核对 |
| sblaster | opl_remove_dc_bias | 开关值 | off | 05C 回读 |
| sblaster | opl_filter | 枚举 | auto | 05C 回读 |
| sblaster | cms | 文本值 | auto | 未实现，待核对 |
| sblaster | cms_filter | 开关值 | on | 未实现，待核对 |
| gus | gus | 开关值 | off | 未实现，待核对 |
| gus | gusbase | 整数值 | 240 | 未实现，待核对 |
| gus | gusirq | 整数值 | 5 | 未实现，待核对 |
| gus | gusdma | 整数值 | 3 | 未实现，待核对 |
| gus | gus_filter | 开关值 | on | 未实现，待核对 |
| gus | ultradir | 文本值 | C:\ULTRASND | 未实现，待核对 |
| imfc | imfc | 开关值 | off | 未实现，待核对 |
| imfc | imfc_base | 文本值 | 2a20 | 未实现，待核对 |
| imfc | imfc_irq | 整数值 | 3 | 未实现，待核对 |
| imfc | imfc_filter | 开关值 | on | 未实现，待核对 |
| innovation | innovation | 开关值 | off | 未实现，待核对 |
| innovation | innovation_sid_filter | 整数值 | 50 | 未实现，待核对 |
| innovation | innovation_filter | 开关值 | off | 未实现，待核对 |
| speaker | lpt_dac | 文本值 | none | 未实现，待核对 |
| speaker | lpt_dac_filter | 开关值 | on | 未实现，待核对 |
| speaker | pcspeaker | 文本值 | impulse | 未实现，待核对 |
| speaker | pcspeaker_filter | 开关值 | on | 未实现，待核对 |
| speaker | ps1audio | 开关值 | off | 未实现，待核对 |
| speaker | ps1audio_filter | 开关值 | on | 未实现，待核对 |
| speaker | ps1audio_dac_filter | 开关值 | on | 未实现，待核对 |
| speaker | tandy | 文本值 | auto | 未实现，待核对 |
| speaker | tandy_fadeout | 开关值 | off | 未实现，待核对 |
| speaker | tandy_filter | 开关值 | on | 未实现，待核对 |
| speaker | tandy_dac_filter | 开关值 | on | 未实现，待核对 |
| disknoise | hard_disk_noise | 开关值 | off | 未实现，待核对 |
| disknoise | floppy_disk_noise | 开关值 | off | 未实现，待核对 |
| reelmagic | reelmagic | 开关值 | off | 未实现，待核对 |
| reelmagic | reelmagic_key | 文本值 | auto | 未实现，待核对 |
| reelmagic | reelmagic_fcode | 整数值 | 0 | 未实现，待核对 |
| joystick | joysticktype | 枚举 | auto | 05C 回读，未接手柄 |
| joystick | timed | 开关值 | on | 05C 回读，未接手柄 |
| joystick | autofire | 开关值 | off | 05C 回读，未接手柄 |
| joystick | swap34 | 开关值 | off | 05C 回读，未接手柄 |
| joystick | buttonwrap | 开关值 | off | 05C 回读，未接手柄 |
| joystick | circularinput | 开关值 | off | 05C 回读，未接手柄 |
| joystick | deadzone | 整数值 | 10 | 05C 回读，未接手柄 |
| joystick | use_joy_calibration_hotkeys | 开关值 | off | 05C 回读，未接手柄 |
| joystick | joy_x_calibration | 文本值 | auto | 未实现，待核对 |
| joystick | joy_y_calibration | 文本值 | auto | 未实现，待核对 |
| serial | serial1 | 文本值 | dummy | 未实现，待核对 |
| serial | serial2 | 文本值 | dummy | 未实现，待核对 |
| serial | serial3 | 文本值 | disabled | 未实现，待核对 |
| serial | serial4 | 文本值 | disabled | 未实现，待核对 |
| serial | phonebookfile | 文本值 | phonebook.txt | 未实现，待核对 |
| dos | xms | 开关值 | on | 05B 双游戏实测回读 |
| dos | ems | 枚举 | on | 05B 双游戏实测回读 |
| dos | umb | 开关值 | on | 05B 双游戏实测回读 |
| dos | pcjr_memory_config | 文本值 | expanded | 未实现，待核对 |
| dos | ver | 文本值 | 5.0 | 未实现，待核对 |
| dos | locale_period | 文本值 | historic | 未实现，待核对 |
| dos | country | 整数值 | 1 | 未实现，待核对 |
| dos | keyboard_layout | 枚举 | us | 05C 回读 |
| dos | expand_shell_variable | 文本值 | auto | 未实现，待核对 |
| dos | shell_history_file | 文本值 | shell_history.txt | 未实现，待核对 |
| dos | setver_table_file | 文本值 | 空 | 未实现，待核对 |
| dos | file_locking | 文本值 | auto | 未实现，待核对 |
| ipx | ipx | 开关值 | off | 未实现，待核对 |
| ethernet | ne2000 | 开关值 | off | 未实现，待核对 |
| ethernet | nicbase | 整数值 | 300 | 未实现，待核对 |
| ethernet | nicirq | 整数值 | 3 | 未实现，待核对 |
| ethernet | macaddr | 文本值 | AC:DE:48:88:99:AA | 未实现，待核对 |
| ethernet | tcp_port_forwards | 文本值 | 空 | 未实现，待核对 |
| ethernet | udp_port_forwards | 文本值 | 空 | 未实现，待核对 |
| webserver | webserver_enabled | 开关值 | off | 未实现，待核对 |
| webserver | webserver_bind_address | 文本值 | 127.0.0.1 | 未实现，待核对 |
| webserver | webserver_port | 整数值 | 8086 | 未实现，待核对 |
