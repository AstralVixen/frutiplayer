using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ManagedBass;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using Xabe.FFmpeg.Downloader;


namespace frutiplayer;

public enum PlaybackMode
{
    RepeatAll,
    RepeatOne,
    Shuffle
}

public class TrackItem
{
    public string FilePath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public override string ToString() => DisplayName;
}

public partial class MainWindow : Window
{
    private int _audioChannel = 0;
    private int _flacPlugin = 0;
    private bool _isPlaying = false;
    private DispatcherTimer _timer;
    private bool _isDraggingSlider = false;
    private List<TrackItem> _playlist = new();
    private readonly HashSet<string> _supportedExtensions = new(StringComparer.OrdinalIgnoreCase){".mp3", ".mp2", ".mp1", ".ogg", ".wav", ".aiff", ".aif"};
    private PlaybackMode _playbackMode = PlaybackMode.RepeatAll;
    private readonly Random _random = new();
    private float _currentVolume = 0.8f;
    private bool _isMuted = false;
    private readonly List<Border> _visualizerBars = new();
    private readonly float[] _fftBuffer = new float[256];
    private string _downloadFolder = "";
    private readonly string _settingsFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FrutiPlayer",
        "download_path.txt");


    public MainWindow()
    {
        InitializeComponent();
        SetupVisualizer();

        if (!Bass.Init(-1, 96000, DeviceInitFlags.Frequency))
        {
            // Fallback to standard init if the audio device rejects 96 kHz
            Bass.Init();
        }

        string flacLib = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "bassflac.dll"
               : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)     ? "libbassflac.dylib"
               : "libbassflac.so";

        // Check root extraction folder first, then fallback to runtimes subfolder 
        string flacPath = Path.Combine(AppContext.BaseDirectory, flacLib);
        if (!File.Exists(flacPath))
        {
            string rid = RuntimeInformation.RuntimeIdentifier; 
            flacPath = Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native", flacLib);
        }

        _flacPlugin = Bass.PluginLoad(flacPath);
        if (_flacPlugin != 0)
        {
            _supportedExtensions.UnionWith(new[] { ".flac", ".oga" });
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || 
            RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            _supportedExtensions.UnionWith(new[] { ".m4a", ".mp4", ".aac", ".alac" });      
        }


        SelectFolderButton.Click += SelectFolderButton_Click;
        ScanAllMusicButton.Click += ScanAllMusicButton_Click;
        DownloadUrlButton.Click += DownloadUrlButton_Click;
        ChooseDownloadFolderMenuItem.Click += ChooseDownloadFolderMenuItem_Click;
        ResetDownloadFolderMenuItem.Click += ResetDownloadFolderMenuItem_Click;
        LoadDownloadFolderSetting();

        PlayPauseButton.Click += PlayPauseButton_Click;
        PrevButton.Click += PrevButton_Click;
        NextButton.Click += NextButton_Click;
        ModeButton.Click += ModeButton_Click;
        MuteButton.Click += MuteButton_Click;
        VolumeSlider.PropertyChanged += VolumeSlider_PropertyChanged;
        PlaylistBox.SelectionChanged += PlaylistBox_SelectionChanged;

        ProgressSlider.AddHandler(PointerPressedEvent, (s, e) => _isDraggingSlider = true, RoutingStrategies.Tunnel);
        ProgressSlider.AddHandler(PointerReleasedEvent, (s, e) =>
        {
            if (_audioChannel != 0)
            {
                long totalBytes = Bass.ChannelGetLength(_audioChannel);
                long newPositionBytes = (long)(ProgressSlider.Value / 100.0 * totalBytes);
                Bass.ChannelSetPosition(_audioChannel, newPositionBytes);
            }
            _isDraggingSlider = false;
        }, RoutingStrategies.Tunnel);

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(35)
        };
        _timer.Tick += Timer_Tick;
        _timer.Start();

        this.Closing += (s, e) =>
        {
            if (_flacPlugin != 0) Bass.PluginFree(_flacPlugin);
            Bass.Free();
        };

        string defaultMusicFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        if (Directory.Exists(defaultMusicFolder))
        {
            LoadAudioFromDirectory(_downloadFolder, recursive: true);
        }
    }

    private void ModeButton_Click(object? sender, RoutedEventArgs e)
    {
        _playbackMode = _playbackMode switch
        {
            PlaybackMode.RepeatAll => PlaybackMode.RepeatOne,
            PlaybackMode.RepeatOne => PlaybackMode.Shuffle,
            _ => PlaybackMode.RepeatAll
        };

        UpdateModeVisuals();
    }

    private void UpdateModeVisuals()
    {
        switch (_playbackMode)
        {
            case PlaybackMode.RepeatAll:
                RepeatIcon.IsVisible = true;
                RepeatOneBadge.IsVisible = false;
                ShuffleIcon.IsVisible = false;
                ToolTip.SetTip(ModeButton, "Mode: Repeat All");
                break;

            case PlaybackMode.RepeatOne:
                RepeatIcon.IsVisible = true;
                RepeatOneBadge.IsVisible = true;
                ShuffleIcon.IsVisible = false;
                ToolTip.SetTip(ModeButton, "Mode: Repeat Current");
                break;

            case PlaybackMode.Shuffle:
                RepeatIcon.IsVisible = false;
                RepeatOneBadge.IsVisible = false;
                ShuffleIcon.IsVisible = true;
                ToolTip.SetTip(ModeButton, "Mode: Shuffle");
                break;
        }
    }

    private void PrevButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_playlist.Count == 0) return;

        if (_audioChannel != 0)
        {
            double currentSec = Bass.ChannelBytes2Seconds(_audioChannel, Bass.ChannelGetPosition(_audioChannel));
            if (currentSec > 3.0)
            {
                Bass.ChannelSetPosition(_audioChannel, 0);
                return;
            }
        }

        if (_playbackMode == PlaybackMode.Shuffle && _playlist.Count > 1)
        {
            PlayRandomTrack();
        }
        else
        {
            int prevIndex = PlaylistBox.SelectedIndex - 1;
            if (prevIndex < 0) prevIndex = _playlist.Count - 1;
            PlaylistBox.SelectedIndex = prevIndex;
        }
    }

    private void NextButton_Click(object? sender, RoutedEventArgs e)
    {
        AdvanceToNextTrack(manualSkip: true);
    }

    private void AdvanceToNextTrack(bool manualSkip)
    {
        if (_playlist.Count == 0) return;

        if (!manualSkip && _playbackMode == PlaybackMode.RepeatOne)
        {
            Bass.ChannelSetPosition(_audioChannel, 0);
            Bass.ChannelPlay(_audioChannel);
            return;
        }

        if (_playbackMode == PlaybackMode.Shuffle && _playlist.Count > 1)
        {
            PlayRandomTrack();
        }
        else
        {
            int nextIndex = PlaylistBox.SelectedIndex + 1;
            if (nextIndex >= _playlist.Count) nextIndex = 0;

            if (nextIndex == PlaylistBox.SelectedIndex)
            {
                Bass.ChannelSetPosition(_audioChannel, 0);
                Bass.ChannelPlay(_audioChannel);
            }
            else
            {
                PlaylistBox.SelectedIndex = nextIndex;
            }
        }
    }

    private void PlayRandomTrack()
    {
        int nextIndex = PlaylistBox.SelectedIndex;
        while (nextIndex == PlaylistBox.SelectedIndex)
        {
            nextIndex = _random.Next(0, _playlist.Count);
        }
        PlaylistBox.SelectedIndex = nextIndex;
    }

    private async void SelectFolderButton_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Music Folder",
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            string? folderPath = folders[0].TryGetLocalPath();
            if (!string.IsNullOrEmpty(folderPath))
            {
                LoadAudioFromDirectory(folderPath, recursive: true);
            }
        }
    }

    private async void ScanAllMusicButton_Click(object? sender, RoutedEventArgs e)
    {
        ScanAllMusicButton.Content = "Scanning...";
        ScanAllMusicButton.IsEnabled = false;

        var foundTracks = await Task.Run(() =>
        {
            var allTracks = new List<TrackItem>();
            string[] mediaFolders = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };

            foreach (string folder in mediaFolders)
            {
                if (Directory.Exists(folder))
                {
                    allTracks.AddRange(ScanFilesSafely(folder));
                }
            }

            return allTracks
                .GroupBy(t => t.FilePath)
                .Select(g => g.First())
                .OrderBy(t => t.DisplayName)
                .ToList();
        });

        _playlist = foundTracks;
        PlaylistBox.ItemsSource = null;
        PlaylistBox.ItemsSource = _playlist;

        ScanAllMusicButton.Content = "All PC Audio";
        ScanAllMusicButton.IsEnabled = true;
    }

    private void LoadAudioFromDirectory(string folderPath, bool recursive)
    {
        var foundTracks = ScanFilesSafely(folderPath, recursive);
        _playlist = foundTracks;
        PlaylistBox.ItemsSource = null;
        PlaylistBox.ItemsSource = _playlist;
    }

    private List<TrackItem> ScanFilesSafely(string rootPath, bool recursive = true)
    {
        var results = new List<TrackItem>();
        var dirsToSearch = new Stack<string>();
        var visitedDirs = new HashSet<string>();
        string[] ignoredFolders = new[] { "node_modules", "SteamLibrary", "steamapps", "bin", "obj", "venv", ".git" };

        dirsToSearch.Push(rootPath);

        while (dirsToSearch.Count > 0)
        {
            string currentDir = dirsToSearch.Pop();
            if (!visitedDirs.Add(currentDir)) continue;

            try
            {
                foreach (string file in Directory.GetFiles(currentDir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (_supportedExtensions.Contains(ext))
                    {
                        results.Add(new TrackItem
                        {
                            FilePath = file,
                            DisplayName = Path.GetFileNameWithoutExtension(file)
                        });
                    }
                }

                if (recursive)
                {
                    foreach (string subDir in Directory.GetDirectories(currentDir))
                    {
                        var dirInfo = new DirectoryInfo(subDir);
                        if (dirInfo.Name.StartsWith(".") ||
                            dirInfo.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                            ignoredFolders.Contains(dirInfo.Name))
                        {
                            continue;
                        }

                        dirsToSearch.Push(subDir);
                    }
                }
            }
            catch { }
        }

        return results.OrderBy(t => t.DisplayName).ToList();
    }

    private void PlaylistBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (PlaylistBox.SelectedItem is TrackItem selectedTrack)
        {
            PlayTrack(selectedTrack.FilePath);
        }
    }

    private void PlayTrack(string filePath)
    {
        if (_audioChannel != 0)
        {
            Bass.StreamFree(_audioChannel);
        }

        _audioChannel = Bass.CreateStream(filePath, 0, 0, BassFlags.Float);

        if (_audioChannel != 0)
        {
            Bass.ChannelPlay(_audioChannel);
            Bass.ChannelSetAttribute(_audioChannel, ChannelAttribute.Volume, _isMuted ? 0f : _currentVolume);
            _isPlaying = true;
            UpdatePlayIcon(true);
            LoadMetadataAndCover(filePath);
        }
    }

    public void OpenAndPlayFile(string filePath)
    {
        if (!File.Exists(filePath)) return;

        string? folder = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(folder))
        {
            LoadAudioFromDirectory(folder, recursive: false);
        }

        var match = _playlist.FirstOrDefault(t => string.Equals(t.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
        if (match != null)
        {
            PlaylistBox.SelectedItem = match;
        }
        else
        {
            PlayTrack(filePath);
        }
    }


    private void LoadMetadataAndCover(string filePath)
    {
        string fileName = Path.GetFileNameWithoutExtension(filePath);
        string extension = Path.GetExtension(filePath).TrimStart('.').ToUpperInvariant();
        long totalBytes = Bass.ChannelGetLength(_audioChannel);
        double totalSeconds = Bass.ChannelBytes2Seconds(_audioChannel, totalBytes);
        TimeSpan totalTime = TimeSpan.FromSeconds(totalSeconds);
        string formattedTotal = $"{(int)totalTime.TotalMinutes}:{totalTime.Seconds:D2}";
        SongTypeText.Text = extension;
        SongDurationText.Text = formattedTotal;
        TimeText.Text = $"0:00 / {formattedTotal}";

        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            SongNameText.Text = string.IsNullOrWhiteSpace(tagFile.Tag.Title) ? fileName : tagFile.Tag.Title;
            SongAlbumText.Text = string.IsNullOrWhiteSpace(tagFile.Tag.Album) ? "Unknown Album" : tagFile.Tag.Album;

            if (tagFile.Tag.Pictures != null && tagFile.Tag.Pictures.Length > 0)
            {
                byte[] imageBytes = tagFile.Tag.Pictures[0].Data.Data;
                using var ms = new MemoryStream(imageBytes);
                CoverImage.Source = new Bitmap(ms);
            }
            else
            {
                CoverImage.Source = null;
            }
        }
        catch
        {
            SongNameText.Text = fileName;
            SongAlbumText.Text = "Unknown Album";
            CoverImage.Source = null;
        }
    }

    private void PlayPauseButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_audioChannel == 0) return;
        if (_isPlaying)
        {
            Bass.ChannelPause(_audioChannel);
            _isPlaying = false;
            UpdatePlayIcon(false);
        }
        else
        {
            Bass.ChannelPlay(_audioChannel);
            _isPlaying = true;
            UpdatePlayIcon(true);
        }
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        UpdateVisualizer();
        if (_audioChannel != 0 && !_isDraggingSlider)
        {
            long currentBytes = Bass.ChannelGetPosition(_audioChannel);
            long totalBytes = Bass.ChannelGetLength(_audioChannel);

            if (totalBytes > 0)
            {
                ProgressSlider.Value = (double)currentBytes / totalBytes * 100.0;
                double currentSeconds = Bass.ChannelBytes2Seconds(_audioChannel, currentBytes);
                double totalSeconds = Bass.ChannelBytes2Seconds(_audioChannel, totalBytes);
                TimeSpan current = TimeSpan.FromSeconds(currentSeconds);
                TimeSpan total = TimeSpan.FromSeconds(totalSeconds);
                TimeText.Text = $"{(int)current.TotalMinutes}:{current.Seconds:D2} / {(int)total.TotalMinutes}:{total.Seconds:D2}";

                if (_isPlaying && Bass.ChannelIsActive(_audioChannel) == PlaybackState.Stopped)
                {
                    AdvanceToNextTrack(manualSkip: false);
                }
            }
        }
    }

    private void UpdatePlayIcon(bool isPlaying)
    {
        if (isPlaying)
        {
            PlayIcon.Data = Geometry.Parse("M 0,0 L 4,0 L 4,14 L 0,14 Z M 8,0 L 12,0 L 12,14 L 8,14 Z");
            PlayIcon.Margin = new Avalonia.Thickness(0);
        }
        else
        {
            PlayIcon.Data = Geometry.Parse("M 0,0 L 14,8.5 L 0,17 Z");
            PlayIcon.Margin = new Avalonia.Thickness(3, 0, 0, 0);
        }
    }
    
    private void VolumeSlider_PropertyChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Slider.ValueProperty && VolumeSlider != null)
        {
            _currentVolume = (float)(VolumeSlider.Value / 100.0);

            if (_currentVolume > 0 && _isMuted)
            { 
                _isMuted = false;
                VolumeWavesIcon.IsVisible = true;
                MuteCrossIcon.IsVisible = false;
            }

            if (_audioChannel != 0)
            {
                Bass.ChannelSetAttribute(_audioChannel, ChannelAttribute.Volume, _isMuted ? 0f : _currentVolume);
            }
        }
    }

    private void MuteButton_Click(object? sender, RoutedEventArgs e)
    {
        _isMuted = !_isMuted;
        VolumeWavesIcon.IsVisible = !_isMuted;
        MuteCrossIcon.IsVisible = _isMuted;

        if (_audioChannel != 0)
        {
            Bass.ChannelSetAttribute(_audioChannel, ChannelAttribute.Volume, _isMuted ? 0f : _currentVolume);
        }
    }

    private void SetupVisualizer()
    {
        var barBrush = new LinearGradientBrush
        {
            StartPoint = new Avalonia.RelativePoint(0, 1, Avalonia.RelativeUnit.Relative),
            EndPoint = new Avalonia.RelativePoint(0, 0, Avalonia.RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#CC00B4FF"), 0.0),
                new GradientStop(Color.Parse("#EE39D353"), 0.6), 
                new GradientStop(Color.Parse("#FFB8FF9E"), 1.0)  
            }
        };

        for (int i = 0; i < 28; i++)
        {
            var bar = new Border
            {
                Background = barBrush,
                CornerRadius = new Avalonia.CornerRadius(2, 2, 0, 0),
                Margin = new Avalonia.Thickness(1.5, 0),
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Bottom,
                Height = 2
            };
            _visualizerBars.Add(bar);
            VisualizerGrid.Children.Add(bar);
        }
    }

    private void UpdateVisualizer()
    {
        if (_audioChannel != 0 && _isPlaying)
        {
            // Grab real-time frequency spectrum data from BASS
            int bytesRead = Bass.ChannelGetData(_audioChannel, _fftBuffer, (int)DataFlags.FFT512);
            if (bytesRead > 0)
            {
                for (int i = 0; i < _visualizerBars.Count; i++)
                {
                    // Focus on lower/mid frequencies
                    int binIndex = 1 + (i * 2);
                    float magnitude = _fftBuffer[binIndex];

                    // Boost higher frequencies slightly so treble bars dance visibly too
                    double boosted = Math.Sqrt(magnitude) * (1.0 + i * 0.04) * 32.0;
                    double targetHeight = Math.Clamp(boosted, 2.0, 22.0);

                    // Smooth decay: snap up quickly on beats, fall gently
                    double currentHeight = _visualizerBars[i].Height;
                    _visualizerBars[i].Height = targetHeight > currentHeight
                        ? targetHeight
                        : Math.Max(2.0, currentHeight - 2.2);
                }
                return;
            }
        }

        // Gently settle bars back down to 2px when paused or stopped
        for (int i = 0; i < _visualizerBars.Count; i++)
        {
            if (_visualizerBars[i].Height > 2.0)
            {
                _visualizerBars[i].Height = Math.Max(2.0, _visualizerBars[i].Height - 2.0);
            }
        }
    }

    private async void DownloadUrlButton_Click(object? sender, RoutedEventArgs e)
    {
        string url = UrlInputBox.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(url)) return;

        DownloadUrlButton.IsEnabled = false;
        UrlInputBox.IsEnabled = false;

        try
        {
            // Auto-download yt-dlp and ffmpeg into a local 'tools' folder if missing
            string toolsDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FrutiPlayer",
                "tools");
            Directory.CreateDirectory(toolsDir);

            bool isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            string ytDlpPath = Path.Combine(toolsDir, isWindows ? "yt-dlp.exe" : "yt-dlp");
            string ffmpegPath = Path.Combine(toolsDir, isWindows ? "ffmpeg.exe" : "ffmpeg");

            if (!File.Exists(ytDlpPath))
            {
                DownloadUrlButton.Content = "⏳";
                SongNameText.Text = "First-time setup: Downloading yt-dlp...";

                string baseUrl = "https://github.com";
                string releasePath = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe"
                   : RuntimeInformation.IsOSPlatform(OSPlatform.OSX)     ? "/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_macos"
                   : "/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_linux";


                string downloadUrl = string.Concat(baseUrl, releasePath);


                using var client = new HttpClient();
                byte[] binaryBytes = await client.GetByteArrayAsync(downloadUrl);
                await File.WriteAllBytesAsync(ytDlpPath, binaryBytes);

                // Make executable on Linux/macOS
                if (!isWindows)
                {
                    File.SetUnixFileMode(ytDlpPath,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                        UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
            }

            if (!File.Exists(ffmpegPath))
            {
                DownloadUrlButton.Content = "⏳";
                SongNameText.Text = "First-time setup: Downloading FFmpeg...";
                await FFmpegDownloader.GetLatestVersion(FFmpegVersion.Official, toolsDir);

                // Make executable on Linux/macOS
                if (!isWindows && File.Exists(ffmpegPath))
                {
                    File.SetUnixFileMode(ffmpegPath,
                        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                        UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
                        UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                }
            }

            // audio as MP3 with embedded cover art into the user's Music folder
            DownloadUrlButton.Content = "⏳";
            SongNameText.Text = "Downloading & converting audio...";

            string musicDir = _downloadFolder;
            Directory.CreateDirectory(musicDir);
            string outputTemplate = Path.Combine(musicDir, "%(title)s.%(ext)s");

            var psi = new ProcessStartInfo
            {
                FileName = ytDlpPath,
                Arguments = $"-x --audio-format mp3 --embed-thumbnail --add-metadata --ffmpeg-location \"{toolsDir}\" -o \"{outputTemplate}\" \"{url}\"",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process != null)
            {
                await process.WaitForExitAsync();

                if (process.ExitCode == 0)
                {
                    UrlInputBox.Text = "";
                    SongNameText.Text = "Download complete!";
                    LoadAudioFromDirectory(musicDir, recursive: true);
                }
                else
                {
                    string error = await process.StandardError.ReadToEndAsync();
                    SongNameText.Text = "Download failed (check URL)";
                    Debug.WriteLine(error);
                }
            }
        }
        catch (Exception ex)
        {
            SongNameText.Text = $"Error: {ex.Message}";
        }
        finally
        {
            DownloadUrlButton.Content = "⬇";
            DownloadUrlButton.IsEnabled = true;
            UrlInputBox.IsEnabled = true;
        }
    }

    private void LoadDownloadFolderSetting()
    {
        string defaultMusic = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        if (string.IsNullOrWhiteSpace(defaultMusic))
        {
            defaultMusic = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Music");
        }

        if (File.Exists(_settingsFilePath))
        {
            string savedPath = File.ReadAllText(_settingsFilePath).Trim();
            if (!string.IsNullOrWhiteSpace(savedPath) && Directory.Exists(savedPath))
            {
                _downloadFolder = savedPath;
                ToolTip.SetTip(DownloadUrlButton, $"Download MP3 to:\n{_downloadFolder}\n(Right-click to change)");
                return;
            }
        }

        _downloadFolder = defaultMusic;
        ToolTip.SetTip(DownloadUrlButton, $"Download MP3 to:\n{_downloadFolder}\n(Right-click to change)");
    }

    private async void ChooseDownloadFolderMenuItem_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Select Download Folder for YouTube Audio",
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            string? selectedPath = folders[0].TryGetLocalPath();
            if (!string.IsNullOrEmpty(selectedPath))
            {
                _downloadFolder = selectedPath;
                Directory.CreateDirectory(Path.GetDirectoryName(_settingsFilePath)!);
                File.WriteAllText(_settingsFilePath, _downloadFolder);
                ToolTip.SetTip(DownloadUrlButton, $"Download MP3 to:\n{_downloadFolder}\n(Right-click to change)");
                SongNameText.Text = $"Download folder set to: {Path.GetFileName(_downloadFolder)}";
            }
        }
    }

    private void ResetDownloadFolderMenuItem_Click(object? sender, RoutedEventArgs e)
    {
        if (File.Exists(_settingsFilePath))
        {
            File.Delete(_settingsFilePath);
        }
        LoadDownloadFolderSetting();
        SongNameText.Text = "Download folder reset to Music";
    }

}   