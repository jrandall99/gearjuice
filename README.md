# Battery Tray

Shows the battery level of your wireless mouse, keyboard, headset and controller as icons next to the Windows clock.

It finds your devices by itself and asks them directly, so there is no setup, no account and no internet connection.

## What it can read

There is no standard way for wireless gear to report its battery, so it depends on the brand:

- **Logitech** mice, keyboards and many headsets: these describe themselves, so most models should work
- **Razer** mice and keyboards: one shared request, so many models should work
- **SteelSeries, HyperX and Corsair**: known models
- **PlayStation and Xbox** controllers. Windows only gives a rough level for Xbox. PlayStation pads on Bluetooth only share their battery while Steam or a game is using them, so use a cable otherwise
- **Bluetooth** devices, when Windows knows their battery level

Tested on real hardware so far: SteelSeries Aerox 5 Wireless, HyperX Alloy Rise 75 Wireless and Logitech PRO X 2 LIGHTSPEED. The rest is built from published information and still needs testing.

Anything else is listed on the Devices page as connected but unreadable. Those devices are never sent anything.

The app only ever asks questions and never changes a device's settings. For Logitech and Razer it asks any wireless looking device of that brand whether it has a battery, as there is no model list.

## Device not showing its battery?

Open the window, choose **Copy device report**, and open an issue with the report. It lists the model details needed to add support, without serial numbers or Bluetooth addresses.

## Using it

Left click an icon to open the window. Right click for a short menu.

- **Devices**: everything found, what is off, and a switch for each taskbar icon. Devices can be renamed.
- **Appearance**: light or dark, accent colour, icon style, % sign, battery colours and the levels that count as low.
- **Widget**: an optional desktop widget, as a list or a row, on the desktop or above other windows.
- **General**: start with Windows, low battery alerts, how often to check, and what happens to the icon when a device is off.

Icons come and go as devices are switched on and off. If a device is on but has no icon, unplug its USB dongle and plug it back in.

## Light on your PC and your batteries

- Each check is a few tiny messages every 30 seconds, or every 5 minutes when nobody is using the PC, which leaves devices free to sleep. General has a gentler setting too.
- A device that is off is only looked for through its USB dongle, every 12 seconds, so it uses none of its own battery.
- Measured on one PC: under 0.1% of a single processor core, and about 35 MB of memory, or about 100 MB with the widget or window open.

## Build

Needs 64-bit Windows 10 or 11. The compiler is already included in Windows.

    powershell -ExecutionPolicy Bypass -File build.ps1

Then run `BatteryTray.exe`. The first run opens the window and turns on Start with Windows, which you can switch off again. Add `-Test` to the build command to run the checks against simulated devices.

## Removing it

Turn off Start with Windows on the General page, choose Exit, then delete the file. Settings are kept in the registry under `HKEY_CURRENT_USER\Software\BatteryTray`, which can be deleted too.

## Credits

How each device reports its battery was learned from these projects. The code here is written separately.

- [rivalcfg](https://github.com/flozz/rivalcfg) (SteelSeries mice)
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) (headsets)
- [hyperx-saga-control](https://github.com/notwaterbtl/hyperx-saga-control) (HyperX)
- [OpenRazer](https://github.com/openrazer/openrazer) (Razer)
- [Solaar](https://github.com/pwr-Solaar/Solaar) and a [proposed Linux driver](https://lwn.net/Articles/1093805/) (Logitech)

This is an unofficial project, not connected to any of the brands named here.
