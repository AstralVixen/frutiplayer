# FrutiPlayer

A **Frutiger Aero-styled** (menubar look not included) cross-platform desktop music player built with **.NET 10, Avalonia, and BASS**, supporting 32-bit float lossless playback up to 96 kHz—plus built-in YouTube music downloading.

![FrutiPlayer Screenshot](Assets/screenshot.png)

- **Frutiger Aero Aesthetic:** Glossy textures, translucent glass panels, and nostalgic mid-2000s UI design powered by Avalonia.
- **High-Resolution Audio Engine:** Powered by the BASS audio library with 32-bit float lossless processing and sample rates up to 96 kHz.
- **Built-in YouTube Downloader:** Download and play music directly from YouTube (right-click the ⬇ button to choose a custom save folder).
- **True Cross-Platform:** Self-contained native builds available for Windows, macOS (Apple Silicon & Intel), and Linux.

# Installation

All release builds are self-contained and require no external dependencies (yt-dlp and FFmpeg are fetched automatically by the app when downloading from YouTube). Download the latest release for your operating system from the [Release](https://github.com/AstralVixen/frutiplayer/releases/) page.

### Windows

1. Download `FrutiPlayer.exe`
2. Double-click to run—no installation required. (If Windows SmartScreen appears, click **More info -> Run anyway**.)

### macOS

1. Download `FrutiPlayer-osx-arm64.zip` (Apple Silicon) or `FrutiPlayer-osx-x64.zip` (Intel).
2. Double-click the archive to extract `FrutiPlayer.app` and drag it to your **Applications** folder.
3. **First launch:** Because the app is not notarized with an Apple Developer ID, open **Terminal** inside the folder where `FrutiPlayer.app` is located (e.g., `cd /Applications`) and run:
    ```bash
    xattr -cr FrutiPlayer.app
    ```

### Linux

**Option 1: AppImage (Recommended)**

1. Download `FrutiPlayer-x86_64.AppImage`.
2. Make it executable (`chmod +x FrutiPlayer-x86_64.AppImage` or via file properties -> Permissions) and double-click to run.

**Option 2: Portable Archive (`.tar.gz`)**

1. Download the `.tar.gz` archive
2. Extract the archive (`tar -xzf FrutiPlayer-linux-x64.tar.gz` or via your file manager).
3. Double-click `FrutiPlayer (or run ./FrutiPlayer)` to launch.

# Building from source

## Development Dependencies

If you want to compile the project yourself these are the dependencies:

- **.NET 10 SDK**
- **Native Un4seen BASS libraries** (already uploaded to this git)
- **NuGet packages (restored automatically via dotnet restore):**
    - Avalonia
    - ManagedBass
    - Xabe.FFmpeg & Xabe.FFmpeg.Downloader
    - TagLibSharp

- **Local .NET tools** (restored automatically via dotnet tool restore):
    - DotnetPackaging.Tool (dotnetpackager, used only when building the Linux AppImage)

## Run Locally

```bash
git clone https://github.com/AstralVixen/frutiplayer
cd frutiplayer
dotnet run
```

## Package for macOS

```bash
chmod +x package-mac.sh
./package-mac.sh
```

## Package for Linux (AppImage)

```bash
chmod +x package-appimage.sh
./package-appimage.sh
```

# Credits & Acknowledgments

- Avalonia UI: Cross-platform .NET UI framework powering the interface.
- Un4seen BASS: High-precision audio library handling 32-bit float playback up to 96 kHz.
- ManagedBass: .NET wrapper for the BASS audio engine.
- yt-dlp: Powering the built-in YouTube downloader.
- FFmpeg & Xabe.FFmpeg: Audio conversion, metadata tagging, and album cover embedding.
- TagLibSharp: Reading track metadata and embedded album artwork.
- DotnetPackaging: .NET packaging tool used to generate the Linux AppImage.

# License

Distributed under the MIT License. See [LICENSE](https://github.com/AstralVixen/frutiplayer/blob/main/LICENSE) for more information. (Note: Un4seen BASS is free for non-commercial use; see their site for commercial licensing details.)
