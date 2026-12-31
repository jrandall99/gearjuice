# Battery Tray

Shows the battery level of your wireless mouse, keyboard, headset and controller as icons next to the Windows clock.

It finds your devices by itself and asks them directly, so there is no setup, no account and no internet connection.

## What it can read

There is no standard way for wireless gear to report its battery, so it depends on the brand:

- **Logitech** mice, keyboards and many headsets: these describe themselves, so most models should work
- **Razer** mice and keyboards: one shared request, so many models should work
- **SteelSeries, HyperX and Corsair**: known models
- **PlayStation and Xbox** controllers (Windows only gives a rough level for Xbox)
- **Bluetooth** devices, when Windows knows their battery level

Tested on real hardware so far: SteelSeries Aerox 5 Wireless, HyperX Alloy Rise 75 Wireless and Logitech PRO X 2 LIGHTSPEED. The rest is built from published information and still needs testing.

Anything else is listed in the Devices window as connected but unreadable. The app never sends guesses to a device it does not recognise.

## Device not showing its battery?

Click a Battery Tray icon, choose **Copy device report**, and open an issue with the report. It lists the model details needed to add support, without serial numbers or Bluetooth addresses.

## Using it

- Left click an icon to see all devices and choose which ones show.
- Right click for Refresh now, Start with Windows and Exit.

| Icon colour | Meaning |
|---|---|
| White (dark on a light taskbar) | Normal |
| Green | Charging |
| Amber | 30% or below |
| Red | 15% or below |
| Grey | No answer for 3 minutes, showing the last known level |

If an icon stays grey while the device is on, unplug its USB dongle and plug it back in.

## Build

Needs 64-bit Windows 10 or 11. The compiler is already included in Windows.

    powershell -ExecutionPolicy Bypass -File build.ps1

Then run `BatteryTray.exe`. The first run turns on Start with Windows, which you can switch off again. Add `-Test` to the build command to run the checks against simulated devices.

## Credits

How each device reports its battery was learned from these projects. The code here is written separately.

- [rivalcfg](https://github.com/flozz/rivalcfg) (SteelSeries mice)
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) (headsets)
- [hyperx-saga-control](https://github.com/notwaterbtl/hyperx-saga-control) (HyperX)
- [OpenRazer](https://github.com/openrazer/openrazer) (Razer)
- [Solaar](https://github.com/pwr-Solaar/Solaar) and a [proposed Linux driver](https://lwn.net/Articles/1093805/) (Logitech)

This is an unofficial project, not connected to any of the brands named here.
