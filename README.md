# how to use BLoader

BLoader is currently in public beta. it lets you import Bunny Loader mods into tModLoader.

1. download [BLoader-1.2.1.zip](https://github.com/ishak12ski-afk/BLoader/releases/download/v1.2.1/BLoader-1.2.1.zip)
2. install python 3.12 and .NET SDK 8 or newer
3. extract the zip into `Documents\My Games\Terraria\tModLoader\`
4. launch tModLoader and enable BLoader
5. put your `.bl` mods into `Documents\My Games\Terraria\tModLoader\ModSources\BlpcBunnyApi\mods\`
6. wait for the automatic import to finish
7. reopen the manage mods menu and enable your imported mods
8. reload mods and enjoy!

## a few things to keep in mind

- **do not extract the .bl files**
- only use mods you trust and install all required mod dependencies
- if you already installed `BLoader.tmod` separately, remove it before installing the full package
- the standalone `BLoader.tmod` only provides the API. you need the full zip for automatic import
- some Bunny Loader mods may not work yet
- if something goes wrong, check `ModSources\BlpcBunnyApi\import.log` in your tModLoader folder

## source

the tModLoader project is in [ModSources/BlpcBunnyApi](ModSources/BlpcBunnyApi). the importer and its tests are in [runtime](runtime). run `python -I -B runtime/test_inbox.py` to test the import queue. for tests that use Bunny Loader sources, run `git submodule update --init` first.

[BLPC development notes](BLPC.md) · [Bunny Loader credits and licensing](BUNNY-LOADER-NOTICE.md)
