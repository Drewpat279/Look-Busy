# FishySteamworks (vendored)

Steam transport for FishNet, copied from https://github.com/FirstGearGames/FishySteamworks
at commit 96c0c4c (main, Dec 2026). BSD 2-Clause, see LICENSE.txt.

Why vendored instead of a package: the upstream repo has no assembly definition, so Unity
won't compile it as a git package.

Local patches:
- `Core/BidirectionalDictionary.cs`: added `Clear()`, which upstream `ServerSocket` calls
  but never defined (compile error at that commit).
