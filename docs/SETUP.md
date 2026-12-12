# Look Busy: project setup

You only do this once per computer. Allow about 20 minutes, most of it Unity importing.

## 1. Install the tools

- **Unity Hub** with **Unity 6.7 LTS**. When installing the editor, add the
  *Windows Build Support (Mono)* module (it's usually already ticked on Windows).
- **Git** and **Git LFS** (<https://git-scm.com>, <https://git-lfs.com>). Unity downloads FishNet and
  Steamworks.NET straight from GitHub, so Git must be installed and on your PATH, or the packages fail
  to resolve. After installing, run `git lfs install` once in a terminal.
- **Steam**, running and logged in, for anything Steam-related (hosting online, voice).
- Optional but nice: **GitHub Desktop** for committing and switching branches.

## 2. Get the code

Clone `drewpat279/look-busy` (GitHub Desktop: *File > Clone repository*). Check out the branch of the
pull request you're testing.

## 3. Open it in Unity

1. Unity Hub > **Add > Add project from disk** > pick the `look-busy` folder.
2. If the Hub asks which editor to use, pick **Unity 6.7 LTS**.
3. The first open takes a while: it downloads FishNet, Steamworks.NET, URP and the Input System.
4. If a dialog asks to **enable the new Input System backends**, click **Yes**. Unity restarts.
   (The code works with either input setting, so No is fine too.)
5. FishNet may open a welcome window. Close it.
6. Check the **Console** (Window > General > Console). There should be no red errors.
   `[Steamworks.NET]` messages about steam_appid.txt are fine.

## 4. Build the scene with one click

Top menu: **Look Busy > Set Up Everything**.

It does three things, all from code in `Assets/_LookBusy/Editor`:
- sets Player Settings (name, company, windowed 1280x720, run in background so two copies can run side by side),
- creates a URP render pipeline asset and turns it on,
- builds the greybox office, the Player prefab and `Assets/_LookBusy/Scenes/Office.unity`, and adds the
  scene to Build Settings.

Why code instead of hand-built scenes? While we prototype, the layout lives in readable C# that we can
both change, and nobody has to merge scene files. When the layout settles we can switch to editing by hand.

If you change the greybox or player code later (or pull a branch that did), run
**Look Busy > Rebuild Office Scene**.

## 5. Commit what Unity generated

Unity just created a bunch of files: `ProjectSettings/`, `Packages/packages-lock.json`,
`Assets/_LookBusy/Materials|Prefabs|Scenes|Settings`, `Assets/UniversalRenderer.asset`, and FishNet's
`DefaultPrefabObjects` asset. Commit them all to the branch you're on and push. That way we're both on
exactly the same settings and package versions.

Don't commit `Library/`, `Temp/`, `Logs/`, `UserSettings/` or `Builds/` (the .gitignore already skips them).

## Troubleshooting

| Problem | Fix |
|---|---|
| Package errors mentioning git | Install Git, restart Unity Hub and Unity. |
| Menu says "Steam: offline" | Start Steam and log in, then restart Play mode. `steam_appid.txt` (contains `480`) must be in the project folder, and next to the .exe in builds (copied automatically). |
| Two copies on one PC can't see each other in LAN mode | Allow the game through Windows Firewall when Windows asks. Use `localhost` as the address. |
| Pink materials | Run **Look Busy > Configure URP**, then **Rebuild Office Scene**. |
| "SpawnablePrefabs is null" | Run **Tools > Fish-Networking > Utility > Refresh Default Prefabs**, then **Rebuild Office Scene**. |
