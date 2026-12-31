# EnbNext

A new game client for **Earth & Beyond**, made for the [Net-7](https://www.net-7.org)
emulator. It plays the game as the original client does, on current systems, and adds an
optional modern interface and multibox tools.

EnbNext ships no game data. It reads everything from your own Earth & Beyond and Net-7
installs.

## What you need

- **Earth & Beyond** installed, and the **Net-7 launcher** installed (the normal Net-7 setup).
- A Net-7 account.
- **Windows 10 or 11, 64-bit.** A Linux build is published too, but it is experimental.

You do not need to install .NET or anything else: everything EnbNext needs comes in the download.

## Install and play

1. Download the latest `EnbNext-…-win-x64.zip` from [Releases](../../releases).
2. Unzip it to a folder of your own (for example a folder named `EnbNext` in your games folder). Not inside the Earth & Beyond folder.
3. Start `EnbNext.exe`.
4. The first time, EnbNext looks for your Earth & Beyond and Net-7 installs. If it cannot
   find them, it asks you for the folders. It remembers your choice.
5. Log in with your Net-7 account and play.

EnbNext is not signed, so Windows may say it "protected your PC" the first time.
Choose **More info**, then **Run anyway**.

To update, download the new release and unzip it into a new, empty folder, not over the old
one. When the new version runs, you can delete the old folder: EnbNext keeps nothing of yours
in it. Your settings, saved accounts, texture packs, music and chat logs are in your user
profile. They stay where they are, and the new version uses them.

### Linux (experimental)

Download `EnbNext-…-linux-x64.tar.gz`, unpack it, and run `./EnbNext` from that folder. You
still need the Earth & Beyond and Net-7 installs (for example in a Wine prefix); point
EnbNext at them when it asks.

Install two small packages from your distribution first: `ffmpeg` (the game's videos) and
`libsecret-tools` (for **Remember login**; your desktop's keyring stores the password). On
Debian or Ubuntu:

```
sudo apt install ffmpeg libsecret-tools
```

If EnbNext says it cannot open the folder picker, your desktop has none for it: install `zenity` too.

## What is different from the original client

- Change resolution, window size and display scaling in the game, without restarting.
- **Modern UI** (Options > Quality of Life): optional modern player, target and group
  frames, action bar, chat tabs and an editable layout with profiles. The classic interface
  stays available.
- **Multiboxing** (opt-in): launch a group of characters at once, follow the leader's
  target, fire, dock and wormholes, focus mode with thumbnails of your other clients,
  shared harvesting and your alts' reactors in the group frame. Every option is off until
  you turn it on.
- **Game files kept up to date.** At the login screen EnbNext looks for new files of the game and
  installs them, as the Net-7 launcher does. **Repair Game** checks all of them and replaces the
  damaged ones. **News** shows the page of the Net-7 launcher.
- **Use target**: one key (the comma, unless you change it) for whatever your target is for: loot,
  mine, land, dock or jump. For loot and mining, press it again for each item.
- Settings per section for each character or for all characters at once.
- Optional texture packs (see below).

## Texture packs

Put a pack in its own folder under `TextureOverrides` in your EnbNext settings folder
(`%LOCALAPPDATA%\EnbNext\TextureOverrides\<pack name>` on Windows). A pack holds matching
`name.tga` and `name.dds` files using the original texture names (DDS: DXT1, DXT3 or DXT5,
same size as the TGA, with a full mip chain). Choose the pack in **Options > Graphics >
Textures**. A pack never changes your game files.

## Problems and suggestions

Please open an issue on this repository. Say what you did, what happened, and what you
expected; a screenshot helps.

## Licence

EnbNext is MIT-licensed; see `LICENSE`. Third-party components are listed in
`THIRD_PARTY_NOTICES.md`.

Earth & Beyond is a trademark of Electronic Arts Inc. EnbNext is an independent project,
not affiliated with or endorsed by Electronic Arts or the Net-7 team.
