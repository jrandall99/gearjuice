# Privacy

GearJuice does not send or sell any information. It has no account, no adverts, no tracking and makes no internet connections of its own. What it needs to remember stays on your PC.

**What it reads.** The names, model numbers and battery levels of wireless devices connected to your PC, so it can show them to you. For Bluetooth devices it also reads the Bluetooth address, to tell one from another.

**What it saves.** Your choices in the app, and for each device its name, any name you gave it, its model number and its last battery level. For Bluetooth devices the address is saved too. This is kept in your own Windows user settings.

**Battery history.** So it can draw the charts and work out the time left, the app keeps a file called `history.txt` in the folder `%LOCALAPPDATA%\GearJuice`. Each line has a time, a device, its battery percentage, and whether it was on battery, charging, full or off. The device is written as a model number or name, or as the address for Bluetooth. Lines older than 30 days are deleted. **Clear history** on the History page deletes all of it. **Forget** on the Devices page deletes the history and details of one device, and leaves only a marker with its model number, name or address, so that it does not come straight back.

**Microphone.** The taskbar strip can show whether your microphone is muted in Windows, and switch that when you click it. This is off unless you turn it on. The app only reads and changes the mute setting. It never listens to the microphone or records anything.

**What is on your screen.** To find an empty space, the taskbar strip looks at where the buttons on the taskbar are, not what they are for. To know when a game fills the screen, the overlay looks at the size and type of the window in front, not its title or contents. To check less often when you are away, the app asks Windows how long ago the mouse or keyboard was last used, not what was typed. None of this is saved.

**Device reports.** If you press Copy device report, a list of connected device models, the app version, your Windows version and the type and place in the app of the last error, if there was one, is put on your clipboard. It has no serial numbers or Bluetooth addresses. Nothing is sent unless you paste it somewhere yourself.

**Links.** View on GitHub opens this project's page in your browser, where GitHub's own privacy terms apply.

## Removing everything

**Microsoft Store version.** Uninstall it in Windows settings. Windows removes its settings and history with it. If you also used the downloaded version on the same PC, that one's settings and history file stay, so follow the steps below for those.

**Downloaded version.** Follow the steps in the [readme](README.md#install) to delete the app, its settings and its history. If you used the app when it was called Battery Tray, its settings and history were copied to the new name and the old copies were left behind. The readme says where to find those too.

Questions? [Open an issue](https://github.com/jrandall99/battery-tray/issues). Issues are public, so please leave out anything private.
