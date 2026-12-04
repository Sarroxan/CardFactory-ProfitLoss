using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CardFactory.ProfitLoss.App.ViewModels;

public sealed class BranchGiftCardRowViewModel : ObservableObject
{
    private string _item = string.Empty;
    private string _operatorName = string.Empty;
    private string _quantityEntry = string.Empty;
    private string _salesEntry = string.Empty;

    public string Item
    {
        get => _item;
        set
        {
            if (!SetProperty(ref _item, value)) return;
            OnPropertyChanged(nameof(Kind));
            OnPropertyChanged(nameof(KindLabel));
            OnPropertyChanged(nameof(KindIcon));
            OnPropertyChanged(nameof(Brand));
        }
    }

    public string OperatorName
    {
        get => _operatorName;
        set
        {
            if (SetProperty(ref _operatorName, value)) OnPropertyChanged(nameof(OperatorInitials));
        }
    }

    // ---- Gift cards as cards (owner, 4 Dec 2026, concept K1 in GIFT2.png). The kind of gift card is worked out from
    // words in Flooid's item name, and drawn as the app's own card for that kind - never a brand's logo or card design.
    private static readonly (string Kind, string Word, string Brand)[] Brands =
    {
        ("Gaming", "playstation", "PlayStation"), ("Gaming", "psn", "PlayStation"), ("Gaming", "xbox", "Xbox"),
        ("Gaming", "nintendo", "Nintendo"), ("Gaming", "steam", "Steam"), ("Gaming", "roblox", "Roblox"),
        ("Gaming", "fortnite", "Fortnite"), ("Gaming", "minecraft", "Minecraft"),
        ("Shopping", "amazon", "Amazon"), ("Shopping", "argos", "Argos"), ("Shopping", "love2shop", "Love2shop"),
        ("Shopping", "one4all", "One4all"), ("Shopping", "ikea", "IKEA"), ("Shopping", "asos", "ASOS"),
        ("Food", "costa", "Costa"), ("Food", "starbucks", "Starbucks"), ("Food", "greggs", "Greggs"),
        ("Food", "mcdonald", "McDonald's"), ("Food", "nando", "Nando's"), ("Food", "deliveroo", "Deliveroo"),
        ("Food", "just eat", "Just Eat"), ("Food", "uber eats", "Uber Eats"), ("Food", "pizza", "Pizza"),
        ("Food", "restaurant", "Restaurants"),
        ("Entertainment", "netflix", "Netflix"), ("Entertainment", "spotify", "Spotify"), ("Entertainment", "disney", "Disney+"),
        ("Entertainment", "apple", "Apple"), ("Entertainment", "itunes", "Apple"), ("Entertainment", "google play", "Google Play"),
        ("Entertainment", "odeon", "Odeon"), ("Entertainment", "cineworld", "Cineworld"), ("Entertainment", "vue", "Vue"),
        ("Entertainment", "cinema", "Cinema"),
    };

    private (string Kind, string Brand) Match()
    {
        var name = " " + (Item ?? string.Empty).ToLowerInvariant() + " ";
        foreach (var (kind, word, brand) in Brands)
            if (name.Contains(word, StringComparison.Ordinal)) return (kind, brand);
        return ("Ours", "Gift card");
    }

    /// <summary>Gaming, Shopping, Food, Entertainment, or Ours (anything not recognised, Card Factory's own included).</summary>
    public string Kind => Match().Kind;
    public string Brand => Match().Brand;
    public string KindLabel => Kind switch
    {
        "Gaming" => "GAMING", "Shopping" => "SHOPPING", "Food" => "FOOD & DRINK", "Entertainment" => "ENTERTAINMENT", _ => "GIFT CARD",
    };
    public string KindIcon => Kind switch
    {
        "Gaming" => "🎮", "Shopping" => "🛍", "Food" => "☕", "Entertainment" => "🎬", _ => "🎀",
    };

    public string OperatorInitials =>
        string.Concat((OperatorName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));

    /// <summary>"£20", or "£20 ×2" when several of the same were sold.</summary>
    public string CardValue => Quantity > 1 && Sales > 0m
        ? "£" + (Sales / Quantity).ToString("0.##", CultureInfo.CurrentCulture) + " ×" + Quantity.ToString(CultureInfo.InvariantCulture)
        : "£" + Sales.ToString("0.##", CultureInfo.CurrentCulture);

    public bool IsEmpty => Sales <= 0m && Quantity <= 0 && string.IsNullOrWhiteSpace(Item);

    public string QuantityEntry
    {
        get => _quantityEntry;
        set
        {
            if (!SetProperty(ref _quantityEntry, value)) return;
            OnPropertyChanged(nameof(Quantity));
            OnPropertyChanged(nameof(CardValue));
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    public string SalesEntry
    {
        get => _salesEntry;
        set
        {
            if (!SetProperty(ref _salesEntry, value)) return;
            OnPropertyChanged(nameof(Sales));
            OnPropertyChanged(nameof(CardValue));
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    public int Quantity => ParseCount(QuantityEntry);
    public decimal Sales => ParseMoney(SalesEntry);

    public void Load(string? item, string? operatorName, int quantity, decimal sales)
    {
        Item = item ?? string.Empty;
        OperatorName = operatorName ?? string.Empty;
        QuantityEntry = quantity <= 0 ? string.Empty : quantity.ToString(CultureInfo.InvariantCulture);
        SalesEntry = sales <= 0m ? string.Empty : sales.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static decimal ParseMoney(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0m;
        var clean = text.Trim().Replace("£", string.Empty).Replace(",", string.Empty);
        return decimal.TryParse(clean, NumberStyles.Number | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var value) ? Math.Max(0m, value) : 0m;
    }

    private static int ParseCount(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var clean = text.Trim().Replace(",", string.Empty);
        return int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? Math.Max(0, value) : 0;
    }
}
