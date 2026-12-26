# PawCursor for macOS (unofficial)

An unofficial port of [PawCursor](https://github.com/miniongk/PawCursor) by miniongk, ported by [Alcatraz1337](https://github.com/Alcatraz1337) and released under the same [MIT License](../LICENSE). PawCursor was inspired by Bitan’s [Cat Cursor](https://www.catcursor.space/).

The same kitten as on Windows: motion, coats, effects, sounds, languages and the Studio panel are compiled from the shared files in [`../src`](../src). This folder holds only what macOS needs.

macOS 12 or later, Apple silicon and Intel. No .NET runtime and no permissions are required.

## Build

On a Mac with the .NET 8 SDK and the Xcode command line tools:

```bash
macos/build.sh
open bin/PawCursor-macos.dmg
```

The app is signed ad hoc unless `SIGN_IDENTITY` names a Developer ID certificate. macOS blocks an ad hoc build that was downloaded: open it once, then allow it under System Settings → Privacy & Security.

`PawCursor --self-test <folder>` runs the shared motion checks, saves pictures of everything that is drawn and then leads the real app with simulated input for about 20 seconds. It moves the pointer and clicks, so leave the mouse alone meanwhile.

## Layout

| File | Contents |
| --- | --- |
| [App.cs](src/App.cs) | Input, frame timer, settings, menu bar item (counterpart of `Desktop.cs`) |
| [StudioHost.cs](src/StudioHost.cs) | Studio window (counterpart of `StudioWindow.cs`) |
| [Toys.cs](src/Toys.cs) | Toy pointers and laser trail (counterpart of `CursorToys.cs`) |
| [Overlay.cs](src/Overlay.cs) | Transparent click-through window |
| [FrameTimer.cs](src/FrameTimer.cs) | Timer that keeps 60 frames a second |
| [Drawing.cs](src/Drawing.cs) | The part of GDI+ the shared files use, drawn with Quartz |
| [Sound.cs](src/Sound.cs) | The part of `SoundPlayer` the shared files use |
| [Native.cs](src/Native.cs) | System calls |

Files in `../src` are compiled twice: by the .NET Framework compiler on Windows (C# 5) and by the .NET 8 SDK here. Keep them to C# 5 and free of window system calls. A GDI+ member that is new to them may have to be added to `Drawing.cs`.

## Differences from Windows

- **Option + P** opens Studio, as do Option + middle click and the menu bar paw. Quit from Studio.
- macOS does not tell apps when another app shows the busy pointer, so the kitten never plays its loading pose by itself.
- macOS cannot replace the pointer for all apps. A toy hides the pointer and draws itself in its place, so it also covers the text and resize pointers. Hiding uses a private system property; if a future macOS drops it, only the toys stop working.
- "Hide in screenshots" works with older capture tools only. Recent versions of macOS may capture the kitten anyway.
- Shakes of the pointer are measured in points rather than pixels and may be up to 900 points wide, so they work on Retina displays.
- Settings are kept in `~/Library/Application Support/PawCursor/settings.txt`, in the same format.
