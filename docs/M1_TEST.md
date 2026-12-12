# Milestone 1, part A: the core loop

What's new: a real match. Everyone takes one turn as the boss, each round is an 8-minute
"workday" (9:00 AM to 5:00 PM on the HUD clock), and there's a scoreboard after every round.

## After pulling

1. Open the project and wait for scripts to compile.
2. Run **Look Busy > Rebuild Office Scene**. It now also makes:
   - `Prefabs/GameManager.prefab` (the round system, spawned by the host),
   - `Resources/GameConfig.asset` (every number you'll want to tweak; it's never overwritten),
   - a desk you can sit at in every cubicle, and a `BossSpawn` marker in the boss office.
3. Commit the generated files.

Tweak balance in `Assets/_LookBusy/Resources/GameConfig.asset` (round length, points, catch range,
Fireable tick rate, and so on). Only the host's copy counts.

## Controls

| Who | Key | What |
|---|---|---|
| Employee | E (at a desk) | Sit down. E again stands up. |
| Employee, seated | Q | Boss key: flip between work and solitaire |
| Employee, working | Left click | Stamp the form when the red marker is in the green zone |
| Boss | look at a slacker | Catch them. They get a short grace window to hit Q first. |
| Boss | hold E on a Fireable employee | Fire them out the front door |
| Host | Esc > Start match | Starts the match (2+ players). Esc > End match goes back to the lobby. |

## Test with two copies (LAN) or friends (Steam)

1. Host, have the others join, then Esc > **Start match**.
2. The intro banner says who the boss is. Employees spawn in the north hall, the boss in their office.
3. Employee: sit at a desk, press Q for solitaire. Score should tick up (combo grows every 15 s).
4. Boss: walk into view of the slacker. The employee's screen flashes red ("THE BOSS SEES YOU").
   - Employee presses Q in time: "close call", no strike.
   - Too slow: strike. The boss sees strikes in the top-left panel; other employees don't.
5. Get caught 3 times: you're **Fireable** (only you see the warning). You can't slack anymore, your
   score ticks up slowly, and you can now sprint, slide and roll. Run and hide.
6. Boss: hold E on the Fireable employee. Expect a jumpscare on their screen, then a cutaway of their
   ragdoll and a box of stuff flying out the front door. They land on the lawn for the rest of the round.
7. When the clock hits 5:00 PM (or everyone's fired) the scoreboard shows, then the next boss's round starts.

## What to send back

- Anything that errors in the Console (copy the red text).
- Did catches feel fair? Too easy, too hard, grace window too short?
- Did the firing sequence play on both screens?
