# Pressure Valve Dashboard

This repository contains a Windows WPF dashboard and Arduino Uno firmware for a pressure transmitter + solenoid valve setup.

## What it does

- shows live pressure from the Arduino with a rolling 10-second chart
- displays current pressure in `bar`, converter voltage, and raw ADC value
- opens or closes a normally closed solenoid valve through a relay output
- connects to the Arduino over a selected COM port
- flashes bundled firmware to the Arduino with `avrdude`
- falls back to `arduino-cli` for upload if `avrdude` is not available

## Hardware defaults

- Arduino board: `Uno R3`
- pressure input: `A0`
- relay output: `D8`
- relay logic: `active HIGH`
- transmitter scaling after your converter: `0-5 V = 0-10 bar`

## Wiring summary

- pressure converter `0-5V out` -> Arduino `A0`
- pressure converter ground -> Arduino `GND`
- relay input -> Arduino `D8`
- relay VCC/GND -> suitable Arduino relay supply
- solenoid valve wired through the relay so the valve is normally closed when the relay is not energized

## Serial protocol

The firmware uses `115200 8N1`.

Telemetry from Arduino:

- `TEL,<millis>,<rawAdc>,<volts>,<pressureBar>,<valveOpen>,<relayEnergized>`

Commands from app:

- `IDENTIFY`
- `PING`
- `VALVE,OPEN`
- `VALVE,CLOSE`
- `VALVE,SAFE_OFF`

Responses from firmware:

- `HELLO,PressureValveController,<fwVersion>,UNO`
- `ACK,VALVE,OPEN`
- `ACK,VALVE,CLOSE`
- `ACK,VALVE,SAFE_OFF`
- `ERR,<message>`

## Build the desktop app

1. Install the .NET 8 SDK.
2. Restore and build:

```powershell
dotnet restore
dotnet build .\PressureValveDashboard.sln
```

## Run the app

From a Bash shell such as Git Bash or WSL:

```sh
./run.sh
```

The script launches `src/PressureValveDashboard.App` directly and will also use `C:\Program Files\dotnet\dotnet.exe` automatically if `dotnet` is not already on your `PATH`.

## Publish to GitHub

This project is ready to live in a personal GitHub repository. A Windows GitHub Actions workflow is included at `.github/workflows/windows-ci.yml` so pushes and pull requests will automatically build the solution and run the tests.

1. Install Git for Windows.
2. Create a new empty GitHub repository in your personal account.
3. Initialize and push this folder:

```powershell
git init
git add .
git commit -m "Initial commit"
git branch -M main
git remote add origin https://github.com/<your-username>/pressure-valve-dashboard.git
git push -u origin main
```

If you prefer GitHub Desktop, you can also add this folder as an existing repository after running `git init`, then publish it from the desktop UI.

## Create a distributable release

To build a Windows release bundle locally as `v1.0.0`:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\publish-release.ps1 -Version 1.0.0
```

That produces:

- `artifacts\release\PressureValveDashboard-1.0.0-win-x64\`
- `artifacts\release\PressureValveDashboard-1.0.0-win-x64.zip`

Your friends can unzip the package and run `PressureValveDashboard.exe`.

If you push a Git tag such as `v1.0.0`, GitHub Actions will also build the same Windows release zip automatically and attach it to a GitHub Release.

## Build the firmware bundle

1. Install `arduino-cli`.
2. Install the Uno core:

```powershell
arduino-cli core update-index
arduino-cli core install arduino:avr
```

3. Compile and copy the bundled hex:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-firmware.ps1
```

4. Copy `avrdude` into the bundle folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\copy-avrdude.ps1
```

## Notes

- The desktop app enforces safe/off on disconnect and before firmware updates.
- The firmware also forces safe/off if heartbeats stop for more than 2 seconds.
- Runtime firmware updates do not require Arduino IDE. The app first uses bundled `avrdude` and only falls back to `arduino-cli` if needed.
- This repo currently assumes a direct `0-5 V` signal into the Uno analog input. If your converter needs calibration, adjust the scaling in the firmware and the shared `PressureMath` helper.
