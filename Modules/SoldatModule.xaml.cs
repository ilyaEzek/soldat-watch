using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using SoldatWatch.Services;

namespace SoldatWatch.Modules;

/// <summary>Монитор Soldat 2: кто играет, звук уведомления, список серверов.</summary>
public partial class SoldatModule : UserControl
{
    private readonly ServerWatchMonitor _monitor;
    private readonly ObservableCollection<SoldatServerVm> _servers = new();
    private bool _initializingToggle;

    public SoldatModule(ServerWatchMonitor monitor)
    {
        InitializeComponent();
        _monitor = monitor;

        ServerList.ItemsSource = _servers;

        // программная установка тумблера не должна триггерить сохранение конфига
        _initializingToggle = true;
        SoundToggle.IsChecked = ConfigStore.Instance.ServerWatchSoundEnabled;
        _initializingToggle = false;
        SoundToggle.Content = L.T("sound_chip");
        UpdateNobodyHint();

        CountersText.Text = L.T("loading");
        NobodyTitle.Text = L.T("nobody_title");
        RefreshButton.ToolTip = L.T("refresh_tooltip");

        _monitor.Updated += OnSnapshotUpdated;
        SettingsEvents.Changed += OnSettingsChanged;
        if (_monitor.Last != null) Render(_monitor.Last);
    }

    public void Dispose()
    {
        _monitor.Updated -= OnSnapshotUpdated;
        SettingsEvents.Changed -= OnSettingsChanged;
    }

    #region Данные и действия

    private void OnSnapshotUpdated(SoldatSnapshot? snapshot)
        => Dispatcher.BeginInvoke(() => Render(snapshot));

    private void Render(SoldatSnapshot? snapshot)
    {
        if (snapshot == null)
        {
            CountersText.Text = L.T("data_error") + (_monitor.LastError ?? "—");
            return;
        }

        var parts = new List<string> { $"{L.T("pubs")}: {snapshot.PubPlayers}" };
        if (snapshot.QueuedPlayers > 0) parts.Add($"{L.T("queued")}: {snapshot.QueuedPlayers}");
        if (snapshot.RankedPlayers > 0) parts.Add($"{L.T("ranked")}: {snapshot.RankedPlayers}");
        CountersText.Text = string.Join("   •   ", parts)
                            + $"   •   {L.T("updated")} {DateTime.Now:HH:mm}";

        _servers.Clear();
        foreach (var server in snapshot.ServersWithPlayers)
            _servers.Add(new SoldatServerVm(server));

        NobodyPanel.Visibility = snapshot.ServersWithPlayers.Count > 0
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    /// <summary>Тумблер звука могли поменять в трее — синхронизируем визуально.</summary>
    private void OnSettingsChanged()
        => Dispatcher.BeginInvoke(() =>
        {
            var enabled = ConfigStore.Instance.ServerWatchSoundEnabled;
            if (SoundToggle.IsChecked != enabled) SoundToggle.IsChecked = enabled;
            UpdateNobodyHint();
        });

    private void SoundToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_initializingToggle) return;
        var enabled = SoundToggle.IsChecked == true;
        if (ConfigStore.Instance.ServerWatchSoundEnabled == enabled) return;
        ConfigStore.Instance.ServerWatchSoundEnabled = enabled;
        ConfigStore.Instance.Save();
        UpdateNobodyHint();
        Log.Write($"soldat: звук при появлении игроков — {(enabled ? "вкл" : "выкл")}");
        SettingsEvents.Notify();
    }

    private void UpdateNobodyHint()
        => NobodyHint.Text = ConfigStore.Instance.ServerWatchSoundEnabled
            ? L.T("sound_on_hint")
            : L.T("sound_off_hint");

    private void Refresh_Click(object sender, RoutedEventArgs e)
        => _ = _monitor.RefreshAsync();

    #endregion
}

/// <summary>Строка списка серверов с игроками.</summary>
public sealed class SoldatServerVm
{
    public string Name { get; }
    public string Meta { get; }
    public string CountText { get; }
    public Brush CountBrush { get; }

    public SoldatServerVm(SoldatServer server)
    {
        Name = server.Name;
        var meta = string.Join(" • ",
            new[] { server.Level, server.Rules, server.Ranked ? L.T("ranked_tag") : null }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
        Meta = meta;
        CountText = $"{server.Players}/{server.MaxPlayers}";
        CountBrush = server.Ranked
            ? new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF))
            : new SolidColorBrush(Color.FromRgb(0xFF, 0xCC, 0x00));
    }
}
