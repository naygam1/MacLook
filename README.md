# Mac Look

Makes Windows 11 look and work like macOS: a glass dock, a menu bar at the top, round window buttons, Mission Control, widgets, a control
center and a search that finds everything. One small program, and when you turn it off, your normal Windows is back.

![The desktop with dock, menu bar, widgets and settings](docs/desktop.jpg)

## What it does

- **Dock:** icons grow under the mouse and bounce when an app opens. Windows get sucked into it with the genie effect. Bottom, left or right, in any size and color.
- **Menu bar:** on every screen, with the menus of the app in front. Your hidden tray icons unfold behind the « arrows.
- **Round window buttons:** red, yellow and green at the top left of your windows, instead of Windows' own.
- **Mission Control:** Ctrl and ↑ shows all open windows side by side, Ctrl and ↓ those of the app in front. No arrow keys? Choose your own keys in the settings, or use a hot corner.
- **Stage Manager:** the app you use stands alone in the middle, the others wait at the side as small live pictures. Click one to switch, or drag it in to use both. Turn it on in the control center.
- **Search:** finds apps, files, settings and actions such as "lock screen".
- **Control center:** dark mode, music, brightness, sound, focus, microphone, screenshots and screen recording with sound.
- **Widgets:** clock, calendar, weather, reminders, notes, timer, music, photos, system, network, storage and screen time. Click the time at the top right, then **Edit Widgets**, to add some. Drag them where you like.
- **Settings:** change the glass, colors, icons, sizes and shortcuts.

![Widgets: clock, notes, timer, network, screen time, music and storage](docs/widgets.jpg)

![Stage Manager: one app in the middle, the others wait at the side](docs/stage.jpg)

![The control center in dark mode](docs/controls.jpg)

![The search](docs/search.jpg)

## What you need

Windows 11, version 24H2 or newer (64-bit). You can see your version under Settings, System, About.

## Install it

1. [Download the zip](https://github.com/naygam1/MacLook/releases/latest/download/MacLook.zip).
2. Right-click it, choose **Extract All**, and pick a normal folder like `C:\MacLook`.
3. Open the new folder, then `app`, and double-click **MacLook**. If Windows says it protected your PC, click **More info**, then **Run anyway**. It says that about every program that is not signed.
   On PCs with **Smart App Control** turned on, Windows does not let unsigned programs run at all, so Mac Look does not work there.

The Windows taskbar disappears while Mac Look runs, and Mac Look starts with Windows from now on. To keep an app in the dock, right-click its
icon and choose **Keep in Dock**.

## Turn it off or remove it

Click the gear in the dock, then **General** and **Turn off Mac Look**. The Windows taskbar comes back. You can start it again from the Start menu.

To remove it, turn it off, then delete its folder and **Mac Look** in the Start menu.

## Good to know

- It is new and has only run on a few PCs so far. If something looks wrong on yours, [write it here](https://github.com/naygam1/MacLook/issues) and add what the file `log.txt` in its folder says.
- If it ever crashes or freezes, the Windows taskbar comes back and Mac Look starts again, all by itself.
- While a full-screen game runs, it stays out of the way.
- Your settings stay in its own folder. It only goes online for the weather, and asks for the city you picked.
- Screen time only counts while its widget is on the desktop, forgets everything the next day, and never leaves your PC.
- To update, turn it off and unzip the new version over the old one. Your settings stay.

## Build it yourself

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then run `powershell -ExecutionPolicy Bypass -File build.ps1`.

## Credits

Weather by [Open-Meteo](https://open-meteo.com) (CC BY 4.0). Text in [Inter](https://rsms.me/inter/) (OFL), symbols from
[Framework7 Icons](https://framework7.io/icons/) (MIT), drawn with [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (MIT).

Not made by Apple and not connected with it. Mac and macOS are trademarks of Apple Inc.
