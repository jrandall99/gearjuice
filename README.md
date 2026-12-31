<p align="center"><img src="docs/logo.png" width="96" alt=""></p>
<h1 align="center">Battery Tray</h1>
<p align="center">See the battery of your wireless mouse, keyboard, headset and controller next to the Windows clock.</p>
<p align="center"><a href="https://github.com/jrandall99/battery-tray/releases/latest/download/BatteryTray.exe"><b>Download for Windows 10 and 11</b></a></p>

![Battery Tray showing a mouse, keyboard and headset in its window, next to the clock and as a desktop widget](docs/overview.png)

- Finds your devices by itself. No setup, no account, no internet connection.
- Works without the makers' own apps running.
- Icons appear and disappear as devices are switched on and off.
- Free, open source and one small file.

## What the colours mean

![White: on battery and all fine. Green: charging or full. Amber: 30% or below. Red: 15% or below.](docs/colours.png)

The number is the battery percentage. Icons stay white until there is something to tell you, so all white means nothing needs charging. On a light taskbar, white becomes dark grey.

You can change every colour, and the levels for amber and red, on the Appearance page.

## Install

1. [Download BatteryTray.exe](https://github.com/jrandall99/battery-tray/releases/latest/download/BatteryTray.exe).
2. Move it out of Downloads to a folder where it can stay, such as Documents. There is no installer: the app is that one file.
3. Double click it. Windows will probably say **Windows protected your PC**, because the app is new and not signed with a paid certificate. Choose **More info**, then **Run anyway**. If you would rather not, you can [build it yourself](#build-it-yourself) from the code here.
4. The window opens and lists what it found. Switch your devices on if they are missing.

It starts with Windows from then on. You can turn that off on the General page. Closing the window leaves it running next to the clock. To stop it, right click an icon and choose Exit.

If you do not see the icons, click the small arrow next to the clock and drag them out onto the taskbar.

**To update**, right click an icon and choose Exit, then replace the file with the new one. Your settings are kept.

**To remove it**, turn off Start with Windows on the General page, choose Exit, and delete the file. Settings are kept in the registry under `HKEY_CURRENT_USER\Software\BatteryTray`, which can be deleted too.

## Which devices work

Built to support Logitech, Razer, SteelSeries, HyperX and Corsair, plus Xbox and PlayStation controllers and Bluetooth devices.

| Brand | What to expect |
|---|---|
| Logitech | Most wireless mice and keyboards, and many headsets |
| Razer | Many wireless mice and keyboards |
| SteelSeries, HyperX, Corsair | Known models |
| Xbox controllers | A rough level only, as that is all Windows gives |
| PlayStation controllers | On a cable. On Bluetooth, only while Steam or a game is using them |
| Bluetooth devices | When Windows itself knows their battery level |

Support varies by model, as every brand reports its battery in its own way. Most of this is built from published information and has not been tried on every model.

## Something not working? Please tell me

I want to hear about problems so I can iron them out, whether that is a missing device, a wrong number or anything else that looks off.

**[Report a problem](https://github.com/jrandall99/battery-tray/issues/new)** and say what happened and which device it was. You need a free GitHub account.

If a device is missing or shows no battery:

1. Switch it on and wait about 30 seconds.
2. Unplug its USB dongle and plug it back in.
3. Still nothing? Open the window, choose **Copy device report**, and paste it into your report. It lists the model details needed to add support, without serial numbers or Bluetooth addresses.

## Make it yours

Left click an icon to open the window. Right click for a short menu.

![The Appearance page in dark mode and the Devices page in light mode](docs/customise.png)

- **Devices**: rename them, and choose which ones get an icon.
- **Appearance**: light or dark, accent colour, icon style, % sign, battery colours, and what counts as low.
- **Widget**: an optional desktop widget, as a list or a row, on the desktop or above other windows.
- **General**: start with Windows, low battery alerts, how often to check, and what happens to the icon when a device is off.

## Is it safe for my devices and my PC?

- It collects nothing and sends nothing over the internet. See [privacy](PRIVACY.md).
- It only asks questions and never changes a device's settings. Brands it does not know are never sent anything.
- It checks every 30 seconds, or every 5 minutes when nobody is using the PC, which leaves devices free to sleep.
- A device that is off is only looked for through its USB dongle, so that uses none of its own battery.
- Measured on one PC: under 0.1% of a single processor core, and about 35 MB of memory, or about 100 MB with the widget or window open.

## Build it yourself

Needs 64-bit Windows 10 or 11. The compiler is already included in Windows.

    powershell -ExecutionPolicy Bypass -File build.ps1

This makes `BatteryTray.exe` in the same folder. Add `-Test` to run the checks against simulated devices instead.

`store/pack.ps1` builds the Microsoft Store package from the same code. It says at the top what else it needs.

## Credits

How each device reports its battery was learned from these projects. The code here is written separately.

- [rivalcfg](https://github.com/flozz/rivalcfg) (SteelSeries mice)
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) (headsets)
- [hyperx-saga-control](https://github.com/notwaterbtl/hyperx-saga-control) (HyperX)
- [OpenRazer](https://github.com/openrazer/openrazer) (Razer)
- [Solaar](https://github.com/pwr-Solaar/Solaar) and a [proposed Linux driver](https://lwn.net/Articles/1093805/) (Logitech)

This is an unofficial project, not connected to any of the brands named here. [MIT licence](LICENSE).
