<img src="Assets/phr-multi-cue.svg" alt="phr-multi-cue logo" width="160">

# phr-multi-cue

A Windows media player for live show control. It plays videos, audio files and still images from a media list to one or more fullscreen displays, while the operator keeps a separate control window with preview and program monitors.

Built with C# / .NET 10, WPF and [libmpv](https://mpv.io/) for hardware-accelerated playback.

**Version:** 0.9.10

> **Status:** early development. Every change is built and tested automatically on a Windows server, but not on real output displays. See [Testing status](#testing-status). The user interface is in English and can be switched to German.

## Features

- **Up to four independent outputs**, each with its own display, media list, preview, program monitor and audio device
- **Colour-coded outputs**: the same red, green, blue or yellow number marks an output in the control window and in the settings
- **Clean output**: borderless, black when idle, correct aspect ratio, no on-screen display or cursor
- **Preloaded decks**: two hidden decks per output keep items ready, usually the next and the previous one or the selected and the next one, to keep switching delays short
- **Settings per item**: loop or play once, stop (black), pause (last frame) or play the next item at the end, start and end time, level from −12 to +12 dB, mute
- **Playlists**: items can start the next one automatically, and the list repeats from the top (see [Playlists](#playlists))
- **Seamless loops**: picture and sound repeat without a pause (see [Seamless loops](#seamless-loops))
- **Watch folder**: files copied into a folder fill the media lists automatically
- **Missing files**: a "File removed" image replaces files that have been deleted (see [Deleted and changed files](#deleted-and-changed-files))
- **Output sync test**: starts a test clip on all outputs at the same time (see [Output sync test](#output-sync-test))
- **Timecode** in `hh:mm:ss:ff`, with a large remaining time and what follows it; every output tab shows its own remaining time
- **USB presenter support** for next and previous
- **TCP API** for Bitfocus Companion and other controllers, for single outputs or [all outputs at once](#addressing-outputs)

## Download

Ready-to-run versions are on the [releases page](https://github.com/chmee-phreekz/phr-multi-cue/releases). Unpack the ZIP file into a folder and start `phr-multi-cue.exe`. There is nothing to install, and the PC does not need .NET.

| File | Content |
|---|---|
| `phr-multi-cue.exe` | The complete app |
| `libmpv-2.dll` | The player library; it must stay next to the executable |
| `LICENSE.txt`, `licenses\` | License of the app, and the licenses and origin of libmpv |

The executable is not code-signed, so Windows may show a SmartScreen warning at the first start.

## Requirements

- Windows 10 or 11 (64-bit)
- To build: the .NET 10 SDK

## Building

1. Get `libmpv-2.dll` (64-bit), which is **not included** in this repository. This script downloads a current LGPL build with its license texts into the `libmpv\` folder:

   ```
   powershell -ExecutionPolicy Bypass -File tools\get-libmpv.ps1
   ```

   You can also put your own `libmpv-2.dll` there, for example from an `mpv-dev-x86_64` package linked on the [mpv installation page](https://mpv.io/installation/).
2. Build a single executable, with `libmpv-2.dll` next to it, in the folder `package`:

   ```
   dotnet publish -c Release -o package
   ```

For development, `dotnet build` or an IDE that supports .NET 10 is enough.

The version number is set in `<Version>` in `phr-multi-cue.csproj` and shown in the title bar. The publisher, `chmee-phreekz`, is set there in `<Company>` and `<Authors>` and appears in the file properties of the executable.

### Releases

GitHub Actions builds every pull request on Windows and runs `tools\smoke-test.ps1` (see [Testing status](#testing-status)). When a change reaches `main` and there is no release for the version in the project file yet, the build is published as release `v<version>`. To publish a new release, raise `<Version>`.

Each release contains the newest LGPL build of libmpv from [zhongfly/mpv-winbuild](https://github.com/zhongfly/mpv-winbuild) at that time. `licenses\libmpv.txt` names the exact version. To use another version, replace `libmpv-2.dll`.

## Getting started

1. Connect the output display and start `phr-multi-cue.exe`. Output 1 automatically uses the first display that is not the main display. Without a second display, a test window opens instead.
2. Drag files or folders into the window, or click **Add media**.
3. Select an item to load it into the preview on the left.
4. Click **Play** to send it to the output on the right.

Lists are saved automatically.

### Media list

Click a row to select it. Only the selected row shows fields for editing; all other rows show plain text.

| Column | Meaning |
|---|---|
| No. | Number for the API, for example `PLAY 3`. Point at a row and click here to play the item. On the output, the row is tinted in the colour of the output |
| Name | File name, shortened if it is too long; point at it for the whole name, the folder, format, codecs, length, size and date of the file |
| Length | Time between start and end |
| Format | Resolution and frame rate, or `Audio`; point at it for the codecs |
| At end | `Loop`, `Stop` (black), `Pause` (hold the last frame) or `Next` (play the next item, see [Playlists](#playlists)) |
| Start / End | Start and end time as `hh:mm:ss:ff`; `—` means the beginning or end of the file |
| Level | Mute button and level in dB; use the slider, type a value or use the mouse wheel (0.5 dB steps) |

Still images are shown for 10 seconds by default. Change **End** to set a shorter or longer duration. For videos and audio, you can also set start and end from the current preview position with **Set start** and **Set end**. The bright part of the preview timeline is the part that will play. The preview also shows the full length of the file next to the position, and the start and end time on either side of the buttons once they are set.

**Next, previous and Companion** change the output only. The selected item and the preview stay as they are.

**T-10** next to the pause button of the output jumps to 10 seconds before the end time of the running item, or to its start if it is shorter. A paused item stays paused; an item holding its last frame plays again.

The thumbnails come from Windows. Files for which Windows has no thumbnail show an icon instead.

**Reorder:** drag a row (Esc cancels), or press Alt with the up or down arrow.

**Remove:** click the bin in the selected row or press Delete. The item after it is selected, or the previous one if it was the last, so you can click repeatedly to clear a list from any point. **Undo** in the message at the bottom or Ctrl+Z brings items back one by one. An item that is on the output needs a second click, which also stops playback.

### Playlists

Set **At end** to `Next`, and the next item in the list starts automatically when this one ends. After the last item, playback continues with the first. If all items are set to `Next`, the whole list runs in an endless loop.

- **Mixing:** each item has its own setting. An item set to `Stop` or `Pause` ends the automatic run there, and an item set to `Loop` repeats until you move on.
- **End of the list:** every "next" jumps from the last item to the first: `Next` in this column, the button, the presenter and the TCP commands `NEXT` and `PLAY NEXT`. "Previous" stops at the first item. In a list with only one item, "next" starts that item again.
- **Stills** advance after their display duration.
- **Missing files** are not skipped: the "File removed" image is shown for 5 seconds, then the list continues (see [Deleted and changed files](#deleted-and-changed-files)).
- **Skipped items:** files that are being replaced are skipped. The automatic change also skips files that cannot be loaded. If nothing can be played, the output goes black.
- **Selection:** every change to another item leaves the selected item and the preview as they are, so you can prepare other items while the list runs. The tinted row in the list is the item on the output.
- **Transition:** the next item is loaded about 5 seconds before the end. The change is a hard cut; the last frame may stay on screen for a moment.
- **Older versions:** version 0.8.18 and earlier cannot read lists that contain `Next` and start with an empty list instead. Back up the [data files](#data-files) before going back.

### Seamless loops

Items set to `Loop` repeat without a held frame or a gap in the sound, also with a start and end time inside the file. The section is played as one long timeline of repeats instead of jumping back at the end.

- **Exceptions:** MPEG streams (`.ts`, `.m2ts`, `.mts`, `.mpg`, `.vob` and similar) and raw H.264/HEVC files jump back at the end, with a short pause. Convert them to MP4, MOV or MKV for a seamless loop.
- **Very long runs:** after 20,000 repeats or 7 days, whichever comes first, playback jumps back once with a short pause.
- **Changing a running item:** a new start time, end time or switch to `Loop` takes effect when the current pass ends. That one transition may show a short pause.
- **Lists from older versions:** an item may loop with a short pause until the player has read the missing file details in the background.
- **Sound:** the end of the clip must fit its beginning. The player does not crossfade.
- **Decoding:** looping videos use hardware decoding with a copy to main memory, and decode up to one second ahead. This needs more memory than normal playback, especially in 4K.

### Deleted and changed files

The player checks the files of all lists about once a second, with or without the watch folder.

**Deleted, moved or renamed files:** the item turns red and stays in the list. In its place, the output shows an image with a yellow exclamation mark and the text "File removed" on black.

| Situation | Result |
|---|---|
| Playing | The image replaces the picture and sound about 1 to 2 seconds after the file was deleted |
| Started while the file is missing | The image appears instead of the item, also with `NEXT`, `PLAY <n>`, `OUT0` and in playlists |
| Paused, or holding the last frame | The current picture stays; the image appears when you resume |
| Selected | The image appears in the preview |

- **Duration:** the image stays for 5 seconds. Then the item's **At end** setting applies: `Stop`, `Pause` or `Next`. With `Loop`, it stays until you play something else or the file is back.
- **File is back:** the item is available again. A loop that shows the image returns to the file by itself.
- **Drive or network share unavailable:** a running item is not interrupted while the player can still read it. If it ends early for this reason, the image appears.
- **API:** `POLL` and `STATUS` report the item as usual. While the image is shown, the times refer to the image.

The image is part of the executable. To use your own, put a PNG as `Assets\File-removed.png` next to the executable.

**Changed files** (same name): the item keeps its settings, and length and format are read again as soon as the file is complete. A running loop then switches to the new version; an item that plays once continues, and uses the new version the next time it starts. If a program overwrites the file in place, the picture may break up or playback may end early. Until the file is complete, the item cannot be started. If the new version is unreadable, the item turns red, and the output keeps its last picture or goes black, depending on the item's settings.

### Keyboard and USB presenter

| Key | Action |
|---|---|
| Page Down / Right arrow | Play the next item; after the last item, the first |
| Page Up / Left arrow | Play the previous item |
| Alt + Up / Down arrow | Move the selected item in the list |
| Delete | Remove the selected item |
| Ctrl+Z | Undo the last removal |

The control window must have focus. Arrow keys keep their normal function while you are editing a field. Sliders react to the up and down arrows only. After you use the preview with the mouse, the keys act on the output again.

### Language

The interface is in English by default. To switch to German, open **Settings**, click **General** and change **Language / Sprache**. The change applies immediately and does not interrupt playback. TCP commands and replies are the same in both languages.

### Multiple outputs

Click the gear button at the right end of the bar above the media list to open **Settings**. Under **Outputs**, each output has its own tile, where you switch it on and choose its display and audio device. The main display is reserved for the control window. HDMI and DisplayPort audio appear as separate Windows audio devices. The app cannot tell which one belongs to which display, so assign them yourself.

Each output has a fixed number and colour, which appear on its tile in the settings, on its tab and next to the program monitor. The row of the item on the output is tinted in the same colour:

| Output | Colour |
|---|---|
| 1 | Red |
| 2 | Green |
| 3 | Blue |
| 4 | Yellow |

A selected display or audio device that is currently missing is shown as **Not connected** and stays selected when you save.

Two buttons below the tiles help with the setup:

- **Identify** shows a test image on every display in use, until you click the button again or close the settings. It shows the number and colour of the output, a white border, and 4:3 and 2.35:1 frames, all with 2-pixel lines. It follows the current selection, even before you save. If several outputs use the same display, all their numbers appear. Playback continues underneath. Test windows show no image.
- **Start sync test** plays a test clip on all outputs (see [Output sync test](#output-sync-test)).

Changes to outputs, hardware acceleration and the API need a restart; language and watch folder apply when you save. If a restart is needed, the dialog offers **Save and restart** in addition to **Save**. The watch folder stays on or off as set in the dialog. If an item is active on an output, click a second time to confirm, because the restart interrupts all outputs.

Use the tabs above the media list to switch between outputs. All outputs keep playing regardless of the selected tab. To control single outputs or all of them over the network, see [Addressing outputs](#addressing-outputs).

### Watch folder

Open **Settings** and choose a folder under **Watch folder**. The first time, the folder dialog opens in your Videos folder. Switch it on or off with the switch next to it. Both settings take effect immediately when you save. Switching it off leaves the lists as they are and keeps the folder, so you do not have to look for it again.

The folder is saved, but the switch is not: **after every start of the app, the watch folder is off.** To switch it on at startup, for example from the Windows startup folder or the Task Scheduler, use the command-line parameter:

```
phr-multi-cue.exe --watchfolder [path] enable
```

| Example | Result |
|---|---|
| `--watchfolder "D:\Show Media" enable` | Uses this folder, saves it as the new setting, and switches the watch folder on |
| `--watchfolder enable` | Switches the watch folder on with the saved folder |
| `--watchfolder disable` | Leaves it off, as without the parameter |

The path must be a full path; use quotation marks if it contains spaces. If the parameter is wrong, the watch folder stays off, and the reason appears in a message and in `error.log`. If the folder is not available yet, for example a network drive after signing in, the app waits for it.

If you switch on a different folder than last time, the items of the previous folder are removed from the lists.

While the watch folder is on, **WATCHFOLDER ACTIVE** is shown in black on amber in the middle of the title bar. It does not blink, and it stays on if the folder is temporarily unavailable; a message reports that.

| Folder content | Result |
|---|---|
| No `Display1` to `Display4` subfolders | Media files in the folder itself fill the list of output 1 |
| At least one of `Display1` to `Display4` | `Display<n>` fills the list of output *n*; files in the main folder are ignored |

`Display<n>` refers to the output number, not to the Windows display number. An output must be enabled in the settings for its folder to be used. Other subfolders are not read.

- **Order:** new files are sorted in alphanumerically, so `2.mp4` comes before `10.mp4`. Items you have moved by hand stay where they are, and items from other folders remain in the list.
- **Copying:** a file appears once it has been copied completely, usually after 2 to 3 seconds.
- **Deleting:** the item disappears from the list. If it is playing, the "File removed" image replaces it, and the item is removed when it is no longer on the output.
- **Replacing** (same file name) works as described in [Deleted and changed files](#deleted-and-changed-files). A paused loop switches to the new version when you resume.
- **Unreadable files** are skipped and recorded in `error.log`. If a replacement is unreadable, the item turns red.
- **Folder unavailable** (for example, a disconnected drive): the lists stay unchanged until it is back.
- **Removing** an item only takes it out of the list. It returns if the file changes, is copied in again, or the watch folder is switched on again.

A renamed file counts as a new file and starts with default settings.

## TCP API

The API is enabled by default on port **9300**. You can change the port or disable the API in the settings.

> **Security:** the API has no authentication and listens on all network interfaces. Use it only on a trusted network. Windows Firewall may ask you to allow access.

Send one text command per line. Commands are not case-sensitive. Each reply is one line starting with `OK` or `ERR`.

| Command | Action |
|---|---|
| `PLAY` | Resume if paused, otherwise play the selected (or first) item. After `NEXT`, `PREV` or `PLAY <n>`, this is the item they started, until you select another one |
| `PLAY <n>` | Play item *n*, counting from 1 |
| `PLAY NEXT`, `NEXT` | Play the next item; after the last item, the first |
| `PLAY PREV`, `PREV` | Play the previous item; at the first item, nothing changes |
| `PAUSE` | Toggle pause |
| `PAUSE ON`, `PAUSE OFF` | Set pause explicitly |
| `STOP` | Stop playback |
| `STATUS` | Returns `OK STATUS <state> <index> <count>` |
| `POLL`, `TIME` | Returns the state and timecodes (see below) |
| `OUTPUTS` | Lists the active outputs, e.g. `OK OUTPUTS 1,2` |
| `LIST`, `LIST ALL` | Returns the media lists of all active outputs (see below) |
| `LIST <n>`, `OUT<n> LIST` | Returns the media list of output *n* |

Without a prefix, commands go to one output. See [Addressing outputs](#addressing-outputs) for the others.

### Addressing outputs

Every output has its own media list and its own playback. Put a prefix in front of any command to choose the output it goes to:

| Prefix | Goes to | Example |
|---|---|---|
| none | The first active output, normally output 1 | `PLAY NEXT` |
| `OUT1` to `OUT4` | This output only; the others are not affected | `OUT2 PLAY 3` |
| `OUT0` | All active outputs | `OUT0 PLAY 3` |

- **Spelling:** `OUT2`, `O2`, `OUTPUT2` and `OUT 2` are the same.
- **Number:** the output number is the one in the settings and on the tabs above the media list. It is not the Windows display number. Which display an output uses is set in the settings.
- **Selected tab:** the output shown in the control window does not matter.
- **Inactive outputs:** `OUTPUTS` returns the active outputs. A command to any other output is answered with `ERR unknown output <n>`.
- **Without a prefix:** `LIST` returns the lists of all outputs.

Examples for a setup with three outputs:

| Command | Result |
|---|---|
| `OUT1 PLAY 2` | Output 1 plays item 2 of its list |
| `OUT3 PAUSE ON` | Output 3 pauses, outputs 1 and 2 keep playing |
| `OUT2 POLL` | State and timecodes of output 2 |
| `OUT0 PLAY 1` | Each output plays item 1 of its own list, all starting together |
| `OUT0 STOP` | All outputs go black |

#### All outputs with OUT0

`OUT0` works with every command. Each output uses its own list, so `OUT0 PLAY 3` plays item 3 of list 1 on output 1, item 3 of list 2 on output 2, and so on.

- **`PLAY`, `NEXT`, `PREV`:** all outputs load their item first and then start together. This takes slightly longer than on a single output; until then, the current items keep playing. An output that is not ready in time does not hold up the others and starts as soon as it can. A new `PLAY` or `STOP` replaces a start that is still being prepared.
- **`PLAY` without a number:** paused outputs resume, the others play their selected (or first) item.
- **`PAUSE`:** if at least one output is playing, all outputs pause. Otherwise all paused outputs resume, and outputs stopped on the last frame start again.
- **End of the list:** with `NEXT`, each output jumps from the last item of its own list to the first. With `PREV`, an output that is at its first item stays as it is.
- **Only one active output:** `OUT0` behaves exactly like the command without a prefix, including the reply.

The outputs are not kept in sync after the start (see [Output sync test](#output-sync-test)).

With several outputs, `POLL`, `TIME` and `STATUS` return one entry per output, separated by `||` and starting with the output number:

```
OK POLL 1;PLAYING;3;12;00:00:12:05;00:01:00:00;00:00:47:20;film.mp4||2;NONE;0;5;--:--:--:--;--:--:--:--;--:--:--:--;
OK STATUS 1 PLAYING 3 12||2 NONE 0 5
```

All other replies are the same as for a single output. If some outputs cannot start an item, the rest still play, and the reply names the ones that could not. It starts with `ERR` only if no output could:

```
OK PLAY 5||2;ERR index 5 (1-3)
ERR 1;ERR index 9 (1-5)||2;ERR index 9 (1-3)
```

### Replies

`POLL` replies with fields separated by semicolons:

```
OK POLL <state>;<index>;<count>;<elapsed>;<total>;<remaining>;<name>
OK POLL PLAYING;3;12;00:00:12:05;00:01:00:00;00:00:47:20;film.mp4
```

The state is `NONE`, `PLAYING`, `PAUSED` or `HELD` (stopped on the last frame). Times are relative to the item's start and end. When nothing is playing, the index is `0` and the times are `--:--:--:--`.

`LIST` replies with file name, length and mode of every item, in list order:

```
OK LIST <output>;<count>|<name>;<length>;<mode>|<name>;<length>;<mode>
OK LIST 1;2|film.mp4;00:01:00:00;ONCE|loop.mov;00:00:20:12;LOOP
```

With several outputs, the lists follow each other in the same line, separated by `||`. An empty list is returned as `<output>;0`:

```
OK LIST 1;1|film.mp4;00:01:00:00;ONCE||2;0
```

The length is the full length of the file, as in the **Length** column, regardless of the item's start and end. The mode is `LOOP` or `ONCE`. File names can contain semicolons but never `|`, so split at `||`, then at `|`, and read the length and mode from the end of each entry. The position in the list is the number for `PLAY <n>`.

### Bitfocus Companion

Add a Generic TCP/UDP connection with the player's IP address and port 9300, then send commands such as `PLAY NEXT` ending with `\n`.

## Data files

Settings, lists and logs are stored in `%AppData%\phr-multi-cue`:

| File | Content |
|---|---|
| `settings.json` | Language, outputs, hardware decoding, API and watch folder settings |
| `playlist.json` | Media list of output 1 |
| `playlist2.json` to `playlist4.json` | Media lists of outputs 2 to 4 |
| `error.log` | Error messages |
| `bundled\` | "File removed" image and sync test clip, unpacked from the executable when needed |

The app used to have other names and data folders: Media Player Regie with `%AppData%\MediaPlayerRegie` up to version 0.8.15, and av-multi-cue with `%AppData%\av-multi-cue` up to version 0.9.4. On the first start under the new name, settings and lists are copied from the newer of these folders that contains any. The old folders are left unchanged.

## Project structure

| Path | Content |
|---|---|
| `MainWindow.xaml`, `MainWindow.xaml.cs` | Control window and API commands |
| `MainWindow.Settings.cs` | Settings dialog, identify and restart |
| `MainWindow.ApiAll.cs` | API commands for all outputs (`OUT0`) |
| `MainWindow.Files.cs` | Checks the files of all lists for deletion and changes |
| `MainWindow.Watch.cs` | Connects the watch folder to the outputs |
| `MainWindow.SyncTest.cs` | Output sync test |
| `MainWindow.Notify.cs`, `MainWindow.Thumbs.cs` | Messages, undo and thumbnails |
| `MainWindow.Overlay.cs`, `MainWindow.Reorder.cs` | Dialogs and title bar, clicking and dragging in the list |
| `App.xaml` | Colours and styles of all controls |
| `Api/` | TCP server and `LIST` replies |
| `Engine/` | Playback engine, output windows, output channels and watch folder |
| `Mpv/` | libmpv bindings, media analysis and audio device list |
| `Models/` | Media items, timecode, settings and list storage |
| `Native/` | Win32 windows that mpv renders into |
| `Helpers/` | Small layout controls, colour, level and output number helpers for the UI, the identify image, and the English and German texts |
| `Assets/` | App logo (`.svg` and `.ico`) and "File removed" image |
| `TestMedia/` | Test clip for the [output sync test](#output-sync-test) |
| `tools/`, `.github/workflows/` | libmpv download, smoke test and automatic build |

The preview and program monitors are native windows embedded in the WPF layout. WPF cannot draw over them, so they are hidden while a dialog is open; menus and tooltips are windows of their own and can cover them.

## Testing status

Every pull request and every change on `main` is built and tested on a Windows server at GitHub (`tools/smoke-test.ps1`), with the real app, libmpv and two outputs in test windows. The test covers taking over settings and lists from av-multi-cue, the TCP commands `PLAY`, `PAUSE`, `STOP`, `LIST`, `POLL` and `OUT0`, presenter keys, start and end times, automatic changes to the next item, missing files, level, mute, sorting, removing and undoing in the list, long file names, times that keep their width, T-10, keys after using the preview, next out of a running loop, next after selecting another item, the settings, the language switch, the sync test, window sizes, the format of the list files, and `--watchfolder`. All checks passed for version 0.9.10.

That server has no graphics card, no output displays and no sound device. Hardware decoding, real displays, sound, display scaling, touch, the file dialogs, dropping files from Explorer, **Identify** and **Save and restart** have therefore not been tested with the WPF version.

The control window is drawn without the graphics card. On the test server, version 0.9.6 could stop responding for up to 30 seconds because the window waited for the graphics while the videos kept them busy. Video playback is not affected by this setting. Whether the problem also occurred on PCs with a graphics card is not known.

Switching has been measured on the same server with 480×270 H.264 clips at 23.976, 25, 29.97 and 50 fps, looping and playing once. The frame rate made no difference. A preloaded item was on the output within 2 to 11 ms after the command, an item that had to be loaded first after up to about 0.2 seconds. The program monitor was level with the output, to about one frame, 0.2 to 0.7 seconds after the change; in version 0.9.8 this usually took 1 to 3 seconds. These times are measured inside the app, not on a screen. Version 0.9.10 corrects the program monitor less often, so that files with few or unevenly spaced frames, such as some WMV files, no longer make it speed up and slow down all the time. This has been compared with version 0.9.9 on Linux (libmpv alone) and on the Windows server, with WMV2 clips made for the test, not with a file from a show.

Seamless loops have been measured on Linux with the playback engine, libmpv 0.37 and software decoding, using short 720p H.264 clips at 25, 29.97 and 50 fps with AAC sound. Screen and sound recordings showed no held frame and no sound gap at the loop point. ProRes and WAV gave the same result with mpv alone, without the engine. Hardware decoding, 4K and Windows audio have not been tested.

The common start of the sync test has been measured on Linux with the playback engine, two and four outputs in small windows, a reduced 480×270 version of the clip, software decoding and virtual audio devices. The outputs were at most one frame apart, also after the clip had looped. Real displays, HDMI audio and hardware decoding have not been tested.

`OUT0` has been tested on Linux with the API command code, the playback engine, libmpv 0.37 and three outputs with small clips, without real video windows, sound devices or the TCP connection. With items that were not preloaded, the common start took about 0.3 seconds. Windows, hardware decoding, large files and HDMI audio have not been tested.

Playlists have been tested on Linux with the app of version 0.9.0 on Uno Platform, the playback engine, libmpv and small clips, without video windows, sound or hardware decoding: automatic changes, the jump from the last item to the first, stills, missing and broken files, and `NEXT`, `PREV` and `OUT0 NEXT` over TCP. A preloaded item started within a few milliseconds after the player had detected the end, which it checks every 40 ms. Windows, HDMI audio and 4K have not been tested.

The handling of deleted and changed files has been tested on Linux in the same way: deleting, moving away and restoring, overwriting, truncating and replacing files with unreadable data while they were playing, looping, paused, held or preloaded, in playlists, with `OUT0` on two outputs, and with the watch folder. Deleting an open file on Windows, disconnected drives and network shares have not been tested.

When you run it on the show PC for the first time, check:

- the first start under the new name: settings and all media lists from the older version are there
- the picture on the output displays: full screen, right aspect ratio, without cursor or symbols
- the position of the video monitors with display scaling, and when you move the window to a display with a different scaling
- the app logo in the taskbar and Alt+Tab, and on `phr-multi-cue.exe` in Explorer
- the title bar: dragging, double-click, snapping the window to a screen edge, and maximizing with several displays
- thumbnails in the list for your formats
- the level slider and dragging rows in the list with touch
- dropping files from Explorer, and the dialogs for adding media and choosing the watch folder
- switching between items without flashes or black frames, forwards, backwards and after selecting another item, and how closely the program monitor follows
- memory and graphics load with several outputs and 4K files: since version 0.9.9 each output keeps two items preloaded instead of one
- stopping, pausing and looping at the configured start and end times
- seamless loops with hardware decoding, in particular 4K and clips that start in the middle of a file
- changing the start, end or **At end** setting of an item while it is looping
- several outputs running at once, each with its own audio device
- **Identify** with several displays: the image fills the right display without a border or taskbar, stays above running playback, and disappears again
- **Save and restart**: the app comes back with the new outputs, and the API answers again
- starting with `--watchfolder "<path>" enable` from a shortcut or the Task Scheduler, and starting without it: the watch folder is off
- **Save and restart** with the watch folder on: it is on again afterwards
- a playlist with **At end** set to `Next`: the changes between items, the jump from the last item to the first, and sound over HDMI
- `OUT0 PLAY`, `NEXT`, `PAUSE` and `STOP` with several outputs, also while items are playing
- starting and stopping the output sync test in the settings, also while something is playing
- switching the language while an item is playing: all labels change
- copying large files into the watch folder, and that they only appear when complete
- deleting a file in Explorer while it is playing, looping, paused, preloaded or shown in the preview: Windows allows it, and the "File removed" image appears full screen
- replacing a file in the same situations, with and without the watch folder
- disconnecting a USB drive or network share while a file from it is playing

### Output sync test

Each output runs on its own clock. This test shows how far apart the outputs are, right after a common start and over time.

The clip `TestMedia/Sync-Test_1080p50_20s.mp4` (1920×1080, 50 fps, 20 seconds) is part of the executable. It shows:

- the timecode as `hh:mm:ss:ff` and a frame counter from 0000 to 0999
- a ring of 50 segments, in which the white marker moves on by one segment per frame (20 ms)
- a white flash of 2 frames and a 1 kHz beep of 50 ms on every full second, including 0

To run the test:

1. Set the displays to 50 or 100 Hz. At other refresh rates, frames stay on screen for different lengths of time.
2. Open **Settings** and click **Start sync test** under **Outputs**. The clip replaces whatever is playing on the active outputs, and hidden outputs are shown. The main display is not used.
3. Film the displays in one shot in slow motion (240 fps) and compare the white markers in a still from the recording. Each segment of difference is 20 ms.
4. Repeat after 10 and 60 minutes. The clip keeps looping after you close the settings. The difference right after the start is the start offset; any change after that is drift.
5. Click **Stop sync test** in the settings, or play any other item.

All outputs load the clip first and run it briefly, muted and out of sight, to wake up the audio devices. Then they start together. If one of them does not get ready in time, none starts. The outputs are not kept in sync after the start.

The clip does not appear in the media lists. In the API, `POLL` reports it with index `0`.

The result includes the delay of the displays themselves. Swap the displays to tell the two apart. `POLL` is only suitable for a rough check, because the outputs are queried one after another.

## License

[MIT](LICENSE). libmpv is a separate project with its own license terms; the texts are in the `licenses` folder of each release.
