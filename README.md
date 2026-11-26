# Hot Lap Party

**Your simulator. Your friends. One leaderboard.**

Free, local-first sim racing lap challenges.

*Presented by [Focus Sim Racing](https://focussimracing.com).*

**[Download Hot Lap Party for Windows](https://github.com/theschnitz24/Hot-Lap-Party-presented-by-Focus-Sim-Racing/releases/download/v0.1.0-alpha/HotLapParty-Setup-v0.1.0.exe)** · [Release notes and checksum](https://github.com/theschnitz24/Hot-Lap-Party-presented-by-Focus-Sim-Racing/releases/tag/v0.1.0-alpha)

## Turn your simulator into a hot lap competition

Hot Lap Party makes it easy to run a friendly competition at home, in a showroom, or at a sim racing event. Drivers sign in, take turns on a simulator, and compete for the fastest lap. Guests can follow the leaderboard on their phones or on a separate TV.

No accounts, subscriptions, cloud service, or specific wheelbase or pedal brand required.

<!-- screenshots:start -->
## Screenshots

A Hot Lap Party Demo session with five fictional drivers and 14 generated laps. The QR code and network address are examples.

### Party setup

![Party setup with Demo selected](docs/screenshots/desktop-setup.png)

### Driver sign-in

![Demo driver sign-in with QR invite and TV controls](docs/screenshots/desktop-sign-in.png)

### Leaderboard

![Demo leaderboard with five ranked drivers](docs/screenshots/desktop-leaderboard.png)

### Spectator display

![TV spectator view of the Demo leaderboard](docs/screenshots/spectator-display.png)
<!-- screenshots:end -->

## Windows alpha

Version 0.1.0 alpha is available as a Windows x64 installer. See [Developer build](#developer-build) to build from source. The app requires Microsoft Edge WebView2 Runtime.

Installers built from the current sources are unsigned and Windows may display a SmartScreen warning.

## Supported simulators

| Simulator | Status |
| --- | --- |
| iRacing | Live lap capture verified in initial on-track testing |
| Assetto Corsa (original) | Experimental integration; live validation pending |
| Demo | Simulated lap times for exploring the app without a game |

## How to play

1. Open Hot Lap Party and start a new party.
2. Enter a party name and select your simulator.
3. Sign in as a new driver or select your name from the returning-driver list.
4. Start driving. The first timing-line crossing after a reset or driver change is ignored so incomplete laps aren't counted.
5. Complete clean laps and watch the leaderboard update.
6. Pass the simulator to another driver when safely stopped in the pits or disconnected.

Each car and track combination has its own leaderboard. Change the car, the track, or both, and the first recorded lap for that combination starts a new leaderboard. Earlier leaderboards stay available for the current party. Use the **Track / car leaderboard** dropdown to see them, or return to a previous combination to keep adding laps to its leaderboard.

## Features

- Automatic lap timing from supported game telemetry.
- Ranked personal bests, with one leaderboard entry per driver and car/track combination.
- Returning-driver selection and duplicate-name confirmation.
- Mobile sign-in and live results via QR code.
- Printable QR invitation sign.
- Read-only TV and secondary-monitor display.
- Local CSV results export and host lap removal.
- Local operation without a cloud account.

## Phones, tablets and TVs

Connect devices to the same trusted local network as the simulator PC. If Windows Firewall prompts for network access, allow it on private networks only. Select the correct LAN address in Hot Lap Party if more than one is available.

**Phones and tablets:** scan the QR code on the Sign in tab to join or view the leaderboard.

**TV or secondary monitor:** use the TV Display section beneath the desktop QR code. Enter the displayed address in a compatible smart TV browser (for example, `http://192.0.2.10:8765/tv`) or open the display on a second monitor. The address stays the same while the PC's IP address is unchanged, and the display follows new parties automatically. Actual smart TV browser compatibility is not yet validated. Apple TV users can mirror an iPhone or iPad via AirPlay; there is no native tvOS app.

## Privacy and party data

Hot Lap Party saves only the current party in `%LOCALAPPDATA%/HotLapParty/current.json`. Ending a party preserves its results until another party starts. Starting a new party replaces previous results and invalidates the old guest invitation. Export a CSV first if you want to keep the results.

No party data is sent to a cloud service. Local guest invitations are bearer links, not identity authentication. Anyone with access to the read-only TV view on the directly attached subnet can see the current party and its results. Use a trusted private network; do not expose the server to the internet.

## Alpha limitations

iRacing live timing has been verified in initial testing, but broader session, driver handoff and incident validation remains necessary. The game readers do not provide universally authoritative previous-lap validity through the current fields. Observed incidents and pit laps are conservatively excluded, but results are provisional rather than certified or anti-cheat protected. Demo results are separate from real game results. Assetto Corsa and smart TV compatibility still need live testing. Game licenses are not included.

Please report reproducible problems through [GitHub Issues](https://github.com/theschnitz24/Hot-Lap-Party-presented-by-Focus-Sim-Racing/issues), including the game, session type, car, track and relevant telemetry diagnostics. Do not include private invitation links.

## Developer build

Requires Windows x64, .NET 10 SDK and Microsoft Edge WebView2 Runtime.

Clone the repository or download the source ZIP, then run from the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This runs regression tests and publishes `dist/single-file/HotLapParty.exe`. For a portable directory build, pass `-PortableFolder` and keep the entire output directory together.

To run directly from source:

```powershell
dotnet run --project src/HotLapParty
```

### Build the installer

Use an appropriately licensed Inno Setup 6 compiler. The build script can package the tested executable without rebuilding its telemetry code:

```powershell
powershell -ExecutionPolicy Bypass -File .\Build-Installer.ps1 -Payload .\dist\single-file\HotLapParty.exe
```

Output: `dist/installer/HotLapParty-Setup-v0.1.0.exe`.

The installer installs per user, creates shortcuts and preserves local party data on uninstall. The [Windows installer workflow](https://github.com/theschnitz24/Hot-Lap-Party-presented-by-Focus-Sim-Racing/actions/workflows/windows-installer.yml) is configured to build and package from source when manually triggered. Confirm the compiler and game integration terms, dependency notices for the built package, and a clean-PC installation before publishing an installer.

See [the test plan](docs/TEST-PLAN.md) for release gates.

## License and branding

Copyright © 2026 WCC Inc. d/b/a Focus Sim Racing.

Project source code is licensed under the [MIT License](LICENSE). WCC Inc. d/b/a Focus Sim Racing reserves its rights in the Focus Sim Racing name, logo, and brand artwork. Those Focus Sim Racing brand assets are outside the MIT license. See [third-party notices](licenses/README.md) for dependencies.

---

**Hot Lap Party — Free to play. Built for the love of racing.**

Presented by Focus Sim Racing.
