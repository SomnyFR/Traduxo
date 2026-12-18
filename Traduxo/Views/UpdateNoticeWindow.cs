using System.Windows;
using System.Windows.Controls;

namespace Traduxo.Views;

/// <summary>Question de mise à jour (télécharger, puis installer). « Plus tard » ou fermer ne fait rien.</summary>
public sealed class UpdateNoticeWindow : Window
{
    public UpdateNoticeWindow(string question, string details, string noText, string yesText, Action yes)
    {
        Title = "Traduxo";
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Application.Current.MainWindow;
        ShowActivated = false;   // ne pas voler le premier plan
        Style = (Style)FindResource("AppWindowStyle");

        var panel = new StackPanel { Margin = new Thickness(26, 20, 26, 24) };
        panel.Children.Add(new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(new TextBlock { Text = details, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 22), Foreground = (Brush)FindResource("AppSecondaryTextBrush") });
        var later = new Button { Content = noText, Margin = new Thickness(0, 0, 10, 0) };
        var now = new Button { Content = yesText, MinWidth = 120, Style = (Style)FindResource("AppPrimaryButtonStyle") };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(later);
        buttons.Children.Add(now);
        panel.Children.Add(buttons);
        Content = panel;

        now.Click += (_, _) => { Close(); yes(); };
        later.Click += (_, _) => Close();
    }
}
