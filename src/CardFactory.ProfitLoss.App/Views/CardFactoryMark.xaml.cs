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
}
