# Ball Speed HUD

A minimal live ball-speed readout for **Rocket League** that works **online, with Easy Anti-Cheat on**.

Since EAC arrived, BakkesMod plugins can't run in online matches. Ball Speed HUD takes a different route: it never touches the game. It reads Rocket League's **official Stats API** (the local data feed Psyonix provides for stream overlays) and draws the speed in a click-through overlay on top of the game.

## Features

- **Live ball speed** in km/h or mph, updated up to 60 times a second
- **Goal speed** shown privately when anyone scores, drawn on your screen only (nobody else in the lobby sees it). Replays don't trigger it twice.
- **Recent top speed** (optional): a small "top" line with the fastest hit from the last 3, 5, 7 or 10 seconds, so you can still read a big hit after it's gone
- **Classic** pixel font that looks like the old in-game plugin readout, plus 10 regular fonts
- Styles: Minimal, Pill, Meter, Clean, Arcade
- Any color, size, opacity, decimal places, and screen position (9 spots or drag it anywhere), on your main screen, another screen, or whichever screen the game is on
- **Show/hide button** you can press in-game: any key, mouse side button or controller button, as toggle or hold-to-show
- Hides itself in menus, has a tray icon, and can start with Windows

## Install

1. Download `BallSpeedHUD.exe` from [Releases](../../releases). It's a single file with nothing to install; it needs Windows 10/11 (uses the built-in .NET Framework 4).
2. Run it. The settings menu opens the first time.
3. Under **Game connection**, if it says the game only sends 1 update per second: close Rocket League, click **Set live updates to 60 / sec**, then start the game again. You only need to do this once.
4. In Rocket League, set **Display Mode** to **Borderless** or **Windowed** (Settings > Video). Overlays can't draw over exclusive Fullscreen.

Windows SmartScreen may warn about an unknown app, because the exe isn't code-signed. You can build it yourself from source instead (see below).

## Controls

| | |
|---|---|
| `Ctrl+Shift+B` | Open settings |
| `Ctrl+Shift+H` | Hide / show the HUD |
| Your button | Set one under **Extras > Set button** |
| Tray icon | Right-click for Settings / Quit |

## How it works

Rocket League exposes match data on `127.0.0.1:49123` through its Stats API. The game writes the API's settings to `Documents\My Games\Rocket League\TAGame\Config\TAStatsAPI.ini`. The only change this app ever makes there is `PacketSendRate`, and only when you click the button (it keeps a `.bak` copy first).

Nothing is injected into the game and no game memory is read, which is why it runs alongside Easy Anti-Cheat. That said, this is an unofficial tool; use it at your own risk.

The in-game button only *reads* whether a key or controller button is held (the same way any hotkey app does). It never blocks or sends input, so pick a button you don't use in Rocket League.

## Build from source

No SDK needed: the C# compiler ships with Windows.

```powershell
.\build.ps1
```

This compiles `src\BallSpeedHUD.cs` into `BallSpeedHUD.exe`.

## Disclaimer

Not made by, affiliated with, or endorsed by Psyonix or Epic Games. Rocket League is a trademark of Psyonix LLC.

## License

[MIT](LICENSE)
