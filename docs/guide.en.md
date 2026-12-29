[Home](../README.en.md) · [Guide](guide.en.md) · [Shortcuts](shortcuts.en.md) · [FAQ](faq.en.md) · [Changes](../CHANGELOG.md)

[日本語](guide.md)

# Using NASVIew

## 1. Download and verify

Choose the installer (EXE) or portable package (ZIP) on the [release page](https://github.com/neoaxissystems-prog/NASVIew/releases/tag/v0.37.0-beta.1.icon.1). Open PowerShell in the download folder and run the matching line.

~~~powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\NASVIew-0370-beta1-icon1-Setup-x64.exe
Get-FileHash -Algorithm SHA256 -LiteralPath .\NASVIew-0370-beta1-icon1-Portable-x64.zip
~~~

Compare all 64 hash characters with the matching filename on the release page. Stop on a mismatch or threat detection. A matching digest does not establish publisher identity or safety.

- Installer: run NASVIew-0370-beta1-icon1-Setup-x64.exe. Registering file types does not change Windows defaults.
- Portable: extract to a writable location, keep NASVIew.portable next to NASVIew.exe and launch the viewer.

## 2. Browse a trip folder

Suppose Trip contains Day 1, Day 2 and a ZIP. In Settings → Files, choose depth **1**, enable **Include archives**, and save. Press Ctrl+F and select Trip. Choose all levels for deeper folders. Opening one photo directly limits browsing to its folder.

Move the pointer to the bottom edge and select a thumbnail. Press Tab for the grid and Ctrl+wheel to resize tiles. Press Ctrl+K to filter by part of a filename and Ctrl+Shift+F to clear the filter.

## 3. Pick your best shots

- When zoomed out, hold the left button still near the center for about 380 ms to inspect a detail at actual size. The edges navigate instead. M toggles the magnifier.
- Press F to mark a favorite. Press Ctrl+Shift+B, create a group and check it. Open the group and press F5 to start or stop the slideshow. Removing a favorite with F removes it from all groups but keeps the file.
- Under Open → Rate and convert, choose Find duplicates for identical file contents or Find similar images for approximate matches based on light patterns and color. Searches cover the current list including archive entries and exclude PDF pages. Nothing is deleted automatically.
- In Grid, Ctrl+click toggles an item and Shift+click selects a range. Convert selected stills to a separate folder. Existing output names are skipped.

## 4. Read comics and PDFs

Drop the file into the window. D toggles spreads and Ctrl+D switches reading direction. In right-to-left mode the left edge advances. Rotation and deletion in a spread target the first image in reading order. PDF pages render at up to 2,400 pixels on the long edge.

<p align="center"><a href="spread-en.gif"><img src="spread-en.gif" width="640" alt="Two-page view and reading direction"></a></p>

### Continuous reading

Choose **Open → Continuous reading…** and scroll down with the mouse wheel. Select **Return here** to open the current page in the main viewer.

<p align="center"><a href="scroll-en.gif"><img src="scroll-en.gif" width="312" alt="Continuous reading"></a></p>

## 5. Update or uninstall

Close the viewer and run the new installer to update. Setup also offers uninstall. Settings and history remain on disk. See [storage and removal](../PRIVACY.en.md) before uninstalling if you want to clear them.

## Build

Use Windows x64, .NET Framework 4.8 and Windows PowerShell 5.1. Run from the source root.

~~~powershell
./src/build.ps1
./check.ps1
~~~

This builds the viewer and installer. Optional archive tests skip when 7-Zip is absent.
