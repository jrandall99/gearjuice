# Microsoft Store page

What to enter in Partner Center, in the order it asks. The grey boxes are ready to paste. **Owner** marks anything only the owner can answer.

The limits come from Microsoft's own pages, read on 31-12-2026: [listing text](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/add-and-edit-store-listing-info), [keywords and other details](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/add-additional-information), [pictures](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images) and [Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies).

## Before the first upload

1. The name GearJuice is reserved. A reserved name is lost if it is not used within three months.
2. Check that `identity.json` matches **View app identity details** exactly: `Package/Identity/Name` as Name, `Package/Identity/Publisher` as Publisher and `PublisherDisplayName` as PublisherDisplayName. DisplayName has to be the reserved name, GearJuice.
3. Run `pack.ps1`, then upload `out/GearJuice.msix`. The Store signs it.
4. Put `PRIVACY.md` on GitHub first, as the form links to it.

## Pricing and availability

- Price: Free
- Markets: all. **Owner:** confirm.

## Properties

| Question | Answer |
|---|---|
| Category | Utilities + tools |
| Subcategory | None. The two offered, Backup + manage and File managers, do not fit |
| Does it access, collect or transmit personal information? | Suggested: **Yes**. It sends nothing, but it reads and keeps device names and Bluetooth addresses on the PC, and people often put their own name in the name of a Bluetooth device. **Owner:** decide |
| Privacy policy | https://github.com/jrandall99/battery-tray/blob/main/PRIVACY.md (needed whichever answer is given, as Microsoft asks for one from every desktop app, policy 10.5.1) |
| Website | https://github.com/jrandall99/battery-tray |
| Support contact | https://github.com/jrandall99/battery-tray/issues |
| Phone number and address | **Owner.** Microsoft says these are generally not shown to customers. They are optional for individual accounts, and needed for company accounts that offer the app in France |
| System requirements | Leave blank |

Product declarations:

| Declaration | Answer |
|---|---|
| Lets people make purchases outside the Store's system | No. There is nothing to buy |
| Tested to meet accessibility guidelines | No. It has not been tested for this |
| Can be installed to other drives | Yes, ticked by default |
| Windows can include its data in OneDrive backups | **Untick it.** It is ticked by default, and the privacy page says history stays on the PC |
| Recording and broadcasting clips | No. That is for games |
| Pen and ink | No |
| Generative AI features | No |

## Age ratings

A questionnaire from the ratings body IARC. Microsoft does not publish its exact questions, so these are the answers to expect.

- Type of app: the choice for utilities, not a game
- Violence, fear, sexual content, bad language, drugs, gambling: no
- People talking to each other or sharing content: no
- Sharing location or personal information with others: no
- Buying anything: no
- Web browser or open access to the internet: no. One button opens the project page in the person's own browser

**Owner:** answer it in person. Microsoft shares the publisher name and email address with IARC, and IARC emails a confirmation.

## Store listing, English (United Kingdom)

### Product name

Choose **GearJuice**, with nothing added. The policies say a name must not contain marketing or descriptive text (10.1.1), so words such as "battery level" cannot go next to it. These fields do that job instead: the short description, the first line of the description, the keywords, and the spelling "Gear Juice" as the sort title.

### Description

Limit 10,000 characters, plain text, no web addresses. Required.

