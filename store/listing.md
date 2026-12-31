# Microsoft Store page

What to enter in Partner Center for each section. The pictures are in `screenshots`.

## Before the first upload

1. Reserve the name **Battery Tray** as an MSIX app.
2. Open **View app identity details** and copy these into `identity.json`, exactly as shown: `Package/Identity/Name` as Name, `Package/Identity/Publisher` as Publisher, `PublisherDisplayName` as PublisherDisplayName.
3. Run `pack.ps1`, then upload `out/BatteryTray.msix`. The Store signs it.

## Pricing and availability

Free, all markets.

## Properties

- Category: Utilities & tools
- Personal information: the app does not access, collect or transmit any
- Privacy policy: https://github.com/jrandall99/battery-tray/blob/main/PRIVACY.md
- Website: https://github.com/jrandall99/battery-tray
- Support: https://github.com/jrandall99/battery-tray/issues

## Age rating

A utility. No to violence, sexual content, gambling, purchases, users talking to each other, sharing location and collecting personal information.

## Description

See the battery of your wireless mouse, keyboard, headset and controller next to the Windows clock.

Battery Tray finds your devices by itself and gives each one a small icon with its battery percentage. No setup, no account, and no need to keep the makers' own apps running.

Icons stay white until there is something to tell you. Green means charging or full, amber means 30% or below, and red means 15% or below. Icons come and go as you switch devices on and off.

Make it your own: light or dark, your own colours and warning levels, renamed devices, low battery alerts, and an optional desktop widget.

Windows hides new icons at first. Click the small arrow next to the clock, then drag them onto the taskbar.

Built to support many wireless devices from Logitech, Razer, SteelSeries, HyperX and Corsair, plus Xbox and PlayStation controllers and Bluetooth devices. Support varies by model, and Xbox controllers only give a rough level. If yours is missing or looks wrong, please report it on GitHub so support can be added.

Free and open source. An unofficial app, not connected to any of the brands named here.

## Short description

See the battery of your wireless mouse, keyboard, headset and controller next to the Windows clock.

## Product features

- Battery percentage next to the clock for each device
- Finds devices by itself
- Works without the makers' own apps
- Colours that show what is charging or running low
- Optional desktop widget
- Low battery alerts
- Light and dark, with your own colours
- No account, no adverts, no internet connection

## Search terms

battery, wireless mouse, keyboard, headset, controller, system tray, widget

## Why the app needs runFullTrust

Battery Tray is a normal Windows desktop app (.NET Framework, WPF and Windows Forms). It needs runFullTrust to show icons in the notification area and to ask connected USB wireless devices for their battery level through the Windows HID functions. It does not ask for administrator rights, install drivers or services, or change any device's settings.

## Notes for certification

No account or sign-in is needed. The app runs in the notification area next to the clock. Windows may place its icon behind the small arrow there. Left click an icon to open the window, right click for a menu with Exit. Closing the window leaves the app running on purpose.

Battery levels only appear when a supported wireless device is connected, for example an Xbox wireless controller or a Bluetooth device whose battery level Windows shows. Without one, the app still runs and its window, settings and desktop widget can all be opened.

It starts with Windows through a declared startup task, which can be turned off on the app's General page or in Windows settings.
