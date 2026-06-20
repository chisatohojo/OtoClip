using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using NAudio.Wave;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using WpfMessageBox = System.Windows.MessageBox;
using WinForms = System.Windows.Forms;

namespace OtoClip;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _stopwatch = new();
    private WasapiLoopbackCapture? _capture;
    private WaveFileWriter? _writer;
    private string? _currentFilePath;
    private bool _isRecording;

    public ObservableCollection<RecordingItem> Recordings { get; } = [];

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;

        SaveFolderTextBox.Text = GetDefaultSaveFolder();
        Directory.CreateDirectory(SaveFolderTextBox.Text);
        LoadExistingRecordings();

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _timer.Tick += (_, _) => ElapsedText.Text = _stopwatch.Elapsed.ToString(@"hh\:mm\:ss");

        UpdateRecordingUi();
        UpdateActionButtons();
    }

    private void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isRecording)
        {
            StopRecording();
            return;
        }

        StartRecording();
    }

    private void ChooseFolderButton_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new WinForms.FolderBrowserDialog
        {
            Description = "録音ファイルの保存先を選択",
            SelectedPath = SaveFolderTextBox.Text,
            UseDescriptionForTitle = true
        };

        if (dialog.ShowDialog() != WinForms.DialogResult.OK)
        {
            return;
        }

        SaveFolderTextBox.Text = dialog.SelectedPath;
        Directory.CreateDirectory(SaveFolderTextBox.Text);
        LoadExistingRecordings();
    }

    private void OpenFileButton_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryListView.SelectedItem is not RecordingItem item)
        {
            return;
        }

        StartShell(item.Path);
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryListView.SelectedItem is RecordingItem item && File.Exists(item.Path))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{item.Path}\"",
                UseShellExecute = true
            });
            return;
        }

        StartShell(SaveFolderTextBox.Text);
    }

    private void HistoryListView_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        UpdateActionButtons();
    }

    private void AudioSourceCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        UpdateActionButtons();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_isRecording)
        {
            StopRecording();
        }

        base.OnClosing(e);
    }

    private void StartRecording()
    {
        if (SystemAudioCheckBox.IsChecked != true)
        {
            WpfMessageBox.Show("システム音声をオンにしてください。", "OtoClip", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var saveFolder = SaveFolderTextBox.Text.Trim();
            Directory.CreateDirectory(saveFolder);

            _currentFilePath = Path.Combine(saveFolder, $"otoclip_{DateTime.Now:yyyyMMdd_HHmmss}.wav");
            _capture = new WasapiLoopbackCapture();
            _writer = new WaveFileWriter(_currentFilePath, _capture.WaveFormat);

            _capture.DataAvailable += Capture_DataAvailable;
            _capture.RecordingStopped += Capture_RecordingStopped;

            _stopwatch.Restart();
            _timer.Start();
            _capture.StartRecording();

            _isRecording = true;
            UpdateRecordingUi();
        }
        catch (Exception ex)
        {
            CleanupRecording();
            WpfMessageBox.Show($"録音を開始できませんでした。\n{ex.Message}", "OtoClip", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void StopRecording()
    {
        RecordButton.IsEnabled = false;
        StatusText.Text = "保存中";

        try
        {
            _capture?.StopRecording();
        }
        catch (Exception ex)
        {
            CleanupRecording();
            _isRecording = false;
            UpdateRecordingUi();
            WpfMessageBox.Show($"録音の停止中にエラーが発生しました。\n{ex.Message}", "OtoClip", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Capture_DataAvailable(object? sender, WaveInEventArgs e)
    {
        _writer?.Write(e.Buffer, 0, e.BytesRecorded);
        _writer?.Flush();
    }

    private void Capture_RecordingStopped(object? sender, StoppedEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            _timer.Stop();
            _stopwatch.Stop();

            var finishedPath = _currentFilePath;
            CleanupRecording();
            _isRecording = false;

            if (e.Exception is not null)
            {
                UpdateRecordingUi();
                WpfMessageBox.Show($"録音中にエラーが発生しました。\n{e.Exception.Message}", "OtoClip", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (!string.IsNullOrWhiteSpace(finishedPath) && File.Exists(finishedPath))
            {
                AddRecordingToHistory(finishedPath, selectItem: true);
            }

            UpdateRecordingUi();
        });
    }

    private void CleanupRecording()
    {
        if (_capture is not null)
        {
            _capture.DataAvailable -= Capture_DataAvailable;
            _capture.RecordingStopped -= Capture_RecordingStopped;
            _capture.Dispose();
            _capture = null;
        }

        _writer?.Dispose();
        _writer = null;
        _currentFilePath = null;
    }

    private void LoadExistingRecordings()
    {
        Recordings.Clear();

        if (!Directory.Exists(SaveFolderTextBox.Text))
        {
            UpdateHistoryCount();
            return;
        }

        foreach (var file in Directory.EnumerateFiles(SaveFolderTextBox.Text, "otoclip_*.wav")
                     .OrderByDescending(File.GetCreationTime))
        {
            AddRecordingToHistory(file, selectItem: false);
        }

        UpdateHistoryCount();
    }

    private void AddRecordingToHistory(string path, bool selectItem)
    {
        var existing = Recordings.FirstOrDefault(item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            Recordings.Remove(existing);
        }

        var item = RecordingItem.FromPath(path);
        Recordings.Insert(0, item);

        if (selectItem)
        {
            HistoryListView.SelectedItem = item;
            HistoryListView.ScrollIntoView(item);
        }

        UpdateHistoryCount();
        UpdateActionButtons();
    }

    private void UpdateRecordingUi()
    {
        RecordButton.IsEnabled = SystemAudioCheckBox.IsChecked == true || _isRecording;
        RecordButtonText.Text = _isRecording ? "録音停止" : "録音開始";
        RecordGlyph.Text = _isRecording ? "■" : "●";
        StatusText.Text = _isRecording ? "録音中" : "待機中";
        StatusText.Foreground = _isRecording ? (MediaBrush)FindResource("DangerBrush") : (MediaBrush)FindResource("TextMutedBrush");
        RecordingLamp.Fill = _isRecording ? (MediaBrush)FindResource("DangerBrush") : new SolidColorBrush(MediaColor.FromRgb(71, 86, 106));
        RecordButton.Background = _isRecording ? (MediaBrush)FindResource("DangerBrush") : (MediaBrush)FindResource("PrimaryBrush");
        RecordButton.BorderBrush = _isRecording ? new SolidColorBrush(MediaColor.FromRgb(255, 156, 169)) : new SolidColorBrush(MediaColor.FromRgb(117, 242, 255));
        SystemAudioCheckBox.IsEnabled = !_isRecording;
        SaveFolderTextBox.IsEnabled = !_isRecording;
        UpdateActionButtons();
    }

    private void UpdateActionButtons()
    {
        if (RecordButton is not null && !_isRecording)
        {
            RecordButton.IsEnabled = SystemAudioCheckBox.IsChecked == true;
        }

        if (OpenFileButton is not null)
        {
            OpenFileButton.IsEnabled = HistoryListView.SelectedItem is RecordingItem item && File.Exists(item.Path);
        }
    }

    private void UpdateHistoryCount()
    {
        HistoryCountText.Text = $"{Recordings.Count} 件";
    }

    private static string GetDefaultSaveFolder()
    {
        var musicFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        return Path.Combine(musicFolder, "OtoClip");
    }

    private static void StartShell(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true
        });
    }
}

public sealed record RecordingItem(string Path, string FileName, DateTime CreatedAt, long SizeBytes)
{
    public string CreatedAtDisplay => CreatedAt.ToString("yyyy/MM/dd HH:mm:ss");

    public string SizeDisplay => SizeBytes switch
    {
        >= 1024L * 1024L * 1024L => $"{SizeBytes / 1024d / 1024d / 1024d:0.00} GB",
        >= 1024L * 1024L => $"{SizeBytes / 1024d / 1024d:0.00} MB",
        >= 1024L => $"{SizeBytes / 1024d:0.0} KB",
        _ => $"{SizeBytes} B"
    };

    public static RecordingItem FromPath(string path)
    {
        var info = new FileInfo(path);
        return new RecordingItem(path, info.Name, info.CreationTime, info.Length);
    }
}
