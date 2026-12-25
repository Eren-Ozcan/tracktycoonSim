# Track Tycoon Simulator: Decision log

`docs/PIPELINE.md` is the plan. This file records the decisions the pipeline asks for. A decision that is
replaced is not deleted; it is marked "superseded" and its number is not reused.

### D-001 (2026-12-23) Engine and project setup. Status: accepted
- Context: PIPELINE.md fixes the engine as Unity with C#. The machine has Unity 6000.3.25f1 installed with
  Windows build support.
- Decision: Unity 6000.3.25f1, Universal Render Pipeline (template `com.unity.template.urp-blank`),
  the Input System package for input, the Unity Test Framework for EditMode tests. The project is not
  linked to Unity Cloud.
- Consequences: the Built-in Render Pipeline is not used. Moving to Unity 6.7 or later is a deliberate
  upgrade step, not something that happens on open.

### D-002 (2026-12-23) Assembly layout. Status: accepted
- Context: game rules (money, track connection, satisfaction) must be scene-independent C# with tests, and
  only one authority may change game state.
- Decision: `TrackTycoon.Core` has `noEngineReferences` set, so rule code cannot touch `UnityEngine` at
  all. `TrackTycoon.Gameplay` holds MonoBehaviours and ScriptableObjects and references Core.
  `TrackTycoon.Player` references Core and the Input System. `TrackTycoon.Tests.EditMode` references Core
  and Gameplay. `TrackTycoon.Tests.PlayMode` references Player and the Input System test fixture; it was
  added in Step 0 to check walking and looking in the real scene with simulated input.
- Consequences: rules run in EditMode tests without a scene. Unity types such as `Vector3` are not
  available in Core; grid coordinates use plain integer structs. The mouse-look PlayMode test needs a
  locked cursor, so it is skipped in batch mode and runs only in an Editor with a focused Game view.

### D-003 (2026-12-23) Networking library for co-op. Status: accepted (to be proven in Step 6; not installed)
- Context: co-op for up to 4 players, the room creator is the authority, single player is a one-player
  room from the same code, friends join through Steam. Compared on 2026-12-23 from current documentation:
  Netcode for GameObjects, FishNet, Mirror, Photon Fusion 2, PurrNet.
- Decision: Netcode for GameObjects 2.14.x. Package registry, checked 2026-12-23: 2.14.0
  (2026-11-10) requires Unity 6000.0 or later; 3.x requires Unity 6000.7 and is not usable on 6000.3.
  Single player uses `SinglePlayerTransport` with `StartHost()`. Clients ask the host through server RPCs;
  the host owns money, day phase, track and customers. Local testing uses Multiplayer Play Mode.
- Runner-up: PurrNet (MIT), which ships its own Steam transport and a local transport for single player,
  but is a much smaller project maintained by few people.
- Risk: Netcode for GameObjects has no official Steam transport. The Steam transports live in Unity's
  community contributions repository with no support guarantee, and it was not verified that they work
  with 2.14.0 on Unity 6000.3.
- Consequences: Step 6 starts by proving host, invite and join over Steam between two accounts on two
  computers. If the community transport fails, stop and ask the user again before switching to PurrNet.
  No networking package is installed before Step 6.
  Until Step 6, gameplay code keeps state changes behind one authority class and thin request methods, so
  the library can still be swapped.
- Not chosen: FishNet (its offline transport is a paid Pro feature), Mirror (no stated support for Unity
  6000.3 in its README), Photon Fusion 2 (online play depends on Photon Cloud with CCU-based pricing).

### D-004 (2026-12-23) Track grid and piece sizes. Status: accepted
- Context: the size has to suit both carrying pieces by hand (Step 3) and AI karts passing each other
  (Step 2), and the final models (Step 9) are built to it.
- Decision: 4 m cells with a 3.6 m wide road, enough for two karts about 1.2 m wide. Straight and start
  line 1 cell, long straight 2 cells, left and right corner 2x2 cells (centre line radius 6 m), wide corner
  3x3 cells (radius 10 m) with its innermost cell left free. The values are in `TrackGrid` and
  `TrackPieceShape`; they are geometry shared by every piece, not balance numbers.
