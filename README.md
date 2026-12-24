# QC Mode Studio

[English](README.en.md) · [下载便携版](https://github.com/yakun4566/qc-mode-studio/releases/latest) · [MIT 许可](LICENSE)

在 Windows 上配置 Bose QuietComfort Headphones 的**左耳按键循环**。可以把通勤、工作等自定义模式加入循环，也可以单独设置每个模式的降噪强度和风噪滤除。设置保存在耳机里，无需让工具在后台运行。

![QC Mode Studio 中文界面示例](docs/studio_zh.png)

## 开始使用

1. 在 Windows 蓝牙设置中配对并连接耳机。在 [Releases](https://github.com/yakun4566/qc-mode-studio/releases) 下载 `QCModeStudio.exe`，或解压便携版 ZIP。免安装，无需管理员权限。
2. 启动后查看上次读取的电量、当前模式和固件版本。在「参与循环」列勾选想用左耳键切换的模式。上方会预览本次选择。
3. 在自定义行选择名称，拖动滑块调整降噪，或开启风噪滤除。**保存到耳机**后，工具会重新连接并核对结果。
4. 短按左耳操作键试用。如需恢复原来的两档，只勾选 Quiet 和 Aware 再保存。自定义参数会保留。

## 耳机语音提示（v1.1.0）

在窗口下方的「播报语言」中选择「中文（普通话）」，确认「耳机语音提示」已开启，再点击「保存到耳机」。工具会重新连接并核对设置。只调整语音时不会写入模式或按键循环。右上角的语言按钮仅切换软件界面。

可选语言和开关取决于耳机返回的支持列表，开机电量播报需要固件支持单独控制。如果没有中文选项，可用下方的 `--read` 命令查看 `Voice status` 和 `Voice prompts` 两行。未能读取语音配置时，模式编辑仍可使用。

## 模式和限制

- 支持 2023 款 **Bose QuietComfort Headphones**（产品 ID `0x4075`，国内也称 QC45 二代）。已在 Windows 10 x64、固件 1.0.6 上实机读取。其他固件尚未验证。暂不支持旧 QC45、Ultra 系列、耳塞及同时配对多台同款耳机。
- 适用于 64 位 Windows 10/11、.NET Framework 4.8 和支持经典蓝牙的适配器。Windows 11 尚未实机验证。发布文件未做代码签名，可用同版 `SHA256SUMS.txt` 校验下载。
- Quiet 和 Aware 是固定预设。另有两个自定义位置，空位可直接选择名称创建。位置用满后，可以更改其中一个的名称和参数。名称来自内置语音提示表，具体播报取决于固件。
- 强度 0 最通透，10 降噪最强。开启风噪滤除时，手动调节暂停。至少保留一档，建议勾选两档以上。列表顺序由耳机决定。
- 界面默认跟随系统语言，可在右上角切换中英文。数据在打开、重新读取或保存时更新。设备面板展示上次读取结果。
- 保存时只发送更改的设置。多个模式分步写入，中途断连时部分更改可能已经生效。请重新读取后再决定是否保存。若其他程序改过设置，工具会阻止用旧值覆盖。

## 连接排查

检查耳机电源和 Windows 蓝牙连接，关闭可能占用控制通道的手机 Bose App，点击「重新读取」。应用不读取或上传音频，不收集遥测，不保存设备地址。界面示例使用模拟数据。

在 PowerShell 里可只读查询或校验文件。

```powershell
.\QCModeStudio.exe --read | Out-String
Get-FileHash .\QCModeStudio.exe -Algorithm SHA256
```

## 从源码构建

在 64 位 Windows 上使用 PowerShell 和 .NET Framework 自带的 C# 编译器。无需 NuGet 包或外部 SDK。

```powershell
.\build.ps1
```

脚本先编译并运行本地模拟测试，成功后在 `dist` 生成 EXE、ZIP 和校验文件。使用 `-Screenshots` 可用模拟数据重新生成中英文界面图。发布工作流会核对版本标签，并在测试通过后把构建产物上传至 GitHub Release。

## 声明与参考

本项目为独立开发的非官方工具，与 Bose 无隶属关系。Bose 和 QuietComfort 是各自所有者的商标。协议实现参考 [bosectl 的 0x4075 实测记录](https://github.com/aaronsb/bosectl/blob/main/docs/quietcomfort-headphones-prince.md)、[Earshot 的 BMAP 说明](https://github.com/HellzYeahh/earshot/blob/main/docs/bmap-from-bose-app-13.3.4.md) 和 [omarchy-headphones 的自定义模式记录](https://github.com/ncr/omarchy-headphones/blob/main/PROTOCOL.md)。
