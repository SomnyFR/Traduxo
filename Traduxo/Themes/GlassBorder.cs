using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Traduxo;

// ============================================================================
// FONCTIONNALITÉ : CARTE EN VERRE (Border avec une ombre douce)
// ============================================================================

// DropShadowEffect assombrirait l'intérieur translucide et rendrait le texte flou :
// l'ombre est donc dessinée en couches, uniquement autour de la carte.
public sealed class GlassBorder : Border
{
    // ---------------------------------------------------------------------------
    // CONFIGURATION
    // ---------------------------------------------------------------------------

    private const double Fall = 8;       // décalage de l'ombre vers le bas
    private const double Smallest = 9;  // doit rester supérieur à Fall : la carte est découpée dans chaque couche
    private const double Largest = 27;
    private const double Step = 1.5;

    // Couleur des couches d'ombre : celle du thème (AppShadowLayerBrush), sinon la valeur d'origine.
    private static System.Windows.Media.Brush? layerBrush;
    private static System.Windows.Media.Brush LayerBrush =>
        layerBrush ??= Application.Current?.TryFindResource("AppShadowLayerBrush") as System.Windows.Media.Brush ?? CreateLayerBrush();

    // ---------------------------------------------------------------------------
    // LOGIQUE
    // ---------------------------------------------------------------------------

    private static System.Windows.Media.Brush CreateLayerBrush()
    {
        SolidColorBrush brush = new(System.Windows.Media.Color.FromArgb(6, 8, 0, 32));
        brush.Freeze();
        return brush;
    }

    protected override void OnRender(DrawingContext dc)
    {
        Rect card = new(RenderSize);
        double radius = CornerRadius.TopLeft;

        if (card.Width > 0 && card.Height > 0)
            for (double spread = Largest; spread >= Smallest; spread -= Step)
            {
                Rect layer = Rect.Inflate(card, spread, spread);
                layer.Offset(0, Fall);
                GeometryGroup ring = new() { FillRule = FillRule.EvenOdd };
                ring.Children.Add(new RectangleGeometry(layer, radius + spread, radius + spread));
                ring.Children.Add(new RectangleGeometry(card, radius, radius));
                dc.DrawGeometry(LayerBrush, null, ring);
            }

        base.OnRender(dc);
    }
}

// ============================================================================
// FIN FONCTIONNALITÉ : CARTE EN VERRE
// ============================================================================
