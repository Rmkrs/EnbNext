# EnbNext

A new game client for **Earth & Beyond**, made for the [Net-7](https://www.net-7.org)
emulator. It plays the game as the original client does, on current systems, and adds an
optional modern interface and multibox tools.

EnbNext ships no game data. It plays with the files of Earth & Beyond on your own PC. EnbNext Setup
can get those for you from Net-7.

## What you need

- **Windows 10 or 11, 64-bit.** A Linux build is published too, but it is experimental.
- About 4.5 GB of free space for everything together.
- A Net-7 account. EnbNext Setup shows you how to make one.

You do not need to install .NET or anything else.

## Install and play

1. Download [EnbNextSetup.exe](../../releases/latest/download/EnbNextSetup.exe) and start it.
2. Follow the steps. It looks at your PC first and does only what is missing:
   - it gets Earth & Beyond (about 1.1 GB) and the latest game files (about 650 MB) from Net-7,
     after you agree to their download terms;
   - it installs EnbNext, and you choose how the game looks: Modern or Original;
   - it looks up your game accounts, or helps you to make one.
3. Press **Play**.

Do you have the game already? Then it is used where it is. If Windows does not let EnbNext keep it
up to date there (in *Program Files*, for example), Setup makes a second one with your options and
keys, and leaves the old one alone.

EnbNext Setup is not signed, so Windows does not know it yet and warns you. This is how you go on:

**In Edge**, when it says that the file "isn't commonly downloaded":

1. Point at that line and press **...**
2. Press **Keep**.
3. Press the small arrow beside **Delete**, then **Keep anyway**. Edge then starts it by itself.

<img src="docs/setup/edge-1.png" width="270" alt="The three dots beside the download"> <img src="docs/setup/edge-2.png" width="300" alt="Keep, in the menu of the three dots"> <img src="docs/setup/edge-3.png" width="260" alt="The arrow beside Delete, and Keep anyway under it">

**When Windows says "Windows protected your PC":** press **More info**, then **Run anyway**.

<img src="docs/setup/windows-1.png" width="300" alt="More info, under the text"> <img src="docs/setup/windows-2.png" width="300" alt="Run anyway, beside Don't run">

Start EnbNext Setup again when you want to **update** EnbNext or **repair** the game. To remove
EnbNext, use *Installed apps* in the Windows settings. Setup removes the game only if it put it
there itself, and only if you ask for it. Your settings stay unless you say otherwise; texture
packs and recordings always stay.

### By hand

You can do without EnbNext Setup. Then you need **Earth & Beyond** and the **Net-7 launcher**
installed (the normal Net-7 setup): EnbNext reads two files from the launcher's folder. You do not
have to start the launcher; EnbNext keeps the game up to date itself.

1. Download the latest `EnbNext-…-win-x64.zip` from [Releases](../../releases).
2. Unzip it to a folder of your own. Not inside the Earth & Beyond folder.
3. Start `EnbNext.exe`. If it cannot find the game or the launcher, it asks you for the folders
   and remembers them.

To update, unzip the new release into a new, empty folder, not over the old one. When the new
version runs, you can delete the old folder: EnbNext keeps nothing of yours in it. Your settings,
saved accounts, texture packs, music and chat logs are in your user profile, and the new version
uses them.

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
- **Modern UI** (Options > Modern UI): optional modern player, target and group
  frames, action bar, chat tabs, windows you can see through and an editable layout with
  profiles. Every option tells you what it does when you point at it. The original interface
  stays available.
- **Multiboxing** (opt-in): launch a group of characters at once, follow the leader's
  target, fire, dock and wormholes, focus mode with thumbnails of your other clients,
  shared harvesting and your alts' reactors in the group frame. Every option is off until
  you turn it on.
- **Game files kept up to date.** At the login screen EnbNext looks for new files of the game and
  installs them, as the Net-7 launcher does. **Repair Game** checks all of them and replaces the
  damaged ones. **News** shows the page of the Net-7 launcher.
- **Strict targeting** (Options > Quality of Life): the keys for the next and previous target of
  the same kind stay with that kind, such as asteroids, gates or enemies, and skip asteroids that
  are mined out. Off until you turn it on.
- **Hold and vault as a list** in the Modern UI, with level, quality, structure and quantity, sorted
  by the heading you click.
- **Your vault in space** in the Modern UI: see what is in it wherever you are. Things are moved in a
  station only.
- **The Net-7 wiki and item database** in the Modern UI: from the Help menu, an item's details or the
  item catalogue. The button "_" keeps a page at hand as a small tab. Sign in to the database with
  your forum account.
- **Music player with radio** in the Modern UI: choose what plays, add your own music files, or your
  own radio stations by their address (MP3 stations).
- **Hide warp tunnel** (Options > Quality of Life): no light and no lines around your own ship and
  your group's in warp. Off until you turn it on.
- **Quick trading:** while a trade with another player is open, Shift + right click moves a stack into
  the trade window or out of it, Ctrl + right click one item.
- **Use target**: one key (the comma, unless you change it) for whatever your target is for: loot,
  mine, land, dock or jump. For loot and mining, press it again for each item.
- Settings per section for each character or for all characters at once.
- Optional texture packs (see below).

## Texture packs

Put a pack in its own folder under `TextureOverrides` in your EnbNext settings folder
(`%LOCALAPPDATA%\EnbNext\TextureOverrides\<pack name>` on Windows). A pack holds matching
`name.tga` and `name.dds` files using the original texture names (DDS: DXT1, DXT3 or DXT5,
same size as the TGA, with a full mip chain). Choose the pack in **Options > Advanced Graphics >
Textures**. A pack never changes your game files.

## Problems and suggestions

Please open an issue on this repository. Say what you did, what happened, and what you
expected; a screenshot helps.

## Licence

EnbNext is MIT-licensed; see `LICENSE`. Third-party components are listed in
`THIRD_PARTY_NOTICES.md`.

Earth & Beyond is a trademark of Electronic Arts Inc. EnbNext is an independent project,
not affiliated with or endorsed by Electronic Arts or the Net-7 team.
