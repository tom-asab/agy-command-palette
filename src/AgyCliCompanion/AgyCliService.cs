using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AgyCliCompanion;

internal sealed record AgyModelOption(string Id, string Label, string ShortLabel);

internal sealed record AgyModelsCache(List<AgyModelOption> Items, DateTime FetchedAt);

internal sealed record AgyAskResult(
    bool Success,
    string Response,
    string? ConversationId,
    double DurationSeconds,
    int TotalTokens,
    string? Error);

internal sealed record AgyConversation(
    string Id,
    string Size,
    DateTime Modified,
    string ModifiedText,
    string Status,
    string Title);

internal sealed record AgyConversationsSummary(
    int TotalCount,
    string TotalSize,
    List<AgyConversation> Items,
    string? Error,
    DateTime FetchedAt);

internal sealed record AgyUsageBucket(
    string GroupShort,
    string WindowLabel,
    int Percent,
    double Fraction,
    string Bar,
    string ResetSummary,
    string ModelsHint);

internal sealed record AgyUsageResult(
    bool Success,
    List<AgyUsageBucket> Buckets,
    string PlainSummary,
    string CompactSubtitle,
    string? Error,
    DateTime FetchedAt);

internal sealed record UserPreferences(string? SelectedModelId, string? SelectedModelLabel);

internal static partial class AgyCliService
{
    private static readonly SemaphoreSlim UsageLock = new(1, 1);
    private static readonly SemaphoreSlim ConvLock = new(1, 1);
    private static readonly SemaphoreSlim ModelsLock = new(1, 1);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    private static readonly string CacheDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AgyCliCompanion");

    private static readonly string UsageCachePath = Path.Combine(CacheDir, "usage.json");
    private static readonly string ConversationsCachePath = Path.Combine(CacheDir, "conversations.json");
    private static readonly string ModelsCachePath = Path.Combine(CacheDir, "models.json");
    private static readonly string PrefsPath = Path.Combine(CacheDir, "prefs.json");

    private static readonly object EphemeralLock = new();
    private static readonly HashSet<string> PendingEphemeralIds = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> KeptIds = new(StringComparer.OrdinalIgnoreCase);

    private static AgyUsageResult? _cachedUsage;
    private static AgyConversationsSummary? _cachedConversations;
    private static AgyModelsCache? _cachedModels;
    private static bool _diskCacheLoaded;

    private static string? _selectedModelId;
    private static string? _selectedModelLabel;

    public static event Action<AgyUsageResult>? UsageUpdated;
    public static event Action? ModelChanged;

    private static readonly AgyModelOption[] FallbackModels =
    [
        new("gemini-helium-low", "Gemini Helium (Low)", "Helium Low"),
        new("gemini-helium-medium", "Gemini Helium (Medium)", "Helium Med"),
        new("gemini-helium-high", "Gemini Helium (High)", "Helium High"),
        new("gemini-4-neon-medium", "Gemini Neon (Medium)", "Neon Med"),
        new("gemini-4-neon-high", "Gemini Neon (High)", "Neon High"),
        new("gemini-4-carbon-high", "Gemini Carbon (High)", "Carbon High"),
    ];

    public static string? SelectedModelId
    {
        get
        {
            EnsureDiskCacheLoaded();
            return _selectedModelId;
        }
    }

    public static string DefaultAgyModelName
    {
        get
        {
            try
            {
                var settingsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".gemini", "antigravity-cli", "settings.json");
                if (File.Exists(settingsPath))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
                    if (doc.RootElement.TryGetProperty("model", out var mEl))
                    {
                        var m = mEl.GetString();
                        if (!string.IsNullOrWhiteSpace(m))
                        {
                            return m;
                        }
                    }
                }
            }
            catch
            {
            }