- Consequences: changing the cell size means rebuilding meshes, prefabs and every saved track.

### D-005 (2026-12-23) Pieces have no fixed direction. Status: accepted
- Context: with one-way pieces a player could fit a piece "backwards" and not see why it does not join.
- Decision: any end joins any other end. The start line alone sets the driving direction. Every piece still
  has an entry, an exit and a centre line, and the lap says which pieces are driven in reverse.
- Consequences: a left corner is a right corner turned around; both stay in the list because PIPELINE.md
  names both. One wide corner covers left and right.
- A valid track is one closed lap that uses every placed piece, with exactly one start line. Open ends,
  overlaps, separate pieces and missing or extra start lines are reported separately.

### D-006 (2026-12-24) How AI karts drive, pass and recover. Status: accepted
- Context: PIPELINE.md Step 2. The user chose passing on straights only, and "drive back first, then be put
  back on the road" for stuck karts.
- Racing line: the centre lines of the lap, not a wider racing line. It is built once when the track opens,
  together with a planned speed for every point that brakes in time for each corner.
- Karts are real rigidbodies steered by the same pedal and wheel input a player will give later.
- Traffic: karts queue. On a straight a faster kart passes on the left while the slower one moves right and
  eases off. A pass that is not finished when the straight ends goes to the kart that is ahead. A pass needs
  about 15 m of straight road, so tracks with only short straights see no passing.
- Recovery: a kart that cannot move reverses, up to two times. After that, or after 5 s off the road or 12 s
  without progress, it is put on the nearest free stretch at or behind its place, never ahead.
- `KartFleet` is the only class that places, drives and rescues AI karts, which keeps it ready for co-op.
- All numbers are in `Assets/_Project/Data/KartSettings.asset`.

### D-007 (2026-12-24) How the track is built by hand. Status: accepted
- Context: PIPELINE.md Step 3. The user approved the plan and "fit anywhere that is free", and asked for
  carrying to work like in Fast Food Simulator, where one hand-sized object at a time is held in front of
  the player and put where they look. That game has nothing of 4 to 12 m that is carried.
- Loose and carried pieces are hand-sized kits, the same size on the ground and in the hands. A kit becomes
  full-size road when it is fitted. This reading of the user's answer was made by Claude and is to be judged
  in play; the size is `kitScale` in `Assets/_Project/Data/BuildSettings.asset`.
- While a piece is carried, a full-size preview shows where it would go: green when allowed, red when not.
  Nothing is fitted without a click. Refused: another piece there, a kit lying there, outside the lot, or
  karts driving. A piece that joins nothing may be fitted; open ends get a red marker.
- Controls: left button takes, fits and removes; R and the wheel turn; right button puts down.
- `TrackSite` (Core) holds the rules and who carries what, by player number. `BuildSite` is the only class
  that moves pieces; the player's `Builder` only sends requests, ready for co-op.
- Until Step 4 a switch on the lot starts the karts on a closed lap and locks the road.

- Added 2026-12-24, chosen by the user: kits keep their size (`kitScale` 0.1), and a fixed sign behind every
  pile shows the piece from both sides, also where the truck unloads. The panels hang above head height, so
  pieces are carried under them. The signs belong to the scene; they are not track pieces.

### D-008 (2026-12-24) How a day runs. Status: draft, made by Claude overnight, waits for the user's play test
- Context: PIPELINE.md Step 4, written while the user was away. Every choice here can be changed.
- Phases: evening, open, closing. The switch on the lot opens the day, and only when the track is one closed
  lap, nobody carries a piece and nobody sits in the kart. The road is locked until the evening.
- The day closes when its time is up, or earlier at the switch. Karts that are out always finish their
  session first; then the evening begins. The evening has no timer and lasts until the player opens the
  next day.
- Ordering: a board on the lot, one button for each piece. A truck brings the order the next evening. Pieces
  are free until Step 5 adds money.
- One parked kart can be driven by the player in the evening only. It returns to its place when the day
  opens or when it falls, and rights itself when it lies on its side.
- `DayCycle` (Core) holds the rules, `DayManager` is the only class that changes the phase and the orders.
  Day length, laps per session, the break and the truck's capacity are in
  `Assets/_Project/Data/DaySettings.asset`: 240 s, 3 laps, 10 s and 8 pieces, all draft values.
