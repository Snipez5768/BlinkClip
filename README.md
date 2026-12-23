# BlinkClip

**Clipboard and screenshots for Windows 10 and 11, in one small app.** Win + V opens your history right at the text cursor. Add screenshots with an editor, text from images, and a stack that pastes what you copied one by one. And two eyes that watch along.

<img src="docs/media/auftakt.webp" width="100%" alt="Win + V opens the history at the cursor, an entry gets pinned, a link gets pasted">

**[⬇ Download BlinkClip](https://github.com/Snipez5768/BlinkClip/releases/latest/download/BlinkClip-Setup.exe)** · **[▶ Watch the film](https://snipez5768.github.io/BlinkClip/)** (1:14 minutes, no sound)

| Shortcut | What it does |
|---|---|
| **Win + V** | Open the history |
| **Ctrl + Alt + S** | Screenshot: area, window or full screen |
| **Ctrl + Alt + R** | Capture the same area again |
| **Ctrl + Alt + T** | Copy text from the screen |
| **Ctrl + Alt + V** | Start or end the copy stack |

You can change every shortcut. The app speaks English and German.

## Everything at a glance

<img src="docs/media/ueberblick.png" width="100%" alt="Overview: history, copy stack, screenshot, editor, search, text from screen and wide view">

## Search

Open the window and start typing. Search also finds words that appear in images.

<img src="docs/media/suche.webp" width="100%" alt="Searching for invoice finds a file and an image that contains the word">

## Copy stack

Check several entries, click **As stack**, and every Ctrl + V pastes the next one. The island at the top keeps count.

<img src="docs/media/stapel.webp" width="100%" alt="Three entries get checked and fill in a form with three presses of Ctrl + V">

## Screenshot

Drag an area, let go, done. The image flies into the corner and is on your clipboard. A file is only created when you click Save.

<img src="docs/media/screenshot.webp" width="100%" alt="An area is dragged, the capture flies into the bottom right corner">

## Editor

Right-click the image in the corner: pen, marker, arrow, shapes, text, numbers, pixelate and crop.

<img src="docs/media/editor.webp" width="100%" alt="An arrow and numbers are added in the editor, the password gets pixelated">

## Text from screen

Press Ctrl + Alt + T, drag an area, and the text inside is copied. The recognition is built into Windows and runs on your PC.

<img src="docs/media/text.webp" width="100%" alt="Text is copied from an image and pasted into a note">

## Views and settings

Ctrl + B switches between compact and wide. The rest is behind the gear.

<img src="docs/media/ansichten.webp" width="100%" alt="The window grows wide and shows a large preview, then the settings open">

## Privacy

- History and screenshots live in memory only. They are gone after you quit.
- Pinned texts are only kept if you turn that on, encrypted for your Windows account.
- Recognized passwords disappear after one minute. Password managers are skipped.
- BlinkClip only goes online when you open a link or an address yourself, and once a day to ask GitHub for a new version. You can switch that off, and nothing is installed without a click.

## Install

1. Download and run [`BlinkClip-Setup.exe`](https://github.com/Snipez5768/BlinkClip/releases/latest/download/BlinkClip-Setup.exe). No admin rights and no .NET needed.
2. The setup is not signed, so Windows may warn you. Click *More info*, then *Run anyway*.
3. Pick your language and press **Win + V**.

BlinkClip tells you about new versions. To check by hand, go to *Settings › Updates*.

To remove it: Windows *Settings › Apps › Installed apps › BlinkClip*.

## Build it yourself

Needs the .NET 10 SDK. Just the app:

```powershell
dotnet publish -c Release -o publish
```

With the installer (also needs `vpk`):

```powershell
.\scripts\release.ps1 -Version 1.1.0
```

## More

- [Guide](docs/guide.md): what else BlinkClip can do. The [full manual](docs/anleitung.md) is in German.
- [All images and videos](docs/media)
- [Source of the mockups](docs/praesentation): HTML scenes, recorded with [.render](.render)

---

<sub>Images and videos are rebuilt mockups with made-up examples. Sizes, colors and icons come from the app.</sub>
