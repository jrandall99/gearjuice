# Battery Tray

Shows the battery level of a wireless mouse, keyboard and headset as icons next to the Windows clock.

It asks each device directly over USB, so there is no account and no internet connection.

## Supported devices

| Device | Connection |
|---|---|
| SteelSeries Aerox 5 Wireless | Cable or USB dongle |
| HyperX Alloy Rise 75 Wireless | Cable or USB dongle |
| Logitech PRO X 2 LIGHTSPEED | USB dongle |

Other models are not detected yet. All three icons always show, even if you only own one of the devices.

## Icon colours

- White: normal (dark on a light taskbar)
- Green: charging
- Amber: 30% or below
- Red: 15% or below
- Grey: not answering for 3 minutes, with the last known level

Left click an icon to refresh. Right click for Refresh now, Start with Windows and Exit.

## Build

Needs Windows 10 or 11, 64-bit. The compiler is already included in Windows.

    powershell -ExecutionPolicy Bypass -File build.ps1

Then run `BatteryTray.exe`. The first run turns on Start with Windows, which you can switch off from the right click menu.

## Known limits

- The mouse reports in 5% steps.
- If an icon goes grey while the device is on, unplug its USB dongle and plug it back in.

## Credits

How each device reports its battery was learned from these projects. The code here is written separately.

- [rivalcfg](https://github.com/flozz/rivalcfg) (SteelSeries)
- [hyperx-saga-control](https://github.com/notwaterbtl/hyperx-saga-control) (HyperX)
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) and a [proposed Linux driver](https://lwn.net/Articles/1093805/) (Logitech)

This is an unofficial project, not connected to SteelSeries, HyperX or Logitech.