- Supersedes the last line of D-007: the switch now opens and closes the day.

### D-009 (2026-12-24) The game stays grey until Step 9; a low-poly set waits. Status: accepted by the user
- Context: the user asked overnight for better looks, so a low-poly set was made beside the grey box. The user
  first chose to take it into the game. When told that `VISION.md` holds "grey boxes until the asset step" as a
  firm item, the user chose to stay with the grey box. The rule and the vision did not change.
- The set was taken out of the project the same day. Its 48 files came in with commits `ba4fdf8` and `05bb3a3`
  and left with the revert after them, so reverting that revert brings them back.
- Copies with the Blender sources: `D:\overnight-builds-2026-12-24\tracktycoonSim\lowpoly-set` and
  `C:\Projects\overnight-report-2026-12-24\tracktycoonSim\lowpoly-set`.
- For Step 9: colliders, rules and settings are those of the grey box, only the visuals differ. The menu "Track
  Tycoon/Build Low-poly Lot" makes the prefab variants and the scene again from `BuildLot.unity`.

### D-010 (2026-12-24) Customers and money. Status: draft, made by Claude overnight, waits for the user's play test
- Context: PIPELINE.md Step 5. The user chose to take it into the game on 2026-12-24; the choices below were
  made by Claude and can be changed.
- A ticket's money is held until its customer drives off. Held money is in the till but cannot be spent, so
  refunds never push the till below zero. The fuel is paid out of the ticket.
- Every customer gives up after twice their patience, with or without a ticket; a ticket is paid back. A very
  long wait makes a customer unhappy even on the best track.
- A session leaves when all karts are taken or some seconds after the first hand-out, but never before riders
  had time to get in, and never counts the time while karts are still out.
- The day does not open while someone carries a piece.
- `LotBusiness` is the only class that changes the money and the customers. All numbers are in
  `Assets/_Project/Data/BusinessSettings.asset`.
- Satisfaction does not change the money yet; D-011 changes that.
- Play tests that load a scene with a player use `InputTestFixture`; one that does not leaves the shared
  input actions on the real mouse and breaks the clicks of every later test.

### D-011 (2026-12-24) Happy customers bring more customers. Status: the user decided it; the plan below waits for approval, no code yet
- Decision: customers who leave happy raise the number of customers who come the next day. The user chose this
  over keeping satisfaction only as complaints. It serves pillar 2, "My track has a character, and customers
  feel it". It belongs to PIPELINE.md Step 5, before "KARAR 2".
- Rule: `next day's crowd = 1 + min(MostExtra, happy customers x ExtraPerHappy)`. The time between two arrivals
  is `ArrivalSeconds / crowd`. Only the day before counts, so nothing piles up over weeks. Unhappy customers
  bring nobody, but they do not push the crowd below normal. The first day is normal.
- Core: a new class `WordOfMouth` in `Core/Business` turns a finished `DaySummary` into the crowd.
  `CustomerService.Open` gets the crowd and uses it for arrivals. Neither knows the scene.
- Authority: `LotBusiness.FinishDay` works the crowd out from the finished day and `OpenDay` passes it on. No
  request from a player can change it, so only the host decides it in co-op. It follows from `LastDay` alone,
  which keeps saving simple in Step 8.
- Numbers in `BusinessSettings.asset`, all draft: `ExtraPerHappy` 0.04, `MostExtra` 0.6, and `ArrivalSeconds`
  from 11 to 15. The last one matters: at 11 s, about 22 customers come in a 240 s day. If three karts cannot
  serve that many, extra customers would only mean longer waits. At 15 s about 16 come, and up to 26 when the
  crowd is largest, which gives a reason to buy karts. How many three and five karts really serve is to be
  measured in the scene before the numbers are kept.
- Shown on the day board, in one line: how many left happy and how much busier the next day will be.
- Rule tests: no happy customers gives a normal day; more happy customers give a bigger crowd; the crowd stops
  at the limit; only the last day counts; a bigger crowd brings more arrivals in the same time; the queue limit
  still holds. Scene test: a day with a happy customer makes the next day busier and the board says so.
