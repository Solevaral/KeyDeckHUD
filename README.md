# KeyDeckHUD

A transparent keyboard and mouse overlay for Windows screen sharing. Clicks pass through the overlay to the application underneath.

![Keyboard with W, D and the left mouse button pressed](preview.png)

## Start

Download **KeyDeckHUD.exe** from [Releases](https://github.com/Solevaral/KeyDeckHUD/releases/latest) and run it on 64-bit Windows 10 or 11 with .NET Framework 4.8. No installer is required.

In Discord, share the display containing the overlay. Sharing an individual game window can leave the overlay out. Use borderless windowed mode if the game covers the overlay.

**Press Ctrl+Alt+F10 to hide the overlay and pause visualization before typing passwords or private messages.** Double-click the tray icon if another application uses that shortcut. The overlay displays input across applications. It does not save keystrokes or transmit them over the network.

## Controls

Right-click the tray icon to change the display, corner or scale, or to exit. Clear **Keyboard and arrows** to switch to a small gaming layout with movement keys and mouse buttons. Settings reset on exit.

The default layout shows the main ANSI keyboard, Esc, arrow keys and three mouse buttons. The middle mouse button shows an up or down arrow for 220 ms after a wheel step. Clicking the wheel lights the button independently. Letter and punctuation labels follow the foreground window's keyboard layout. The highlighted movement positions stay fixed when the language changes. Labels show unmodified keys, independent of Shift and Caps Lock. The overlay uses Windows Raw Input for the main keyboard and polls button states for the mouse and small layout.

## Build

Run the following command in PowerShell from the repository directory. The script uses the C# compiler included with the 64-bit .NET Framework.

```powershell
.\build.ps1
```

The output is KeyDeckHUD.exe. Run `.\KeyDeckHUD.exe preview` to render sample PNGs for the keyboard layouts loaded in Windows. The samples use simulated key presses.
