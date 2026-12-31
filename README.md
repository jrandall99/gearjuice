<p align="center"><img src="docs/logo.png" width="96" alt=""></p>
<h1 align="center">GearJuice</h1>
<p align="center"><b>Juice stats for your wireless gear</b></p>
<p align="center">See the battery of your wireless mouse, keyboard, headset and controller, and about how long each will last.</p>
<p align="center"><a href="https://github.com/jrandall99/gearjuice/releases/latest/download/GearJuice.exe"><b>Download for Windows 10 and 11</b></a></p>

![GearJuice. Don't run dry. A mouse, keyboard and headset with their batteries and time left, on the Devices page, in the desktop widget and in the taskbar strip](docs/overview.png)

- Finds your devices by itself and works without the makers' own apps running.
- Keeps a history of each device, with charging shown, and estimates the time left.
- Shows batteries by the clock, in a strip on the taskbar, on the desktop or over a full-screen game.
- No account, no adverts and no internet connection of its own.
- Free, open source and one small file.

## What the colours mean

![White: on battery and all fine. Green: charging or full. Amber: 30% or below. Red: 15% or below.](docs/colours.png)

The number is the battery percentage. Icons stay white until there is something to tell you, so all white means nothing needs charging. On a light taskbar, white becomes dark grey.

The taskbar strip, the widget and the game overlay use the same colours. Grey means the device is off, if you choose to keep it showing.

You can change the colours on the Appearance page, and the levels for amber and red on the Alerts page.

## Install

1. [Download GearJuice.exe](https://github.com/jrandall99/gearjuice/releases/latest/download/GearJuice.exe).
2. Move it out of Downloads to a folder where it can stay, such as Documents. There is no installer: the app is that one file.
3. Double click it. Windows will probably say **Windows protected your PC**, because the app is new and not signed with a paid certificate. Choose **More info**, then **Run anyway**. If you would rather not, you can [build it yourself](#build-it-yourself) from the code here.
4. The window opens and lists what it found. Switch your devices on if they are missing.

It starts with Windows from then on. You can turn that off on the General page. Closing the window leaves it running next to the clock. To stop it, right click an icon and choose Exit.

If you do not see the icons, click the small arrow next to the clock and drag them out onto the taskbar.

**To update**, right click an icon and choose Exit, then replace the file with the new one. Your settings and history are kept.

**Coming from Battery Tray?** GearJuice used to be called that. Choose Exit in the old app, then start `GearJuice.exe`. The first time it runs, it copies your settings and history over and takes over starting with Windows. You can then delete `BatteryTray.exe`.

**To remove it**, turn off Start with Windows on the General page, choose Exit, and delete the file. Two more things can be deleted too:

- History: paste `%LOCALAPPDATA%` into the address bar of File Explorer and delete the `GearJuice` folder there.
- Settings: in the registry, under `HKEY_CURRENT_USER\Software\GearJuice`.

If you had Battery Tray before, its own copies are still there. They have the same names in the same places, but with `BatteryTray` instead of `GearJuice`.

## What it can do

Left click an icon to open the window. Its pages are listed on the left, and everything here is turned on or off there.

| Feature | What it does | How to turn it on |
|---|---|---|
| History | A chart for each device over 24 hours, 7 days or 30 days. Shaded parts are charging, and gaps are when it was off or the PC was asleep | Always on. Open the **History** page |
| Time left | About how long the battery will last, or how long until it is full | Always on. See below |
| Taskbar strip | Your batteries on the taskbar itself, in one of four styles: Icon, Ring, Compact or Small. It finds an empty space by itself, or you can drag it where you want it | **Taskbar** page, pick a style |
| Pop-up card | The level, the time left and a chart of the last day | Rest the mouse on a device in the strip or the widget |
| Game overlay | Batteries in a corner of a full-screen game, always or only when one is low. Clicks go straight through it | **In games** page |
| Quick look | Ctrl+Alt+B shows every battery for 5 seconds, in a game or not | **In games** page, Shortcut |
| Desktop widget | A small panel in one of five layouts, on the desktop or above other windows | **Widget** page |
| Alerts | A notification when a battery is low, nearly empty or has about an hour left. There is one for fully charged too, with its own switch | **Alerts** page, Low battery alerts first |
| Microphone | Shows in the strip whether your microphone is muted in Windows. Click it to switch. It never listens | **Taskbar** page, Microphone |

**Time left is an estimate.** The app learns it from how you use each device, so it needs some days of use before it settles. Until then it says it is still learning. Devices that only give a rough level, such as Xbox controllers, have no time left.

**If the strip does not appear**, there may be no empty space for it. The Taskbar page tells you, and Ring and Compact are the styles to try first. It sits on the main taskbar, along the top or bottom of the screen.

**If the overlay does not appear**, set the game to borderless or windowed full screen. It also shows over other things that fill the screen, such as a video.

## Which devices work

Switch your device on and it should appear by itself. There is no list to check first: the app is free and has nothing to install, so the quickest way to find out is to try it.

It is made for wireless mice, keyboards, headsets and controllers. Support varies by model, as every maker reports the battery in its own way. Most of this is built from published information and has not been tried on every model, and more devices are being added.

Some limits come from Windows or from the device itself:

| Device | What to expect |
|---|---|
| Xbox controllers | A rough level only, as that is all Windows gives |
| PlayStation controllers | On a cable. On Bluetooth, only while Steam or a game is using them |
| Nintendo Switch controllers | A rough level only, on Bluetooth while Steam or a game is using them |
| Bluetooth devices | When Windows itself knows their battery level |

**Does yours not show up, or show the wrong number?** Please report it as described below, so support can be added.

## Something not working? Please tell me

I want to hear about problems so I can iron them out, whether that is a missing device, a wrong number or anything else that looks off.

**[Report a problem](https://github.com/jrandall99/gearjuice/issues/new)** and say what happened and which device it was. You need a free GitHub account.

If a device is missing or shows no battery:

1. Switch it on and wait about 30 seconds.
2. Unplug its USB dongle and plug it back in.
3. Still nothing? Open the window, choose **Copy device report**, and paste it into your report. It lists the model details needed to add support, without serial numbers or Bluetooth addresses.

## Make it yours

Left click an icon to open the window. Right click for a short menu.

![The Appearance page in dark mode and the Devices page in light mode](docs/customise.png)

- **Devices**: rename them, and choose which ones show in the taskbar.
- **Taskbar**: icons by the clock, the strip or both. The strip can show time left instead of the percentage, a level bar and a background.
- **Widget**: size, layout, names, time left and how see-through it is.
- **In games**: when the overlay shows, and in which corner.
- **Alerts**: which ones you get, and what counts as low and very low.
- **Appearance**: light or dark, accent colour, solid or outlined device shapes, and battery colours.
- **General**: start with Windows, how often to check, and what happens to the icon when a device is off.

## Is it safe for my devices and my PC?

- It sends nothing over the internet. What it remembers stays on your PC. See [privacy](PRIVACY.md).
- It only asks devices questions and never changes their settings. Brands it does not know are never sent anything.
- The one thing it can switch is the microphone's mute in Windows, and only when you click it.
- The strip and the overlay are ordinary windows. Nothing is put inside your games or inside the taskbar.
- It checks every 30 seconds, or every 5 minutes when nobody is using the PC, which leaves devices free to sleep.
- A device that is off is only looked for through its USB dongle, so that uses none of its own battery.
- Measured on one PC, once settled and with only the icons showing: under 0.1% of a single processor core, and about 40 MB of memory in Task Manager. It uses more memory with the window, strip, widget or overlay in use.

## Build it yourself

Needs 64-bit Windows 10 or 11. The compiler is already included in Windows.

    powershell -ExecutionPolicy Bypass -File build.ps1

This makes `GearJuice.exe` in the same folder. Add `-Test` to run the checks against simulated devices instead.

`store/pack.ps1` builds the Microsoft Store package from the same code. It says at the top what else it needs.

## Credits

How each device reports its battery was learned from these projects. The code here is written separately.

- [rivalcfg](https://github.com/flozz/rivalcfg) (SteelSeries mice)
- [HeadsetControl](https://github.com/Sapd/HeadsetControl) (headsets)
- [hyperx-saga-control](https://github.com/notwaterbtl/hyperx-saga-control) (HyperX)
- [OpenRazer](https://github.com/openrazer/openrazer) (Razer)
- [Solaar](https://github.com/pwr-Solaar/Solaar) and a [proposed Linux driver](https://lwn.net/Articles/1093805/) (Logitech)
- [battray](https://github.com/MertBak/battray), [BatteryTray](https://github.com/qu1ncky/BatteryTray) and [HaloBattery](https://github.com/HeyOkay/HaloBattery) (several brands)
- [ckb-next](https://github.com/ckb-next/ckb-next) and [OpenLinkHub](https://github.com/jurkovic-nikola/OpenLinkHub) (Corsair)
- [rog-mouse-battery](https://github.com/BillyNeverDies/rog-mouse-battery) and [rogctl](https://github.com/Humblemonk/rogctl) (ASUS)
- [mxw](https://github.com/korkje/mxw) (Glorious), [lamzu-battery](https://github.com/lavandiI/lamzu-battery) (Lamzu), [mousebatt](https://github.com/ryanlewis/mousebatt), [atk-mouse-battery](https://github.com/Techxey/atk-mouse-battery) and the Linux kernel's Pulsar driver (Pulsar, ATK and others)
- [HyperHeadset](https://github.com/LennardKittner/HyperHeadset) and [HyperX-Cloud-2-Battery-Monitor](https://github.com/auto94/HyperX-Cloud-2-Battery-Monitor) (HyperX)
- [razer-blackshark-v2-hyperspeed-webhid](https://github.com/justik13/razer-blackshark-v2-hyperspeed-webhid) (Razer headsets) and [attackshark-battery-windows](https://github.com/daeoxide/attackshark-battery-windows) (Attack Shark)

This is an unofficial project, not connected to any of the brands named here. [MIT licence](LICENSE).
