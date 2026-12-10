# Package Images

The `Package.appxmanifest` references the following visual assets. Supply
PNG files at the listed paths before building the MSIX (they cannot be
committed as binaries here):

- `StoreLogo.png` (50x50)
- `Square44x44Logo.png` (44x44, plus 44x44 target + 24x24/white foregrounds)
- `Square150x150Logo.png` (150x150)
- `Wide310x150Logo.png` (310x150)

A self-signed certificate is used for sideloading. To install:

```
Add-AppxPackage -Path .\BSCalendar.Package_1.0.0.0_x64.msix
```

Trust the signing certificate first (dev/test only).
