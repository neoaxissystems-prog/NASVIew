[Home](../README.en.md) · [Guide](guide.en.md) · [Shortcuts](shortcuts.en.md) · [FAQ](faq.en.md) · [Changes](../CHANGELOG.md)

[日本語](faq.md)

# FAQ

### Why does Windows warn me?

This release is unsigned. [Verify the download](guide.en.md) and its origin. If concerns remain, do not run it. Keep security protections enabled.

### Why won’t RAR or encrypted ZIP open?

Install [7-Zip x64](https://www.7-zip.org/) in the default `%ProgramFiles%\7-Zip` folder and check for 7z.exe and 7z.dll. Standard ZIP and CBZ need no helper. Skip oversized archives of unknown origin when prompted.

### Why is an image missing or an animation still?

Some formats need compatible Windows codecs. PSD support covers a subset of flattened 8-bit RGB or grayscale composites. Try single-page view for animation. Inter-frame AVIF may show only the first frame.

### Why does opening a PDF start another process?

The Windows PDF helper exits after about 15 idle seconds. Limits are 128 MiB and 50,000 pages. Password entry is unavailable.

### Where is the thumbnail strip?

Move the pointer to the bottom edge and check Settings → Thumbnails. Press Tab for the grid.

### How do I change file associations or language?

Register file types during setup, then open Settings → File associations to choose Windows defaults. Change language under Settings → General.

### Do favorites follow moved photos?

When the original is missing, opening the unchanged file at its new location may reconnect it by hash. Star ratings follow exact paths and do not move automatically.

### Where is my history?

Installed copies use `%LOCALAPPDATA%\NagiView`. Portable copies use `NagiViewData` beside the viewer. Switching to private mode does not erase previous history. See [privacy](../PRIVACY.en.md).

For help, include your Windows version, file format and steps to reproduce. Omit private data. [neoaxis.systems@gmail.com](mailto:neoaxis.systems@gmail.com)
