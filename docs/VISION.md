# Track Tycoon Simulator: Vision
Last updated: 2026-12-23 · Status: approved (2026-12-23)

Working title; it may change. Facts such as platform, audience and business model live in the
"Oyun kimliği" block of `CLAUDE.md`. The road to 1.0 is `docs/PIPELINE.md`.

## One sentence
You run a go-kart track in first person with your own hands: in the evening you carry, turn and fit the
track piece by piece, by day you open it, sell tickets and hand out karts, alone or with up to three friends.

## Pillars (priority order; the higher one wins a conflict)
1. **"I built this with my own hands."** Work is done by hand in the world, not in menus: pieces are
   carried, rotated and fitted by the player and never place themselves. `[firm]`
2. **"My track has a character, and customers feel it."** The layout I chose decides who enjoys it: an
   easy track pleases families, a hard one pleases speed fans, and I can see it in how they leave. `[test]`
3. **"The evening is mine."** After closing there is no clock. I rebuild, drive my own track in a kart,
   and I am the one who ends the day. `[firm]`
4. **"Better together."** Friends share the same lot and split the work, one sells tickets while another
   does something else, without getting in each other's way. `[flexible]`

## The finished game (1.0)
- Modular grid track: straight, long straight, left and right corner, wide corner, start line; built and
  rebuilt by hand on an empty lot. `[firm]`
- Two-phase day: daytime with the track locked and customers driving, evening with free building,
  truck deliveries and the player's own laps. `[firm]`
- Two customer types, family and speed fan; satisfaction comes from track difficulty, speed and waiting
  time; an end-of-day summary shows income, costs and complaints. `[flexible]`
- AI karts that lap any closed track the player builds, five at a time without a permanent jam. `[firm]`
- Fuel, damage and crashes; the player refuels, repairs and tows karts by hand. `[flexible]`
- Online co-op for up to 4 players, run by the player who opens the room; single player is the same
  code as a one-player room. `[firm]`
- Save and load, main menu, pause, settings, order screen; Turkish and English text. `[firm]`
- Low-poly look; grey boxes until the asset step. `[firm]`

## Never
- Building from a menu or pieces that snap into place by themselves: it breaks pillar 1.
- Changing the track during the day: the day is for running the place, the evening for building.
- A timer on the evening: it breaks pillar 3.
- Opening the day with a track that is not one closed lap.
- Features nobody asked for: an out-of-scope idea is written down as a note, not built.

## Open questions
- Is the build, open, earn, expand loop fun enough that players want a second track unprompted?
  (decided by: prototype, pipeline "KARAR 2")
- Does the AI kart lap every track a player can build? (decided by: prototype, pipeline "KARAR 1")
- After 1.0, in what order: staff, events and reputation, drift area, tyre shop, big track? (decided by: user)

## Change log
- 2026-12-23: first draft, written from PIPELINE.md and the user's answers (Steam PC premium, co-op up
  to 4, pillar order).
- 2026-12-23: approved by the user from a summary of the sentence, pillars, firm items and Never list;
  text unchanged.
