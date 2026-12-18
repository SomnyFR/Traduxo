using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Traduxo;

// ============================================================================
// FONCTIONNALITÉ : ANIMATIONS COMMUNES
// ============================================================================

internal static class PageMotion
{
    // Durée demandée, ou aucune si Windows est réglé sans effets d'animation.
    public static Duration Duration(int milliseconds) =>
        new(TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? milliseconds : 0));

    public static IEasingFunction Ease { get; } = CreateEase();

    private static CubicEase CreateEase()
    {
        CubicEase ease = new() { EasingMode = EasingMode.EaseInOut };
        ease.Freeze();
        return ease;
    }

    // Aperçus en direct (sticks, gâchettes, pavé) : Windows arrondit les minuteurs à des pas de 15,6 ms, donc 10 ms
    // donne ≈ 64 images/s, alors que 16 ms en donne 32. Ne pas utiliser CompositionTarget.Rendering : il retarde
    // de plusieurs secondes les minuteurs d'enregistrement des réglages.
    public static readonly TimeSpan LiveInterval = TimeSpan.FromMilliseconds(10);

    // Départ d'une page en fondu, puis la suite : le travail long se fait quand plus rien de visible ne bouge.
    public static void Leave(FrameworkElement page, Action next)
    {
        if (!page.IsHitTestVisible) return; // départ déjà en cours
        page.IsHitTestVisible = false;
        DoubleAnimation fade = new(0, Duration(160)) { EasingFunction = Ease };
        fade.Completed += (_, _) => page.Dispatcher.BeginInvoke(() =>
        {
            try { next(); }
            finally
            {
                page.BeginAnimation(UIElement.OpacityProperty, null);
                page.IsHitTestVisible = true;
            }
        }, System.Windows.Threading.DispatcherPriority.Loaded);
        page.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    // Arrivée d'une page : fondu et légère montée.
    public static void Enter(FrameworkElement page)
    {
        TranslateTransform rise = new();
        page.RenderTransform = rise;
        page.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, Duration(380)) { EasingFunction = Ease, FillBehavior = FillBehavior.Stop });
        rise.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(16, 0, Duration(460)) { EasingFunction = Ease, FillBehavior = FillBehavior.Stop });
    }
}

// ============================================================================
// FIN FONCTIONNALITÉ : ANIMATIONS COMMUNES
// ============================================================================
