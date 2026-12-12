# Look Busy

A first-person office party game for 4 to 6 friends: slack off without getting caught by the boss.
Built in Unity with FishNet over Steam peer-to-peer.

- **Set up the project:** [docs/SETUP.md](docs/SETUP.md) (Unity 6.7 LTS, Git + Git LFS, Steam)
- **Test the current build:** [docs/SPIKE_TEST.md](docs/SPIKE_TEST.md)

## Stack

| Area | Choice |
|---|---|
| Engine | Unity 6.7 LTS, URP |
| Networking | FishNet 4.7.5, host is also a player |
| Transport | FishySteamworks (Steam P2P relay), Tugboat for LAN testing, behind a Multipass |
| Steam | Steamworks.NET, App ID 480 for development |
| Voice | Steam voice API behind `IVoiceBackend`, routed through the host, 3D AudioSource for proximity |

## Layout

```
Assets/_LookBusy/Scripts/   game code (Core, Net, Steam, Player, Voice, UI)
Assets/_LookBusy/Editor/    "Look Busy" editor menu: builds the greybox office, player prefab and scene
Assets/ThirdParty/          vendored FishySteamworks (see its README for local patches)
docs/                       setup and test guides
```
