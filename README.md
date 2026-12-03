# Indoor Positioning Emulator

A small ASP.NET Core (.NET 8) service that emulates an indoor positioning system (UWB-style anchors and tags).
It streams X / Y / Z coordinates over WebSocket along predefined trajectories, so a frontend or AR module
can be developed without real hardware.

![demo](docs/emulator-demo.gif)

## Features

- **WebSocket stream** at `ws://localhost:5080/ws/positions`, one JSON message per tag per tick
- **Configurable trajectories** in `appsettings.json`: waypoints `[x, y, z]`, speed (m/s), mode `Loop` / `PingPong` / `Once`
- **Update rate** (1–100 Hz) and **Gaussian measurement noise** to mimic real sensor jitter
- **Per-client bounded queues**: a slow client never blocks the others (oldest messages are dropped)
- **Live web viewer** (`/`) showing anchors, planned paths, tag trails, Z height and the raw packet
- REST endpoints: `GET /api/scene`, `GET /api/status`, `POST /api/emulator/pause`, `POST /api/emulator/resume`, `GET /health`
- Unit tests for the trajectory math (xUnit)

## Packet format

```json
{ "type": "position", "seq": 831, "ts": 1796307071622, "tagId": "FORKLIFT-1", "x": 11.401, "y": 9.075, "z": 2.294 }
```

The packet is defined in one place (`Streaming/PositionPacket.cs`), so it can be changed to match the real
vendor specification without touching the simulation engine.

## Run

```bash
dotnet run --project src/PositioningEmulator.Api --urls http://localhost:5080
# open http://localhost:5080
dotnet test
```

## Project structure

```
src/PositioningEmulator.Api
  Simulation/Trajectory.cs      position = f(elapsed time), pure and testable
  Simulation/EmulatorWorker.cs  BackgroundService ticking at UpdateRateHz
  Simulation/EmulatorOptions.cs config binding + validation
  Streaming/WebSocketHub.cs     client registry and fan-out
  wwwroot/index.html            canvas viewer
tests/PositioningEmulator.Tests
```