            return "CLI Default";
        }
    }

    public static string ActiveModelDisplay
    {
        get
        {
            EnsureDiskCacheLoaded();
            return string.IsNullOrWhiteSpace(_selectedModelId)
                ? DefaultAgyModelName
                : (_selectedModelLabel ?? _selectedModelId);
        }
    }

    public static string ActiveModelShortTag => MakeShortLabel(ActiveModelDisplay);

    public static void SetSelectedModel(string? modelId, string? modelLabel)
    {
        EnsureDiskCacheLoaded();
        _selectedModelId = string.IsNullOrWhiteSpace(modelId) ? null : modelId;
        _selectedModelLabel = string.IsNullOrWhiteSpace(modelLabel) ? null : modelLabel;
        SaveCache(PrefsPath, new UserPreferences(_selectedModelId, _selectedModelLabel));
        ModelChanged?.Invoke();
    }

    public static AgyUsageResult? CachedUsage
    {
        get
        {
            EnsureDiskCacheLoaded();
            return _cachedUsage;
        }
    }

    public static AgyConversationsSummary? CachedConversations
    {
        get
        {
            EnsureDiskCacheLoaded();
            return _cachedConversations;
        }
    }

    public static IReadOnlyList<AgyModelOption> CachedOrFallbackModels
    {
        get
        {
            EnsureDiskCacheLoaded();
            return _cachedModels is { Items.Count: > 0 } ? _cachedModels.Items : FallbackModels;
        }
    }

    public static bool IsModelsCacheStale
    {
        get
        {
            EnsureDiskCacheLoaded();
            return _cachedModels is null || _cachedModels.Items.Count == 0 || (DateTime.Now - _cachedModels.FetchedAt).TotalHours >= 24;
        }
    }

    public static string? FindAgyExecutable()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var defaultCandidate = Path.Combine(localAppData, "agy", "bin", "agy.exe");
        if (File.Exists(defaultCandidate))
        {
            return defaultCandidate;
        }

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var candidate = Path.Combine(dir, "agy.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
            }
        }

        return null;
    }

    public static bool IsAgyAvailable() => FindAgyExecutable() is not null;

    public static string ResolveAgyPath() => FindAgyExecutable() ?? "agy.exe";

    public static void RegisterEphemeralConversation(string? conversationId)
    {
        if (string.IsNullOrWhiteSpace(conversationId))
        {
            return;
        }

        lock (EphemeralLock)
        {
            if (!KeptIds.Contains(conversationId))
            {
                PendingEphemeralIds.Add(conversationId);
            }
        }
    }

    public static void MarkConversationKept(string? conversationId)
    {
        if (string.IsNullOrWhiteSpace(conversationId))
        {
            return;
        }

        lock (EphemeralLock)
        {
            PendingEphemeralIds.Remove(conversationId);
            KeptIds.Add(conversationId);
        }
    }

    public static void CleanupPendingEphemeralInBackground(string? excludeConversationId = null)
    {
        List<string> toDelete;
        lock (EphemeralLock)
        {
            toDelete = PendingEphemeralIds
                .Where(id => string.IsNullOrWhiteSpace(excludeConversationId) || !string.Equals(id, excludeConversationId, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var id in toDelete)
            {
                PendingEphemeralIds.Remove(id);
            }
        }

        if (toDelete.Count == 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            foreach (var id in toDelete)
            {
                await DeleteConversationAsync(id).ConfigureAwait(false);
            }
        });
    }

    public static async Task DeleteConversationAsync(string? conversationId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(conversationId) || !IsAgyAvailable())
        {
            return;
        }

        lock (EphemeralLock)
        {
            PendingEphemeralIds.Remove(conversationId);
            KeptIds.Remove(conversationId);
        }

        try
        {
            await RunProcessAsync(["conversations", "clean", "-y", conversationId], ct).ConfigureAwait(false);
            _cachedConversations = null;
            if (File.Exists(ConversationsCachePath))
            {
                File.Delete(ConversationsCachePath);
            }
        }
        catch
        {
        }
    }

    public static async Task<IReadOnlyList<AgyModelOption>> GetAvailableModelsAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        EnsureDiskCacheLoaded();
        if (!forceRefresh && !IsModelsCacheStale && _cachedModels is { Items.Count: > 0 })
        {
            return _cachedModels.Items;
        }

        if (!IsAgyAvailable())
        {
            return CachedOrFallbackModels;
        }

        await ModelsLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!forceRefresh && !IsModelsCacheStale && _cachedModels is { Items.Count: > 0 })
            {
                return _cachedModels.Items;
            }

            var (exitCode, stdout, _) = await RunProcessAsync(["models"], ct).ConfigureAwait(false);
            if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
            {
                return CachedOrFallbackModels;
            }

            var parsed = new List<AgyModelOption>();
            using var reader = new StringReader(stdout);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed) || !trimmed.Contains('\t'))
                {
                    continue;
                }

                var parts = trimmed.Split('\t', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2 && !string.IsNullOrWhiteSpace(parts[0]) && !string.IsNullOrWhiteSpace(parts[1]))
                {
                    parsed.Add(new AgyModelOption(parts[0], parts[1], MakeShortLabel(parts[1])));
                }
            }

            if (parsed.Count > 0)
            {
                _cachedModels = new AgyModelsCache(parsed, DateTime.Now);
                SaveCache(ModelsCachePath, _cachedModels);
                return parsed;
            }

            return CachedOrFallbackModels;
        }
        catch
        {
            return CachedOrFallbackModels;
        }
        finally
        {
            ModelsLock.Release();
        }
    }

    public static void RefreshUsageIfStaleInBackground(TimeSpan maxAge)
    {
        EnsureDiskCacheLoaded();
        if (!IsAgyAvailable())
        {
            return;
        }

        if (_cachedUsage is { Success: true } cached && (DateTime.Now - cached.FetchedAt) < maxAge)
        {
            return;
        }

        if (UsageLock.CurrentCount == 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await GetUsageAsync(forceRefresh: true).ConfigureAwait(false);
            }
            catch
            {
            }
        });
    }

    public static bool LaunchInTerminal(string agyArguments, string tabTitle = "AGY")
    {
        var agyPath = ResolveAgyPath();
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var safeTitle = tabTitle.Replace("\"", "'");

        try
        {
            var wtArgs = string.IsNullOrWhiteSpace(agyArguments)
                ? $"new-tab --title \"{safeTitle}\" -d \"{userProfile}\" \"{agyPath}\""
                : $"new-tab --title \"{safeTitle}\" -d \"{userProfile}\" \"{agyPath}\" {agyArguments}";

            Process.Start(new ProcessStartInfo
            {
                FileName = "wt.exe",
                Arguments = wtArgs,
                UseShellExecute = true,
                WorkingDirectory = userProfile,
            });
            return true;
        }
        catch
        {
            try
            {
                var cmdArgs = string.IsNullOrWhiteSpace(agyArguments)
                    ? $"/k \"\"{agyPath}\"\""
                    : $"/k \"\"{agyPath}\" {agyArguments}\"";

                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = cmdArgs,
                    UseShellExecute = true,
                    WorkingDirectory = userProfile,
                });
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool LaunchInteractivePromptInTerminal(string prompt, string? model = null)
    {
        var escapedPrompt = prompt.Replace("\"", "\\\"");
        var args = string.IsNullOrWhiteSpace(model) || model == "default"
            ? $"-i \"{escapedPrompt}\""
            : $"--model {model} -i \"{escapedPrompt}\"";
        return LaunchInTerminal(args, "AGY Chat");
    }

    public static async Task<AgyAskResult> AskAsync(
        string prompt,
        string? model = null,
        string? conversationId = null,
        bool continueLast = false,
        CancellationToken ct = default)
    {
        if (!IsAgyAvailable())
        {
            return new AgyAskResult(false, string.Empty, conversationId, 0, 0,
                "agy.exe was not found. Install the official Antigravity CLI first and ensure it is on your PATH.");
        }

        var args = new List<string>
        {
            "-p", prompt,
            "--output-format", "json",
        };

        if (!string.IsNullOrWhiteSpace(model) && model != "default")
        {
            args.Add("--model");
            args.Add(model);
        }

        if (!string.IsNullOrWhiteSpace(conversationId))
        {
            args.Add("--conversation");
            args.Add(conversationId);
        }
        else if (continueLast)
        {
            args.Add("-c");
        }

        var (exitCode, stdout, stderr) = await RunProcessAsync(args, ct).ConfigureAwait(false);
        var jsonLine = ExtractJsonPayload(stdout);

        if (jsonLine is not null)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonLine);
                var root = doc.RootElement;
                var status = root.TryGetProperty("status", out var sEl) ? sEl.GetString() : null;
                var convId = root.TryGetProperty("conversation_id", out var cEl) ? cEl.GetString() : conversationId;
                var response = root.TryGetProperty("response", out var rEl) ? rEl.GetString() ?? string.Empty : string.Empty;
                var duration = root.TryGetProperty("duration_seconds", out var dEl) && dEl.TryGetDouble(out var dVal) ? dVal : 0;
                var tokens = 0;
                if (root.TryGetProperty("usage", out var uEl) && uEl.TryGetProperty("total_tokens", out var tEl) && tEl.TryGetInt32(out var tVal))
                {
                    tokens = tVal;
                }

                if (string.Equals(status, "SUCCESS", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace(response))
                {
                    return new AgyAskResult(true, response.Trim(), convId, duration, tokens, null);
                }

                var errMsg = root.TryGetProperty("error", out var eEl) ? eEl.GetString() : stderr;
                return new AgyAskResult(false, string.Empty, convId, duration, tokens, errMsg ?? $"Status: {status}");
            }
            catch (Exception ex)
            {
                return new AgyAskResult(false, stdout.Trim(), conversationId, 0, 0, $"Failed to parse CLI response: {ex.Message}");
            }
        }

        if (exitCode == 0 && !string.IsNullOrWhiteSpace(stdout))
        {
            return new AgyAskResult(true, stdout.Trim(), conversationId, 0, 0, null);
        }

        var combinedErr = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
        return new AgyAskResult(false, string.Empty, conversationId, 0, 0,
            string.IsNullOrWhiteSpace(combinedErr) ? $"agy exited with code {exitCode}." : combinedErr.Trim());
    }

    public static async Task<AgyConversationsSummary> ListConversationsAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        EnsureDiskCacheLoaded();
        if (!IsAgyAvailable())
        {
            return new AgyConversationsSummary(0, "0 B", [], "agy.exe was not found on this machine.", DateTime.Now);
        }

        if (!forceRefresh && _cachedConversations is { Error: null } cached && (DateTime.Now - cached.FetchedAt).TotalMinutes < 2)
        {
            return cached;
        }

        await ConvLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!forceRefresh && _cachedConversations is { Error: null } cached2 && (DateTime.Now - cached2.FetchedAt).TotalMinutes < 2)
            {
                return cached2;
            }

            var (exitCode, stdout, stderr) = await RunProcessAsync(["conversations", "list", "--limit", "0"], ct).ConfigureAwait(false);
            if (exitCode != 0 && string.IsNullOrWhiteSpace(stdout))
            {
                return new AgyConversationsSummary(0, "0 B", [], string.IsNullOrWhiteSpace(stderr) ? $"Exit code {exitCode}" : stderr.Trim(), DateTime.Now);
            }

            var items = new List<AgyConversation>();
            var totalCount = 0;
            var totalSize = string.Empty;

            using var reader = new StringReader(stdout);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    continue;
                }

                var headerMatch = ConversationHeaderRegex().Match(trimmed);
                if (headerMatch.Success)
                {
                    _ = int.TryParse(headerMatch.Groups[1].Value, out totalCount);
                    totalSize = headerMatch.Groups[2].Value.Trim();
                    continue;
                }

                var rowMatch = ConversationRowRegex().Match(trimmed);
                if (!rowMatch.Success)
                {
                    continue;
                }

                var id = rowMatch.Groups[1].Value;
                var size = rowMatch.Groups[2].Value.Trim();
                var modStr = rowMatch.Groups[3].Value.Trim();
                var status = rowMatch.Groups[4].Value.Trim();
                var title = rowMatch.Groups[5].Value.Trim();
                if (string.IsNullOrEmpty(title))
                {
                    title = "(untitled)";
                }

                _ = DateTime.TryParseExact(
                    modStr,
                    "yyyy-MM-dd HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeLocal,
                    out var modified);

                items.Add(new AgyConversation(id, size, modified, modStr, status, title));
            }

            items.Sort((a, b) => b.Modified.CompareTo(a.Modified));
            if (totalCount == 0)
            {
                totalCount = items.Count;
            }

            var summary = new AgyConversationsSummary(totalCount, totalSize, items, null, DateTime.Now);
            _cachedConversations = summary;
            SaveCache(ConversationsCachePath, summary);
            return summary;
        }
        finally
        {
            ConvLock.Release();
        }
    }

    public static async Task<AgyUsageResult> GetUsageAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        EnsureDiskCacheLoaded();
        if (!IsAgyAvailable())
        {
            return new AgyUsageResult(false, [], string.Empty, "Install agy CLI to check quota", "agy.exe was not found on this machine.", DateTime.Now);
        }

        if (!forceRefresh && _cachedUsage is { Success: true } cached && (DateTime.Now - cached.FetchedAt).TotalMinutes < 5)
        {
            return cached;
        }

        await UsageLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!forceRefresh && _cachedUsage is { Success: true } cached2 && (DateTime.Now - cached2.FetchedAt).TotalMinutes < 5)
            {
                return cached2;
            }

            var (_, stdout, stderr) = await RunProcessAsync(["usage", "--json"], ct).ConfigureAwait(false);
            var jsonLine = ExtractJsonPayload(stdout);

            if (jsonLine is null)
            {
                var err = string.IsNullOrWhiteSpace(stderr) ? stdout : stderr;
                return new AgyUsageResult(false, [], err.Trim(), "Check 5-hour and weekly quota", err.Trim(), DateTime.Now);
            }

            try
            {
                using var doc = JsonDocument.Parse(jsonLine);
                var root = doc.RootElement;
                var plain = root.TryGetProperty("response", out var respEl) ? respEl.GetString() ?? string.Empty : string.Empty;
                var buckets = new List<AgyUsageBucket>();

                if (root.TryGetProperty("command", out var cmdEl) &&
                    cmdEl.TryGetProperty("data", out var dataEl) &&
                    dataEl.TryGetProperty("groups", out var groupsEl) &&
                    groupsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var group in groupsEl.EnumerateArray())
                    {
                        var rawGroupName = group.TryGetProperty("name", out var gn) ? gn.GetString() ?? "Group" : "Group";
                        var groupShort = rawGroupName.Contains("Gemini", StringComparison.OrdinalIgnoreCase)
                            ? "Gemini"
                            : rawGroupName.Contains("Claude", StringComparison.OrdinalIgnoreCase)
                                ? "Claude/GPT"
                                : rawGroupName;

                        var groupDesc = group.TryGetProperty("description", out var gd) ? gd.GetString() ?? string.Empty : string.Empty;
                        var modelsHint = groupDesc.Replace("Models within this group:", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();

                        if (group.TryGetProperty("buckets", out var bucketsEl) && bucketsEl.ValueKind == JsonValueKind.Array)
                        {
                            var groupBuckets = new List<(int Order, AgyUsageBucket Bucket)>();

                            foreach (var bucket in bucketsEl.EnumerateArray())
                            {
                                var window = bucket.TryGetProperty("window", out var wEl) ? wEl.GetString() ?? string.Empty : string.Empty;
                                var rawName = bucket.TryGetProperty("name", out var bn) ? bn.GetString() ?? "Limit" : "Limit";
                                var is5h = window.Equals("5h", StringComparison.OrdinalIgnoreCase) || rawName.Contains("Five Hour", StringComparison.OrdinalIgnoreCase);
                                var isWeekly = window.Equals("weekly", StringComparison.OrdinalIgnoreCase) || rawName.Contains("Weekly", StringComparison.OrdinalIgnoreCase);
                                var windowLabel = is5h ? "5-hour" : isWeekly ? "Weekly" : rawName;

                                var frac = bucket.TryGetProperty("remaining_fraction", out var rf) && rf.TryGetDouble(out var fVal)
                                    ? Math.Clamp(fVal, 0, 1)
                                    : 0;
                                var pct = (int)Math.Round(frac * 100);
                                var bar = BuildProgressBar(frac);

                                var resetStr = pct >= 100 ? "Full quota available" : "No reset scheduled";
                                if (bucket.TryGetProperty("reset_time", out var rt) &&
                                    rt.ValueKind == JsonValueKind.String &&
                                    DateTimeOffset.TryParse(rt.GetString(), out var resetDto))
                                {
                                    var localReset = resetDto.ToLocalTime();
                                    var remaining = localReset - DateTimeOffset.Now;
                                    var dayLabel = localReset.Date == DateTime.Today
                                        ? $"today {localReset:HH:mm}"
                                        : $"{localReset:MMM dd HH:mm}";

                                    resetStr = remaining.TotalMinutes > 0
                                        ? $"Resets {dayLabel} (in {FormatSpan(remaining)})"
                                        : $"Resets {dayLabel}";
                                }

                                groupBuckets.Add((is5h ? 0 : 1, new AgyUsageBucket(groupShort, windowLabel, pct, frac, bar, resetStr, modelsHint)));
                            }

                            groupBuckets.Sort((a, b) => a.Order.CompareTo(b.Order));
                            buckets.AddRange(groupBuckets.Select(x => x.Bucket));
                        }
                    }
                }

                var compact = BuildCompactSubtitle(buckets);
                var result = new AgyUsageResult(true, buckets, plain.Trim(), compact, null, DateTime.Now);
                _cachedUsage = result;
                SaveCache(UsageCachePath, result);
                UsageUpdated?.Invoke(result);
                return result;
            }
            catch (Exception ex)
            {
                return new AgyUsageResult(false, [], ex.Message, "Check 5-hour and weekly quota", ex.Message, DateTime.Now);
            }
        }
        finally
        {
            UsageLock.Release();
        }
    }

    private static void EnsureDiskCacheLoaded()
    {
        if (_diskCacheLoaded)
        {
            return;
        }

        _diskCacheLoaded = true;
        try
        {
            if (File.Exists(PrefsPath))
            {
                var prefs = JsonSerializer.Deserialize<UserPreferences>(File.ReadAllText(PrefsPath));
                if (prefs is not null)
                {
                    _selectedModelId = prefs.SelectedModelId;
                    _selectedModelLabel = prefs.SelectedModelLabel;
                }
            }
        }
        catch
        {
        }

        try
        {
            if (File.Exists(UsageCachePath))
            {
                _cachedUsage = JsonSerializer.Deserialize<AgyUsageResult>(File.ReadAllText(UsageCachePath));
            }
        }
        catch
        {
        }

        try
        {
            if (File.Exists(ConversationsCachePath))
            {
                _cachedConversations = JsonSerializer.Deserialize<AgyConversationsSummary>(File.ReadAllText(ConversationsCachePath));
            }
        }
        catch
        {
        }

        try
        {
            if (File.Exists(ModelsCachePath))
            {
                _cachedModels = JsonSerializer.Deserialize<AgyModelsCache>(File.ReadAllText(ModelsCachePath));
            }
        }
        catch
        {
        }
    }

    private static void SaveCache<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(CacheDir);
            File.WriteAllText(path, JsonSerializer.Serialize(value, JsonOptions));
        }
        catch
        {
        }
    }

    private static string MakeShortLabel(string fullName)
    {
        return fullName
            .Replace("Gemini 4 ", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("Gemini ", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("Claude ", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("(Medium)", "(Med)", StringComparison.OrdinalIgnoreCase)
            .Trim();
    }

    private static string BuildCompactSubtitle(List<AgyUsageBucket> buckets)
    {
        if (buckets.Count == 0)
        {
            return "Check 5-hour and weekly quota";
        }

        var parts = new List<string>();
        foreach (var grp in buckets.GroupBy(b => b.GroupShort))
        {
            var groupList = grp.ToList();
            if (groupList.Count > 1 && groupList.All(b => b.Percent == groupList[0].Percent))
            {
                parts.Add($"{grp.Key}: {groupList[0].Percent}%");
            }
            else
            {
                var items = groupList.Select(b => $"{b.Percent}% ({(b.WindowLabel == "5-hour" ? "5h" : "wk")})");
                parts.Add($"{grp.Key}: {string.Join(", ", items)}");
            }
        }

        return string.Join("   ·   ", parts);
    }

    private static string BuildProgressBar(double fraction)
    {
        const int width = 8;
        var filled = (int)Math.Round(fraction * width);
        return new string('●', filled) + new string('○', width - filled);
    }

    private static string FormatSpan(TimeSpan span)
    {
        if (span.TotalDays >= 1)
        {
            return $"{(int)span.TotalDays}d {span.Hours}h";
        }

        if (span.TotalHours >= 1)
        {
            return $"{(int)span.TotalHours}h {span.Minutes}m";
        }

        return $"{Math.Max(1, span.Minutes)}m";
    }

    private static string? ExtractJsonPayload(string stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return null;
        }

        var trimmed = stdout.Trim();
        if (trimmed.StartsWith('{') && trimmed.EndsWith('}'))
        {
            return trimmed;
        }

        var lines = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var i = lines.Length - 1; i >= 0; i--)
        {
            if (lines[i].StartsWith('{') && lines[i].EndsWith('}'))
            {
                return lines[i];
            }
        }

        return null;
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessAsync(
        IEnumerable<string> arguments,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = ResolveAgyPath(),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);

        await process.WaitForExitAsync(ct).ConfigureAwait(false);
        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);

        return (process.ExitCode, stdout, stderr);
    }

    [GeneratedRegex(@"^([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s+([\d.]+\s+[A-Za-z]+)\s+(\d{4}-\d{2}-\d{2}\s+\d{2}:\d{2})\s+(\S+)\s+(.*)$")]
    private static partial Regex ConversationRowRegex();

    [GeneratedRegex(@"Saved conversations:\s*(\d+)\s*\(total\s+([^)]+)\)")]
    private static partial Regex ConversationHeaderRegex();
}