```text
GearJuice shows how much battery your wireless mouse, keyboard, headset and controller have left, and about how long it will last.

Don't run dry. Your gear runs on juice, and this tells you what needs a top-up before it cuts out in the middle of something. It finds your devices by itself, keeps a history of each one, and works without the makers' own apps running.

WHAT'S IN THE GLASS

- History for each device over a day, a week or a month, with charging shown
- Time left for every device that reports a percentage, or time until full while it charges
- Four styles of taskbar strip that find an empty space by themselves
- A pop-up card with the level, the time left and the last day, when you rest the mouse on a device in the strip or the widget
- An overlay for full-screen games, always there or only when something is low
- A desktop widget in five layouts
- Alerts when a battery is low, nearly empty, down to about an hour or fully charged
- Your own colours, warning levels and device names, in light or dark

The strip, overlay, widget and alerts are off until you turn them on, so it stays as simple as you like.

NOTHING ADDED

No account, no adverts, no tracking, and no internet connection of its own. Your history stays on your PC, and you can clear it at any time.

HOW LONG THE JUICE LASTS

Time left is an estimate. The app learns it from how you use each device, so it needs some days of use before it settles.

WHAT THE COLOURS MEAN

White means on battery and all fine. Green means charging or full. Amber means 30% or below, and red means 15% or below. On a light taskbar, white becomes dark grey. You can change the colours and the levels.

GETTING STARTED

Windows hides new icons at first. Click the small arrow next to the clock, then drag them onto the taskbar. Left click an icon to open the window, where everything else is turned on. Closing the window leaves the app running. To stop it, right click an icon and choose Exit.

For the overlay, set your game to borderless or windowed full screen.

WHICH DEVICES WORK

Switch your device on and it should appear by itself. Support varies by model, as every maker reports the battery in its own way, and some devices do not report it at all. Xbox controllers only give a rough level, so they have no time left. PlayStation controllers work on a cable, or on Bluetooth while Steam or a game is using them. Bluetooth devices work when Windows itself knows their battery level.

If yours does not show up or looks wrong, please say so through the support link on this page. Copy device report, on the Devices page, gives the details needed to add it.

Free and open source. This is an unofficial app, not connected to any device maker.
```

### What's new in this version

Limit 1,500 characters. **Leave this blank for the first upload**, as Microsoft asks. The text below suits the 4.0 release on GitHub. The first line is only for people who used the old downloaded version, so leave it out of any Store update.

```text
Version 4.0

Battery Tray is now called GearJuice. Exit the old app and start the new one, and your settings and history come with you

- History: a chart for each device over 24 hours, 7 days or 30 days, with charging shown
- Time left: an estimate for each device that reports a percentage. It needs some days of use to learn
- Taskbar strip: four styles that find an empty space by themselves. Turn it on from the Taskbar page
- Pop-up card: rest the mouse on a device in the strip or the widget to see its level, time left and last day
- Game overlay: batteries in a corner of a full-screen game, always or only when low, and a Ctrl+Alt+B shortcut. Turn them on from the In games page
- More alerts: nearly empty, about an hour left and fully charged
- Widget: more layouts, and time left
- Microphone: the strip can show whether it is muted in Windows, and switch it. It never listens
- Solid or outlined device shapes
```

### Product features

Up to 20, each 200 characters or fewer. One per box, without bullets, as the Store adds them.

```text
Battery history for each device over a day, a week or a month, with charging shown
Time left for every device that reports a percentage, learned from how you use it
Four taskbar styles that find an empty space by themselves
Pop-up card with the level, time left and last day
Overlay for full-screen games, always or only when a battery is low
Desktop widget in five layouts
Alerts for low, nearly empty, about an hour left and fully charged
Colours that show what is charging or running low
Finds devices by itself, without the makers' own apps
Shows whether your microphone is muted in Windows, and switches it with a click
Light and dark, with your own colours, warning levels and device names
No account, no adverts and no internet connection of its own
Free and open source
```

### Pictures

At least one is required, four or more are recommended and 10 is the most. PNG, 1366 x 768 or larger, up to 50 MB. A caption can have 200 characters.

The five in `screenshots` are ready to upload, all 1920 x 1080. Upload them in this order:

| Picture | Caption |
|---|---|
| `1-dont-run-dry.png` | Juice stats for your wireless gear, right on the taskbar |
| `2-time-left.png` | Rest the mouse on a device to see its level, time left and last day |
| `3-taskbar-styles.png` | Four taskbar styles that find an empty space by themselves |
| `4-in-games.png` | Batteries over a full-screen game, always or only when one is low |
| `5-history.png` | History for each device over a day, a week or a month, with charging shown |

Microsoft advises against added logos and marketing messages on pictures, and suggests keeping anything important in the top two thirds. This is given as advice for the best display, not as a condition, but these pictures do have a logo and a headline. If the Store ever objects, plain pictures of the app are the replacement.

### Store logos

Optional, PNG, up to 50 MB each. The two in `logos` fit these fields:

