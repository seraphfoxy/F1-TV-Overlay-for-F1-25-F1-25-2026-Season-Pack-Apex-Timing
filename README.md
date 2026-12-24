# Apex Timing Tower — Broadcast Edition

Portable Windows timing overlay for EA SPORTS F1 25 and the 2026 Season Pack. This independent fan project uses the game's UDP output.

## Start

1. Download the portable ZIP from [Releases](../../releases), extract it, and run `ApexTiming.exe`. Windows 10/11 includes the .NET Framework used by the app.
2. In the game, enable UDP telemetry. For the same PC use IP `127.0.0.1`, port `20777`, and Broadcast Mode off.
3. Select the 2025 or 2026 UDP format in the game. The overlay detects the format automatically.
4. Enter a session and check for live data. Use borderless or windowed mode if exclusive fullscreen hides the overlay.

## Display options

Use **Names** to choose full name, surname or three letters. **Fastest lap** offers an icon, purple time, both or hidden. In race gap view, purple-time mode shows the fastest driver's best lap with an FL label. The other rotating views retain their own statistics.

Timing values, tyre changes, sector colors, badges, race-control banners and position changes animate when their data changes. Qualifying sector bars can be turned off separately.

## Controls

| Shortcut | Action |
| --- | --- |
| Ctrl + Alt + O | Show or hide the tower |
| Ctrl + Alt + S | Open settings |
| Ctrl + Alt + L | Toggle click-through |
| Ctrl + Alt + V | Change the timing view |

Drag the tower to move it. Drag its lower-right corner to resize it. Settings are saved next to the executable in `ApexTiming-Community.ini`.

## Broadcast views

- Qualifying displays garage and out-lap states, knockout zones, completed times and optional live comparisons.
- Enable **Qualifying cards** for three horizontal live sector cards.
- Race views cycle through gaps, last laps, pit stops, tyre age and positions gained or lost from the grid.
- **Show events** controls race-control banners and notices. **Show leader estimate** controls estimated gaps and the qualifying comparison panel.
- Weather, panel opacity, scale, position and background-only opacity are adjustable.

## Data limits

A tilde marks an estimate. The game supplies some event details only when available. Sector warnings are inferred from marshal-zone boundaries, and a collision or penalty reason is shown when the corresponding UDP event is received. Pit-stop time is displayed when the game reports it. The game does not provide complete race-control messages or a precise crash location in every packet. Some online telemetry may be restricted.

## Build and test

From PowerShell in this folder:

~~~powershell
.\build.ps1
.\build.ps1 -Console -Output .\build\ApexTimingTest.exe
.\build\ApexTimingTest.exe --selftest
~~~

The compiler ships with the Windows .NET Framework. The regular build is written to `build\ApexTiming.exe`. The self-tests exercise synthetic 2025/2026 packets, transitions, rendering and local UDP receipt.

## Assets and licensing

The source code is available under the MIT license in `LICENSE`. Third-party names, logos and trademarks remain the property of their owners. See [ASSETS.md](ASSETS.md). This project is independent and has no affiliation with Formula 1, EA, or the teams.

![Broadcast preview using sample data](docs/broadcast-preview.png)


## Earlier in-game screenshots

The race view above shows the timing tower during a safety car at Las Vegas.

<details>
<summary>Qualifying — Baku</summary>

### Garage and weather

![Qualifying tower in the garage](docs/qualifying-garage.png)

### Transparency

![Semi-transparent qualifying tower on track](docs/qualifying-opacity.png)

### Live sectors and timing

![Qualifying sector colours and timing](docs/qualifying.png)

</details>

<details>
<summary>Race events — Las Vegas</summary>

### Overtake notification

![Race timing with an overtake notification](docs/race-events.png)

### Pit lane

![Race timing with a pit-lane notification](docs/race-pit-lane.png)

### Penalty served

![Race timing with a penalty-served notification](docs/race-penalty.png)

</details>



## Broadcast Edition — In-Game Screenshots

### Garage
![Garage](docs/Screenshot%202026-12-24%20154135.png)

### Qualifying
![Qualifying](docs/Screenshot%202026-12-24%20154230.png)

### Yellow Flag
![Yellow Flag](docs/Screenshot%202026-12-24%20154305.png)

### Green Flag
![Green Flag](docs/Screenshot%202026-12-24%20154512.png)

### Live Sector Cards
![Qualifying Cards](docs/Screenshot%202026-12-24%20155203.png)

### Virtual Safety Car
![VSC](docs/Screenshot%202026-12-24%20155429.png)

### Pit Stop
![Pit Stop](docs/Screenshot%202026-12-24%20155655.png)
