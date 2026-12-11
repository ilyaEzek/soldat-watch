using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace SoldatWatch.Services;

public sealed record SoldatServer(string Name, int Players, int MaxPlayers, string Level, string Rules, bool Ranked);

public sealed record SoldatSnapshot(
    int PubPlayers,
    int RankedPlayers,
    int QueuedPlayers,
    IReadOnlyList<SoldatServer> ServersWithPlayers);

/// <summary>Загрузка и разбор данных Soldat 2 (та же логика подсчёта, что на na2.gather.soldat.pl).</summary>
public sealed class ServerWatchService
{
    private const string PublicServersUrl = "http://na2.gather.soldat.pl/s2-players/data/get-public-servers.php";
    private const string RankedQueuesUrl = "http://na2.gather.soldat.pl/s2-players/data/get-ranked-queues.php";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public async Task<SoldatSnapshot> FetchAsync(CancellationToken ct = default)
    {
        try
        {
            return await FetchCoreAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // сервер na2.gather.soldat.pl иногда отвечает дольше 30 с —
            // одна повторная попытка; вторая неудача уходит вызывающему
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
            return await FetchCoreAsync(ct);
        }
    }

    private async Task<SoldatSnapshot> FetchCoreAsync(CancellationToken ct)
    {
        var servers = await FetchServersAsync(ct);
        var queued = await FetchQueuedAsync(ct);

        var pub = servers.Where(s => s.Players > 0 && !s.Ranked).Sum(s => s.Players);
        var ranked = servers.Where(s => s.Players > 0 && s.Ranked).Sum(s => s.Players);
        var withPlayers = servers
            .Where(s => s.Players > 0)
            .OrderByDescending(s => !s.Ranked)
            .ThenByDescending(s => s.Players)
            .ToList();

        return new SoldatSnapshot(pub, ranked, queued, withPlayers);
    }

    private async Task<List<SoldatServer>> FetchServersAsync(CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(await _http.GetStringAsync(PublicServersUrl, ct));
        var list = new List<SoldatServer>();
        foreach (var s in doc.RootElement.EnumerateArray())
        {
            var name = s.TryGetProperty("Name", out var nameEl) ? nameEl.GetString() ?? "" : "";
            var players = s.TryGetProperty("Players", out var playersEl) && playersEl.ValueKind == JsonValueKind.Number
                ? playersEl.GetInt32() : 0;
            var max = s.TryGetProperty("MaxPlayers", out var maxEl) && maxEl.ValueKind == JsonValueKind.Number
                ? maxEl.GetInt32() : 0;
            var level = s.TryGetProperty("Level", out var levelEl) ? levelEl.GetString() ?? "" : "";
            var rules = s.TryGetProperty("Rules", out var rulesEl) ? rulesEl.GetString() ?? "" : "";

            // ranked-серверы определяются по шаблону имени (как на gather-странице)
            var isRanked = name.StartsWith("gs-", StringComparison.OrdinalIgnoreCase)
                           || name.StartsWith("Official Ranked", StringComparison.OrdinalIgnoreCase);

            list.Add(new SoldatServer(name, players, max, level, rules, isRanked));
        }
        return list;
    }

    private async Task<int> FetchQueuedAsync(CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(await _http.GetStringAsync(RankedQueuesUrl, ct));
        var total = 0;
        foreach (var queue in doc.RootElement.EnumerateArray())
        {
            if (queue.TryGetProperty("players", out var players) && players.ValueKind == JsonValueKind.Array)
                total += players.GetArrayLength();
            else if (queue.TryGetProperty("playerCount", out var count) && count.ValueKind == JsonValueKind.Number)
                total += count.GetInt32();
        }
        return total;
    }
}

/// <summary>
/// Постоянный опрос серверов Soldat 2 (работает даже при скрытом окне),
/// уведомляет о появлении новых игроков.
/// </summary>
public sealed class ServerWatchMonitor
{
    private readonly ServerWatchService _service = new();
    private readonly DispatcherTimer _timer;

    /// <summary>Снапшот обновлён (в т.ч. с ошибкой — см. LastError).</summary>
    public event Action<SoldatSnapshot?>? Updated;

    /// <summary>Число игроков в пабах выросло (кто-то появился).</summary>
    public event Action<SoldatSnapshot, int>? PlayersIncreased;

    public SoldatSnapshot? Last { get; private set; }
    public string? LastError { get; private set; }

    private bool _refreshInFlight; // опрос медленнее интервала — новый не запускаем поверх

    public ServerWatchMonitor(double intervalSeconds = 20)
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(intervalSeconds) };
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
        _ = RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_refreshInFlight) return;
        _refreshInFlight = true;
        try
        {
            var snapshot = await _service.FetchAsync();
            LastError = null;
            var previous = Last?.PubPlayers ?? -1;
            Last = snapshot;
            Updated?.Invoke(snapshot);
            if (previous >= 0 && snapshot.PubPlayers > previous)
                PlayersIncreased?.Invoke(snapshot, snapshot.PubPlayers - previous);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Log.Write("soldat: ошибка опроса: " + ex.Message);
            Updated?.Invoke(Last);
        }
        finally
        {
            _refreshInFlight = false;
        }
    }
}