| Picture | Field |
|---|---|
| `store-300.png` | 1:1 App tile icon (300 x 300). Strongly recommended, and used in place of the icon in the package |
| `store-1080.png` | 1:1 box art (1080 x 1080). Microsoft says this is for games, so it can be left out |

Leave 2:3 poster art empty. It is for games too.

### Short description

Limit 1,000 characters, but keep it under 270, as some views cut it off there. It appears above the description, so the wording differs.

```text
Juice stats for your wireless gear: battery levels for your mouse, keyboard, headset and controller, by the clock, on the taskbar, on the desktop or over a game. With time left, history and alerts, so you don't run dry. No account and no adverts.
```

### Additional system requirements

Up to 11 each for minimum and recommended, each 200 characters or fewer. Under minimum:

```text
A wireless mouse, keyboard, headset or controller that reports its battery level
```

### Keywords

These used to be called search terms. Up to 7, each 40 characters or fewer, with no more than 21 different words in all. No prices, no other products and no brand names.

```text
battery level
wireless mouse battery
keyboard battery
headset battery
controller battery
battery history
taskbar widget
```

### Other fields

| Field | Limit | Answer |
|---|---|---|
| Sort title | 255 characters | Gear Juice. Microsoft offers this field for other ways to spell the name, so people who type it as two words can find it |
| Short title, voice title | 50 and 255 characters | Leave blank. They are for Xbox |
| Copyright and trademark info | 200 characters | **Owner.** Optional. The licence file has the copyright line |
| Additional license terms | 10,000 characters, or one link | https://github.com/jrandall99/battery-tray/blob/main/LICENSE (if left blank, Microsoft's standard terms apply). **Owner:** confirm |
| Developed by | 255 characters | **Owner.** Optional. The publisher name is always shown |

## Submission options

Publishing: **Owner.** Choose **Don't publish this submission until I select Publish now** to pick the moment, or leave the default to go live once it passes.

Microsoft's pages give no limit for the two boxes below.

### Why the app needs runFullTrust

```text
GearJuice is a normal Windows desktop app (.NET Framework, WPF and Windows Forms), packaged as MSIX. It is not a sandboxed app, so it needs runFullTrust to run at all.

It uses this to:
- ask connected wireless devices for their battery level through the Windows HID functions, and read the levels Windows holds for Bluetooth devices and Xbox controllers
- show icons in the notification area
- place an optional strip of batteries over an empty part of the taskbar, which it finds through UI Automation
- show an optional overlay when a full-screen window is in front, and an optional keyboard shortcut for it
- show and switch the Windows mute setting of the microphone, if the user turns that on. It does not capture any sound

It does not ask for administrator rights, install drivers or services, put code into other programs, change any wireless device's settings, or make internet connections.
```

### Notes for certification

```text
Thank you for testing GearJuice. No account, sign-in or internet connection is needed.

Where it is: the window opens the first time the app is started. After that the app runs in the notification area next to the clock, and Windows may place its icon behind the small arrow there. Left click the icon for the window, right click for a menu with Exit. Closing the window leaves the app running on purpose, and it says so once. Starting the app again also opens the window.

Without a wireless device: the app runs and every page opens, but there are no levels or history to show. The Taskbar and In games pages show samples of the strip and the overlay. To see the strip itself, connect a microphone, pick a strip style on the Taskbar page and turn on Microphone there.

With a wireless device: an Xbox wireless controller is the easiest to test with. Windows only gives a rough level for it, so it shows a word such as Medium, or just its first letter in the small icon, and has no time left. A Bluetooth device whose battery level Windows shows gives a percentage.

- Strip: Taskbar page, pick a style. Rest the mouse on a device in it for the pop-up card.
- Overlay: In games page, choose Always, then open something full screen. Some games cover it in exclusive full screen, so use borderless or windowed full screen. Or turn on the shortcut and press Ctrl+Alt+B.
- Widget: Widget page, first switch.
- Alerts: Alerts page, Low battery alerts.

Time left is an estimate learned from use. It needs some days to settle, so a new installation says "Still learning". That is expected.

The app starts with Windows through a declared startup task, which can be turned off on the General page or in Windows settings.
```
