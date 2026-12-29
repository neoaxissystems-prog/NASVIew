# Testing NASVIew 0.37.0 Open Beta 1
[日本語](beta.md)

This is an unsigned test build. Keep Windows protections enabled. Use a fresh portable folder and copies of non-sensitive files. Run NASVIew.exe with NASVIew.portable beside it. Close other instances first.

1. Open a folder of JPEGs, then the same images in a ZIP. Hold the right arrow, reverse direction, and check that the title and image agree.
2. Toggle spreads with D and reading direction with Ctrl+D. Return to single pages and try continuous scrolling. Check thumbnail navigation.
3. Move between different display scales, enter and leave full screen, and reopen the file. Note the scale and whether you used Remote Desktop.

## Reporting and limits

This report is public. Remove paths, personal images, passwords and account names. Report security concerns privately to neoaxis.systems@gmail.com.

Press F1 → Report a bug / Diagnostics. Review the details before copying. The optional last failure may be from an older build. Forced termination, native crashes, memory exhaustion and PDF worker exits may leave no record. Include the steps, expected result and frequency in [Issues](https://github.com/neoaxissystems-prog/NASVIew/issues/new/choose).

RAR, CBR, 7Z and encrypted ZIP require standard 7-Zip x64. Some formats need Windows codecs. Password-protected PDFs are unsupported. See the [FAQ](faq.en.md).

## Leaving the test

Uninstalling keeps profile data. For an isolated portable test, close the viewer and remove only the test folder after checking for files you want to keep. For a normal install, settings and favorites remain in %LOCALAPPDATA%\NagiView. Clear saved data before uninstalling only if you want to erase these too. Back up the folder first.
