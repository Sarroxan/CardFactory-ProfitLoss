using System.Windows.Controls;
using System.Windows.Media;

namespace CardFactory.ProfitLoss.App.Views;

/// <summary>The small "Card Factory" line as a greeting card with confetti (owner, 3 Dec 2026, concept H6).</summary>
public partial class CardFactoryMark : UserControl
{
    public CardFactoryMark() => InitializeComponent();

    /// <summary>The colour of "Factory": white on the navy header (the default).</summary>
    public Brush FactoryBrush
    {
        get => FactoryText.Foreground;
        set => FactoryText.Foreground = value;
    }

    /// <summary>Whether the little confetti across the name shows (on by default; off in the side panel's title, owner 4 Dec 2026).</summary>
    public bool ShowConfetti
    {
        get => MarkConfetti.Visibility == System.Windows.Visibility.Visible;
        set => MarkConfetti.Visibility = value ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }
}
