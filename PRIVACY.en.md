# NASVIew privacy policy

© 2026 Neo Axis Systems

The product name is now NASVIew. Upgrades reuse the existing installation directory. Settings, history and Favorites remain in %LOCALAPPDATA%\NagiView for compatibility. Portable mode still recognizes NagiViewData and the earlier NagiView.portable marker.

Applies to NASVIew 0.37.0 Open Beta 1 for Windows.

## Images and network activity

NASVIew processes images and ZIP files on your PC. It has no reporting feature that sends images, file names, browsing history, usage statistics or crash reports to the developer. It contains no ads, account registration, automatic updates or update checks. Local viewing works offline.

Windows and other services may communicate when you use network shares, cloud folders, synchronized clipboards or Windows security features. NASVIew uses codecs installed on your PC. Windows manages its own file dialogs, File Explorer history and default app settings.

## Local data

The installed and standard standalone editions share the following data under %LOCALAPPDATA%\NagiView for your Windows account.

| Files | Purpose |
| --- | --- |
| settings.txt, settings.txt.bak, order.txt, window.txt | Language, preferences, sort order, window size and position |
| recent.txt | Paths of up to 30 recently opened images, folders and ZIP files |
| positions | Last item in each folder or archive and, where applicable, image dimensions, zoom and relative center |
| groups.txt | Group names and member image paths |
| favorites.txt | File paths, names inside ZIPs, byte counts and SHA-256 hashes for Favorites |

NASVIew may read image contents to reconnect a favorite after a move. Local records are not encrypted by NASVIew. Image and thumbnail caches are held in memory. File and clipboard commands change the files or clipboard you select.

## Managing saved data

Settings → General lets you stop recording recent items, resume positions or window placement. Turning off recording does not remove previous data.
Use Open → Recent items → Clear history to remove the recent list only.
For a full reset, close other instances and choose Settings → Privacy → Clear saved data. After confirmation, NASVIew removes its settings, history, positions, favorites and recognized app data, then exits. This leaves original images and ZIP files intact.
Uninstalling retains your local data. Clear it before uninstalling if you wish to remove it. This is ordinary file deletion and does not erase backups or guarantee secure erasure.

## Private mode

Press Ctrl+Shift+P or use Settings → Privacy. Switching closes the current image. The app starts in standard mode unless you use NASVIew.exe --private.

Private mode pauses recording recent items, reading positions and window placement. It also disables recent item display, Favorites and automatic matching. Existing records remain. It does not prevent settings you explicitly save, file operations, clipboard changes or records made by Windows or other applications.

## Portable storage and integration

Portable mode uses NagiViewData next to the EXE instead of the standard profile. Clearing saved data includes groups in the current profile only. User-exported .nagi files and other profiles remain. Exports include settings and key bindings but exclude history, image paths, groups and favorites. Folder monitoring detects changes in the location being viewed. Window reuse passes the requested path between local processes for the same Windows user. Ctrl+drag shares image data or file paths with the chosen destination app.

## Setup records

The installed edition stores the viewer and a maintenance copy of setup under %LOCALAPPDATA%\Programs\NASVIew. The current user's registry records the install location, version, selected options, executable SHA-256 hashes and uninstall command. Shortcuts, file type candidates and Explorer entries are optional. Setup does not set default apps.

Running maintenance from Windows can leave a copy of setup in your temporary directory. It contains no viewed images or browsing history. Clearing saved data and uninstalling the application are separate actions.

Resetting preferences does not erase saved data. The general reset restores recording of recent items. Choose Settings → Privacy to clear saved data separately.


## Contact by email

Email to neoaxis.systems@gmail.com is sent through your email service, outside the viewer. Send only what is needed to describe the issue. Omit private images and full paths. The distribution page itself contains no analytics or external scripts. Hosting providers may keep access logs when a site is published.


Library pins are stored in shelf.txt. Passwords are kept out of settings and command-line arguments. An independently installed 7-Zip is launched on demand. Favorites exports include paths and are not removed by Clear saved data.


Ratings and image paths are stored locally in ratings.txt. Private ratings and tabs are session-only. Batch outputs are saved in the selected folder and remain after clearing app data.


0.35 saves periodic local checkpoints for folder and archive positions while position memory is enabled. This is disabled in private mode.


0.36 computes similarity and duplicate groups in memory and does not save a search index. History and shelf previews are read on demand. PDF bytes are transferred locally over anonymous pipes to the viewer’s PDF reader. The existing history and position preferences also apply to PDF files.

## Local diagnostics in 0.37

On an unhandled managed exception that terminates the viewer, NASVIew attempts to replace last-failure.txt in the profile folder with the app version and HRESULT. No stack trace, file path or exception message is stored. Private mode skips this record and hides earlier failures. Clear saved data removes the file. F1 shows the app version, Windows build, architecture, language and installation mode. Copying puts the displayed text on the system clipboard. Opening GitHub launches the browser without attaching diagnostics.
