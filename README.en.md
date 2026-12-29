<h1 align="center"><img src="docs/icon.png" width="48" height="48" alt=""> NASVIew</h1>

<p align="center">Browse photos, comics and PDFs directly from folders and archives.</p>

[**0.37.0 Open Beta 1 · Icon refresh**](https://github.com/neoaxissystems-prog/NASVIew/releases/tag/v0.37.0-beta.1.icon.1) ![Windows x64](https://img.shields.io/badge/Windows-x64-2368af) [![Downloads](https://img.shields.io/github/downloads/neoaxissystems-prog/NASVIew/total)](https://github.com/neoaxissystems-prog/NASVIew/releases) [![GPL v3](https://img.shields.io/badge/license-GPL--3.0--only-6741a5)](LICENSE)

**[日本語](README.md)**

[Guide](docs/guide.en.md) · [Shortcuts](docs/shortcuts.en.md) · [FAQ](docs/faq.en.md) · [Changes](CHANGELOG.md)

## Download

Windows x64 · .NET Framework 4.8 · English and Japanese

> **Unsigned release.** Windows may warn or block execution. Before running or extracting, compare the file’s SHA-256 with the [release notes](https://github.com/neoaxissystems-prog/NASVIew/releases/tag/v0.37.0-beta.1.icon.1). Keep Windows protections enabled.

| Package | Instructions |
| --- | --- |
| [Installer](https://github.com/neoaxissystems-prog/NASVIew/releases/download/v0.37.0-beta.1.icon.1/NASVIew-0370-beta1-icon1-Setup-x64.exe) | Close the viewer and run NASVIew-0370-beta1-icon1-Setup-x64.exe. |
| [Portable](https://github.com/neoaxissystems-prog/NASVIew/releases/download/v0.37.0-beta.1.icon.1/NASVIew-0370-beta1-icon1-Portable-x64.zip) | Extract to a writable folder. Keep NASVIew.portable beside NASVIew.exe and run the EXE. |

<p align="center"><a href="docs/browse-en.gif"><img src="docs/browse-en.gif" width="640" alt="Select the first thumbnail and step through six photos"></a></p>

_AI-generated photos · [Still screenshot](viewer-en.png)_

## Your first minute

1. Drop an image, archive or PDF into the window. Press **Ctrl+F** to pick a folder.
2. Press **← / →** to browse. Move the pointer to the bottom edge for the thumbnail strip shown above. Press **Tab** for the grid.
3. **0** fits the image and **1** shows actual size. When zoomed out, hold the left mouse button over a detail to inspect it at actual size. Release to return.

### Hold to zoom

Hold the left mouse button to view at 100%. Release to restore the previous zoom.

<p align="center"><a href="docs/zoom-en.gif"><img src="docs/zoom-en.gif" width="640" alt="Hold the left mouse button to view at 100%. Release to restore the previous zoom."></a></p>

## Browse and organize

- **Select photos.** Rate or convert multiple images from the grid. Find identical files or visually similar shots.
- **Read comics.** Use two-page spreads, right-to-left navigation or continuous reading. Choose how deeply to scan folders and whether to include archives.
- **Save for later.** Press F to mark a favorite, organize favorites into groups and press F5 for a slideshow.

### Two-page view and reading direction

Press **D** for a two-page spread. **→** advances two images. **Ctrl+D** swaps the reading direction while **←** still goes back. Press **D** again for a single page.

<p align="center"><a href="docs/spread-en.gif"><img src="docs/spread-en.gif" width="640" alt="Two-page view and reading direction"></a></p>

### Continuous reading

Choose **Open → Continuous reading…** and scroll down with the mouse wheel. Select **Return here** to open the current page in the main viewer.

<p align="center"><a href="docs/scroll-en.gif"><img src="docs/scroll-en.gif" width="312" alt="Continuous reading"></a></p>

## Supported formats

| Type | Support |
|---|---|
| Images | JPEG, PNG, BMP, GIF, TIFF, ICO and a subset of PSD |
| Windows codec dependent | WebP, HEIC, AVIF, JXL and camera RAW. Animated AVIF support is partial |
| Archives | Standard ZIP and CBZ work out of the box. RAR, CBR, 7Z and encrypted ZIP require a separate [7-Zip x64](https://www.7-zip.org/) installation |
| PDF | Page navigation, grid and zoom. No text search, editing or password entry |

## Testing and feedback

See the [test guide and known limitations](docs/beta.en.md). [Report a bug or suggest an improvement](https://github.com/neoaxissystems-prog/NASVIew/issues/new/choose). Please report [security issues privately](SECURITY.md).

## Support NASVIew

If you enjoy NASVIew, you can [support development on GitHub Sponsors](https://github.com/sponsors/neoaxissystems-prog) with a one-time or monthly contribution.

Sponsorship is entirely optional. All features are free for everyone, with no sponsor-only perks.

## Privacy and license

Image searches and viewing run locally. No ads, automatic updates or update checks. See [privacy and local storage](PRIVACY.en.md).

This version is available under [GNU GPL v3 only](LICENSE). Earlier releases retain their own terms.

[Code signing policy](SIGNING.md) · [Security](SECURITY.md) · [Build from source](docs/guide.en.md#build)

© 2026 Neo Axis Systems · [neoaxis.systems@gmail.com](mailto:neoaxis.systems@gmail.com)