- Left out, as a note: happy families bringing families and happy speed fans bringing speed fans.

### D-012 (2026-12-25) How co-op works on the lot. Status: draft, made by Claude, waits for the user's play test
- Every lot is a room (`LotSession`). A player alone is the host of a room nobody can join, on
  `SinglePlayerTransport`, so there is no second set of code for playing alone. Up to 4 players.
- Netcode for GameObjects 2.14.0 with Unity Transport 2.7.4. How messages travel is chosen in one place,
  `SessionTransport`. A room listens only on the address it is told to, and only when a player opens one.
- The network does not manage scenes. Host and guest both load the lot scene; a guest is let in only with the
  same game version and the same lot scene. No networked object may stand in the lot scene, because the
  network would remove it from a guest's lot. `SessionAssetsTests` checks that.
- One authority: `BuildSite`, `DayManager`, `LotBusiness`, `KartFleet` and `RideableKart` decide on the host and
  know nothing of the network. Player code asks through `LotLink`. The host takes the player from the
  connection the request came in on, never from the request, and checks distance, phase, money and hands
  again. A guest sends one request at a time and sees the result when the host's answer arrives.
- `LotMirror` writes down what is different on the host's lot; on a guest's lot the same classes take it over
  through `Mirror`, without asking any rule. A guest's own clock, customers and karts never run. So whoever
  comes in later gets the same lot from the same data.
- What drives (truck, race karts, evening kart) is sent by a `Mover`, an object without looks. Each player's
  own scene and prefabs show the thing, so changing a model never touches the network.
- The evening kart is worked out on the computer of whoever sits in it, so it obeys without delay. Everything
  else is worked out on the host. A changed game could therefore cheat with its own body and with the kart it
  sits in, but not with money, track, day or customers.
- A guest who leaves with a piece in their hands: it lies where they stood, or on the nearest free spot. A guest
  who leaves in the kart: it rolls out and is free. When the host leaves, the room is over for everybody;
  nobody takes over.
- Numbers, draft: requests may come from 1.5 m further away than a player can reach (`SessionSettings`).
- Proven on 2026-12-25 with two game processes on one computer (`CoopProbe`): joining, building, driving the
  evening kart, a session, the evening, leaving with a piece in the hands and coming back. Not yet on two computers.
- Open, and the reason this stays a draft: nothing is proven over Steam. To be proven before Step 6 is done, as
  D-003 says: the community Steam transport with 2.14 on Unity 6000.3, invite and join between two accounts
  on two computers, both behind home routers, different game versions, and Steam closing during a session.
  Play with real delay and lost messages is not measured either.

### D-013 (2026-12-25) Fuel, damage, towing and barriers. Status: draft, made by Claude, waits for the user's play test
- `LotWorkshop` is the only class that changes fuel, damage, tools and karts on a rope; the rules are in
  `Core/Workshop`. All numbers are in `Assets/_Project/Data/WorkshopSettings.asset`.
- A kart burns fuel by the metre. When it enters a corner it may crash: the chance is `CrashChance` x sharpness to
  the power of `SharpnessPower` x (1 + share of top speed), where sharpness is 6 m divided by the radius. A crash
  costs strength and a moment of speed, never a jam. The money for fuel stays as in D-010.
- An empty tank or no strength left breaks a kart down. It limps to the right edge of the road, on a straight when
  one is near, its rider gets out and goes home unhappy ("Kart bozuldu"), and the others pass on its left. It stays
  there, also overnight, until a player tows it.
- Every kart that waits like this smokes, broken or out of fuel, so it is seen from the other end of the lot. The
  smoke stops while the kart is on the rope. Decided by the user on 2026-12-25.
- A full tank lasts for two sessions on every test track: `TankMetres` is 1500, and two sessions on the biggest one
  are about 1420 m. The user chose two sessions on 2026-12-25; it was 900 before.
- One fuel can, one toolbox and one tow rope hang on a board beside the garage. A player holds one thing: a piece, a
  barrier or a tool. A tool goes back only to its hook, so it can never lie on the road.
- Filling and repairing take time, not money: click the parked kart with the tool in the hands and stay beside it.
  It stops when the player walks away. Nothing is filled or repaired overnight.
