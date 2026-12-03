using System.Globalization;
using System.IO;
using System.Text.Json;
using CardFactory.ProfitLoss.App.Infrastructure;

namespace CardFactory.ProfitLoss.App.Services;

/// <summary>
/// XD Roster's Budget Sales saved day by day (owner, 3 Dec 2026, concepts C1 + W1): each time
/// PeopleHub is connected the app saves the next 4 weeks, so the Sales target fills itself without
/// signing in until they run out. Encrypted (DPAPI, this PC and Windows account only), like every
/// other file the app keeps. A budget changed in XD Roster after saving is picked up at the next
/// connect.
/// </summary>
public sealed class XdRosterBudgetStore
{
    public const int DaysAhead = 28;
    public const int WarnWhenDaysLeft = 7;

    private sealed class Saved
    {
        public string? TeamArea { get; set; }
        public DateTime SavedOn { get; set; }
        public Dictionary<string, decimal> Days { get; set; } = new();
    }

    private static string FilePath => Path.Combine(AppFiles.Folder, "xd-roster-budgets.json");
    private Saved _saved = Load();

    private static string Key(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public bool IsEmpty => _saved.Days.Count == 0;

    /// <summary>The last day with a saved budget, or null.</summary>
    public DateTime? LastDay => _saved.Days.Count == 0
        ? null
        : _saved.Days.Keys.Select(k => DateTime.ParseExact(k, "yyyy-MM-dd", CultureInfo.InvariantCulture)).Max();

    public bool Has(DateTime day) => _saved.Days.ContainsKey(Key(day.Date));

    /// <summary>The days added up, when every day from - to is saved; otherwise null.</summary>
    public decimal? Total(DateTime from, DateTime to)
    {
        decimal total = 0m;
        for (var day = from.Date; day <= to.Date; day = day.AddDays(1))
        {
            if (!_saved.Days.TryGetValue(Key(day), out var value)) return null;
            total += value;
        }
        return total;
    }

    public void Put(string? teamArea, DateTime day, decimal budget)
    {
        if (teamArea is not null && _saved.TeamArea is not null && !string.Equals(teamArea, _saved.TeamArea, StringComparison.OrdinalIgnoreCase))
            _saved = new Saved();   // another store's account: start again
        _saved.TeamArea = teamArea ?? _saved.TeamArea;
        _saved.SavedOn = DateTime.Now;
        _saved.Days[Key(day.Date)] = budget;
    }

    /// <summary>Writes the file; days more than 8 weeks old are dropped.</summary>
    public void Save()
    {
        try
        {
            var cutOff = DateTime.Today.AddDays(-56);
            foreach (var old in _saved.Days.Keys.Where(k => DateTime.ParseExact(k, "yyyy-MM-dd", CultureInfo.InvariantCulture) < cutOff).ToList())
                _saved.Days.Remove(old);
            Directory.CreateDirectory(AppFiles.Folder);
            ProtectedFiles.WriteAllText(FilePath, JsonSerializer.Serialize(_saved));
        }
        catch
        {
            // Not kept this time; the next connect tries again.
        }
    }

    private static Saved Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Saved>(ProtectedFiles.ReadAllText(FilePath) ?? "null") ?? new Saved()
                : new Saved();
        }
        catch
        {
            return new Saved();
        }
    }
}
