# QC Mode Studio

[简体中文](README.md) · [Portable download](https://github.com/yakun4566/qc-mode-studio/releases/latest) · [MIT license](LICENSE)

Choose which listening modes the **left earcup button** cycles through on Bose QuietComfort Headphones. Create custom modes, adjust noise cancellation, and enable Wind Block from Windows. The headset stores your settings, so you can close the app after saving.

![QC Mode Studio with sample data](docs/studio_en.png)

## Quick start

1. Pair and connect the headset in Windows Bluetooth settings. Download `QCModeStudio.exe` or extract the portable ZIP from [Releases](https://github.com/yakun4566/qc-mode-studio/releases). No installer or administrator privileges required.
2. Check battery, active mode and firmware. Use the **Include** column to choose the modes for the button cycle. The preview updates as you edit.
3. Pick a name in a custom slot, adjust the slider, or enable Wind Block. Click **Save to headset**. The app reconnects and verifies the stored values.
4. Press the left action button to try the cycle. To return to two modes, select only Quiet and Aware and save. The headset keeps the other modes and their settings.

## Headset voice prompts (v1.1.0)

Choose a spoken language such as **中文（普通话）** (Mandarin) in the **Voice prompts** row, make sure prompts are on, then select **Save to headset**. The app reconnects and checks the saved settings. Voice-only changes leave modes and the button cycle untouched. The top-right language button only changes the app interface.

The headset reports available languages and whether each switch, including the startup battery announcement, can be changed. If Mandarin is missing, use `--read` below and check the `Voice status` and `Voice prompts` lines. Mode editing remains available when the voice query is unsupported.

## Compatibility and behavior

- Targets **Bose QuietComfort Headphones (2023)**, product ID `0x4075`. Device reads tested on Windows 10 x64 with firmware 1.0.6. Other firmware versions are unverified. The older QC45, Ultra models, earbuds, and computers paired with multiple matching headsets are unsupported.
- Requires Windows 10/11 x64, .NET Framework 4.8 and Classic Bluetooth. Windows 11 remains untested. Binaries are unsigned. Compare the download hash with the release's `SHA256SUMS.txt`.
- Two fixed presets and two custom slots. Choose a name in an empty slot to create a mode. When both slots are full, edit an existing one. Spoken names depend on firmware.
- Noise cancellation ranges from 0 (most ambient sound) to 10 (maximum cancellation). Wind Block manages cancellation automatically. Select at least one mode. Choose two or more for cycling. The headset determines the order.
- The language initially follows Windows. Switch between English and Simplified Chinese in the top right. Device information updates on launch, reload and save.
- The app checks for conflicting edits before writing. Changes are sent in steps. If the connection drops, reload before trying again because some settings may already have changed.

## Troubleshooting

Check headset power and Bluetooth. Close the Bose phone app if it is using the control channel, then select **Reload**. QC Mode Studio processes settings locally. It captures no audio, collects no telemetry and does not store Bluetooth addresses. Screenshots use simulated data.

Use PowerShell to read the headset or check the executable hash.

```powershell
.\QCModeStudio.exe --read | Out-String
Get-FileHash .\QCModeStudio.exe -Algorithm SHA256
```

## Build

Run `.\build.ps1` on Windows x64 with PowerShell and the C# compiler included in .NET Framework. No NuGet packages or additional SDKs are required. The script runs offline tests and produces an EXE, a ZIP and checksums in `dist`. Pass `-Screenshots` to render the two sample views. The release workflow checks the version tag before publishing the artifacts.

## Credits

An independent, unofficial project unaffiliated with Bose. Product names and trademarks belong to their respective owners. Protocol references include [bosectl's 0x4075 hardware notes](https://github.com/aaronsb/bosectl/blob/main/docs/quietcomfort-headphones-prince.md), [Earshot's BMAP notes](https://github.com/HellzYeahh/earshot/blob/main/docs/bmap-from-bose-app-13.3.4.md) and [omarchy-headphones' custom mode observations](https://github.com/ncr/omarchy-headphones/blob/main/PROTOCOL.md).
