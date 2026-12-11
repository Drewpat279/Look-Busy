# Stack spike: what to test

The spike answers one question before we build gameplay on top: **do FishNet + Steam P2P + Steam
voice feel good enough for a first-person party game?** It's just walking around the greybox office
together and talking. No rules yet.

Controls: **WASD** move, **mouse** look, **Shift** sprint (boss and Fireable only), **Left Alt** creep (boss), **Space** jump, **Left Ctrl** (hold) or **C** (toggle) crouch, **Esc** menu,
**Tab** player list, **V** push-to-talk (if you turn it on in the menu).
Dev toggles until roles exist: **F1** = Fireable movement (sprint, slide, roll), **F2** = boss (synced, so others hear dress-shoe footsteps).

## Test 1: solo in the editor (5 min)

1. Open `Assets/_LookBusy/Scenes/Office.unity`, press **Play**.
2. Click **Host LAN test**. You spawn in the main aisle.
3. Walk the whole floor: north hall (you spawn here), break room, copy room, conference room,
   restroom, boss office (with a window and a side door into the east bay), the central hall,
   both cubicle bays, the supply and IT closets, and the south aisle. Cubicle partitions are 1.75 m,
   taller than eye height, so you can't see over them. Try sneaking up on a spot from two directions.
4. With Steam running, open **Esc** and tick **Mic test (hear myself)**. Talk: you should hear yourself
   with a slight delay. That proves the mic, Steam compression and playback all work.

## Test 2: two copies on one PC (10 min)

1. **File > Build Profiles** (or Build Settings) > Windows > **Build**. Put it in a `Builds` folder
   inside the project (it's git-ignored).
2. Run the .exe. Click **Host LAN test**.
3. In the editor press **Play** and click **Join LAN** (address `localhost`).
4. Check: you see the other capsule, with a name and color. Moving and looking up/down on one shows
   smoothly on the other. Walking into each other blocks you.

## Test 3: with friends over Steam (the real test, 20-30 min)

1. Zip the whole `Builds` folder and send it to 1-5 friends. It includes `steam_appid.txt`, which lets
   the game run as Valve's test app (480, "Spacewar") without a store page.
2. Everyone has Steam open and logged in, and you're Steam friends.
3. You click **Host on Steam**. Then **Esc > Invite friends**, or friends open the Steam friends list,
   right-click you and pick **Join Game**. (Steam may show you as "playing Spacewar". That's the test app.)
4. Things to judge, roughly in order of importance:
   - **Joining:** did everyone get in without port forwarding? How long did it take?
   - **Movement:** do other players look smooth or jittery? Any rubber-banding?
   - **Voice:** quality, delay, and proximity. Walk to opposite corners of the office (44 m apart):
     voice should fade out by ~18 m and be loud within ~2 m. Can you tell which direction a voice
     comes from with headphones?
   - **Stability:** any disconnects or red errors in the console? (Builds log to
     `%USERPROFILE%\AppData\LocalLow\Shed Studios LLC\Look Busy\Player.log`.)

## What to send back

A few lines is plenty: how many players, which tests passed, anything that felt bad, and the log file
from anyone who hit an error. If voice is the weak spot, we can swap the voice backend
(`IVoiceBackend`) without touching the rest.
