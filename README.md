# Apex Timing Tower

A compact, always-on-top timing overlay for **EA SPORTS F1 25** and its **2026 Season Pack**. It reads the game's UDP telemetry and displays a live tower with up to 22 drivers.

![Apex Timing Tower during a Las Vegas race](docs/race.png)

## Features

- Driver codes or full names, team colors, and detailed team logos
- Live qualifying deltas and estimated positions, sector colors, and knockout comparisons
- Rotating lap times, gaps, tyre age, and pit-stop counts
- Race-control events, weather, track and air temperatures, and rain forecasts
- Adjustable size, position, and opacity, including a background-only mode
- Always-on-top overlay with optional click-through
- Automatic support for 2025 and 2026 UDP formats

## Screenshots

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


## Run

1. Download the Windows executable from the project's **Releases** page, if a release has been published.
2. Run the executable. No separate installer is required on Windows 10 or 11.
3. In the game, open **Settings → UDP Telemetry**. Enable UDP telemetry and use IP **127.0.0.1**, port **20777**, and **Broadcast Mode: Off** when running on the same PC.
4. Select either the 2025 or 2026 UDP format in the game. The overlay detects the format automatically.
5. Enter a session and check that the settings window shows **Live**. Select **Return to game**.

Use the game's windowed or borderless mode if the overlay is hidden in exclusive fullscreen. If using a console, set the telemetry destination to the Windows PC's local IP address. If you change the port, use the same value in the game and the overlay.

## Controls

| Shortcut | Action |
| --- | --- |
| Ctrl + Alt + O | Show or hide the overlay |
| Ctrl + Alt + S | Open settings |
| Ctrl + Alt + L | Toggle click-through |
| Ctrl + Alt + V | Cycle the displayed columns |

Drag the tower to move it. Drag the bottom-right corner to resize it. Settings are saved in `ApexTiming-Community.ini` beside the executable.

Enable **Background only** to keep names, badges, deltas, and sector indicators vivid while adjusting panel opacity. The default opacity mode affects the whole window.

## Timing notes

The official qualifying order uses completed valid laps. A `~` marks an estimated live delta or position. Live estimates depend on available reference data. Short qualifying has no knockout cutoff. Weather and events depend on what the game sends.

## Build from source

The project uses Windows Forms and the Windows .NET Framework C# compiler. From PowerShell in the project directory, run

```powershell
.\build.ps1
```

The executable is written to `build\ApexTiming.exe`. To run the included automated checks

```powershell
.\build.ps1 -Console -Output .\build\ApexTimingTest.exe
.\build\ApexTimingTest.exe --selftest
```

Tests cover sample 2025/2026 packets, qualifying transitions, local UDP receipt, and layered-window rendering. A live game session still needs manual verification.

## Team images

The 2025 and 2026 team images are embedded in the executable. The source images are in `logos`. You can override an image by placing a matching PNG in a `logos` directory beside the executable and restarting the app. See [ASSETS.md](ASSETS.md) for filenames and attribution.

Apex Timing Tower is an independent fan project. It is not affiliated with or endorsed by Formula 1, EA, or the teams. Names and marks belong to their respective owners.