- Towing: click the broken kart with the rope and walk; it follows. Click its own coloured place in the garage to park
  it. Letting go is possible anywhere; by day a kart let go on the road is pushed to the right edge.
- Barriers are ordered on the board, share the truck with the pieces, are fitted by hand to a corner and count as
  road: locked by day. They soften a crash and do not prevent it. A corner comes out only without its barrier, and a
  piece of road only without a broken kart on it.
- The evening kart burns no fuel and takes no damage.
- A guest who leaves: the tool hangs on its hook, a barrier goes back to the stack, a kart on the rope stays there.
- Left out, as notes: money for repairs, better tools, a warning before a kart breaks down, damage that slows a kart.
- Checked on 2026-12-25 with two games in two processes on one computer: both saw the same lot at every step, only
  one of them got the rope, and the kart followed the guest home. Still open: two real computers, Steam, real lag.

### D-014 (2026-12-25) Saving, menus and languages. Status: draft, made by Claude, waits for the user's play test
- One saved lot per player, in Unity's folder for the game's data: `Saves/lot.json` and the one before it as
  `Saves/lot.backup.json`. Settings are in `settings.json` beside them. A file is written beside the old one and
  then swapped, so a power cut leaves the old one or the new one.
- A save is always an evening. The lot is saved when evening begins, just before a day opens, and when the player
  leaves in the evening. A day that is left starts over from its morning; the game says so before the player goes.
- The file carries a version number. An older version is lifted in `LotSave.Upgrade`. A newer one is refused with a
  message and stays as it is, unless the player confirms a new game. A damaged one falls back to the backup.
- Loaded values are checked like requests from a guest (`LotSaveCheck`). One bad value makes the whole file count as
  damaged; nothing is repaired in silence.
- Not saved: where the player stands. Whatever is in the hands lies at the player's feet, tools hang on their hooks,
  and a kart on the rope stands where it was.
- Only the host saves. A guest goes back to the menu with the reason when the room closes. A lot scene that is
  played directly is never saved.
- `MainMenu` is the first scene: continue, new game, open a room, join, settings, quit. A room uses the saved lot, or
  a new one when there is none. Only this menu opens a room that others can reach (`0.0.0.0`, port in
  `SessionSettings`), and the page explains the Windows firewall first. Tests refuse every such room.
- Escape pauses. Time stops only when the player is alone, because a room goes on for the others.
- The order screen (Tab) buys what the board on the lot sells, from anywhere on the lot. It only buys: the truck
  brings the goods the next evening, and hands carry them. The board stays.
- The screens are made with UI Toolkit, in code with one style sheet, and belong to `SessionSettings`, so any lot
  scene gets them. The lines over the lot stay as they were.
- Settings: language, look speed, inverted look, field of view, window, resolution, V-Sync and keys. A new window or
  resolution goes back by itself after 15 seconds without an answer. A key that is in use is swapped only after a
  question.
- Every text is in `Texts/Resources/Texts/tr.json` and `en.json` under a name; code knows only names. Signs in the
  lot use the component `LocalizedText`. The first language is that of the computer, otherwise English.
- One line at the top leads from the first piece to the switch. It is gone for good once a day has been opened.
- The numbers by which Netcode knows a prefab (`GlobalObjectIdHash`) are worked out only in the Editor, so a built
  game has what the prefab file says. Two files said 0. They are saved now, and a test reads the files.
- Left out, as notes: gamepad, volume and graphics quality, Steam Cloud, several saved lots, saving by the clock,
  remembering the last address.

### D-015 (2026-12-25) A new game opens the low-poly lot. Status: accepted by the user
- `SessionSettings.lotScene` and the build list name `LowPolyLot`. `BuildLot` stays in the project as the grey lot for
  trying things and as the source of `LowPolyLot`; it is not part of a built game.
- This ends D-009: Step 9 has begun, and the set is in the project again.
- `LowPolyLot` is never edited by hand. Change `BuildLot`, then run "Track Tycoon/Build Low-poly Lot" and after it
  "Track Tycoon/Build Menu Background".
- Open: how smoothly it runs on the target computer. No game has been built and measured yet.
