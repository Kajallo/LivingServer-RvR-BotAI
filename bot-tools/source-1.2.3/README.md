# DAoC - Living Server v1.2.3: server and launcher sources

`living-server-1.2.3-server-source.zip` holds the unmodified server source code of
[DAoC - Living Server](https://github.com/chris4aker/OfflineDAoC-LivingServer) v1.2.3 by chris4aker, which is built on
Offline DAoC (shadowofze / zomboden), OpenDAoC and Dawn of Light.

- **License:** GNU GPL version 3. `LICENSE`, `CREDITS.md`, `THIRD_PARTY.md` and every per-file notice are inside the zip.
- **What is in it:** only the files needed to build `GameServer.dll`. The files kept are byte for byte the original ones.
- **`living-server-1.2.3-launcher-source.zip`:** the files needed to build the launcher, byte for byte the original ones, except its two images, replaced by empty ones.
- **What is left out:** tests, other tools, images and everything taken from the game client. There are no game files.

`INSTALL-RVR-BOTAI.cmd` extracts it, applies `rvr_botai_patch.py` to the copy and builds it.
