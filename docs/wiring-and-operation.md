# Wiring and operation

## Pressure path

The transmitter is `4-20 mA`, but this project assumes your external converter already turns that into `0-5 V`. The firmware then maps:

- `0 V` -> `0 bar`
- `5 V` -> `10 bar`

If the real converter outputs a shifted range or needs trim, update the scaling in:

- `firmware/PressureValveController/PressureValveController.ino`
- `src/PressureValveDashboard.Core/Services/PressureMath.cs`

## Valve semantics

The UI uses process terms:

- `Open Valve`: energize the relay
- `Close Valve`: de-energize the relay

Because the solenoid valve is normally closed, the safe state is:

- relay de-energized
- valve closed

## Firmware update flow

When the operator clicks `Update Firmware`, the app:

1. sends `VALVE,SAFE_OFF` if connected
2. disconnects the serial session
3. runs `avrdude` against the selected COM port
4. reports success or failure
5. allows the operator to reconnect
