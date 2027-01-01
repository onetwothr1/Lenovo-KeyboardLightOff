# KeyboardLightOff

Turns the keyboard backlight off when your Lenovo laptop starts.

Some Lenovo laptops switch the keyboard backlight on at every boot and offer no setting to stop it. This small tool does what pressing Fn+Space would do, automatically, before you sign in.

## Supported laptops

| Keyboard backlight | Status |
|---|---|
| Off / low / high / **auto** | Works on a ThinkBook 16 G7 ARP (21MW) |
| Off / low / high | Should work, **not tested on a real laptop yet** |
| Off / on | Experimental, **not tested on a real laptop yet** |
| ThinkPad, RGB keyboards | Not expected to work |

It needs Windows 10 or 11 and Lenovo's power driver (usually already installed). The installer checks your laptop first and installs nothing if it is not supported.

**Tried it on another model?** Please open an issue with the two lines the installer prints, and say whether the light really went off.

## Install

1. [Download the zip](https://github.com/onetwothr1/Lenovo-KeyboardLightOff/releases/tag/v0.1.0) and extract it.
2. Double-click `install.cmd` and allow administrator access.

Windows may warn about a file from the internet. There is no ready-made exe in the zip: the installer builds the program from `KeyboardLightOff.cs` with the compiler included in Windows, so you can read everything it runs.

To remove it, double-click `uninstall.cmd`.

## What it does

- Runs at full boot, Fast Startup, resume from hibernation, and sign-in. It does not run when waking from ordinary sleep.
- The light can stay on for some seconds while Windows starts.
- On keyboards with "auto", it watches for 1 minute and turns the light off again if "auto" comes back. Low or high that you choose yourself is left alone.
- Then it exits. Fn+Space keeps working as usual. Signing in turns the light off once more.
- It does not use the network. The only file it writes is `log.txt` in `C:\Program Files\KeyboardLightOff`.

## How it works

Fn keys are handled by firmware and cannot be simulated, so the tool talks to the driver `\\.\EnergyDrv`. It asks which kind of backlight is present and writes only if the answer is a known one. The commands were checked against the Linux [ideapad-laptop](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/lenovo/ideapad-laptop.c) driver and [Lenovo Legion Toolkit](https://github.com/LenovoLegionToolkit-Team/LenovoLegionToolkit).

`tests\run-tests.cmd` runs the logic against simulated keyboards.

This is an unofficial tool, not affiliated with Lenovo. Use it at your own risk.
