# Track Tycoon Simulator *(working title)*

A first-person simulation about running a go-kart track, built by hand. You carry every piece of track to its place, turn it
and snap it on. By day customers race on what you built; in the evening you change it.

| | |
|---|---|
| ![Fitting a corner piece to the open end of the track](docs/readme/fit-a-corner.jpg) | ![Customers wait at the ticket booth](docs/readme/ticket-booth.jpg) |
| ![Rental karts with drivers](docs/readme/rental-karts.jpg) | ![The board with the money of the first day](docs/readme/day-board.jpg) |

*The game is a grey box on purpose: art comes only after the whole loop has been proven. In-game texts are in Turkish for now.*

## What you do

- **Build in the evening.** Nothing places itself, and there is no timer: you end the evening when you are ready.
- **Close the lap.** The day cannot start until the track is one closed circuit.
- **Run the day.** Sell tickets, seat customers in the karts and watch what they think of your track.
- **Spend the money** on new pieces and karts; the order arrives by truck.
- **Drive it yourself** after closing.

## Status

In development, no release yet.

| Step | State |
|---|---|
| Track pieces, AI karts, building by hand, day cycle, customers and money | Built, with tests |
| Online co-op for up to 4 players | Planned, not started |
| Low-poly art | Planned, after the loop is proven |

The full plan is in [`docs/PIPELINE.md`](docs/PIPELINE.md) and the decisions in [`docs/DECISIONS.md`](docs/DECISIONS.md)
(both in Turkish).

## How it is built

- Unity 6000.3.25f1, URP, Input System, C#. Steam on Windows is the target platform.
- The rules (track connections, money, satisfaction) are plain C# in `Assets/_Project/Core`, without engine references.
- Open `Assets/_Project/Scenes/BuildLot.unity` to try building and the day cycle, or `KartTracks.unity` to watch AI karts on
  five test tracks.
- Tests: *Window > General > Test Runner*, EditMode and PlayMode.

## Türkçe

Birinci şahıs go-kart pisti işletme oyunu. Pisti parça parça kendi ellerinle kurarsın, gündüz müşteriler yarışır, akşam pisti
değiştirirsin. Şu an bilerek gri kutu; co-op ve görseller daha sonra gelecek.
