// WPF et WinForms sont tous deux référencés (sélecteur de dossier) : lever les ambiguïtés une fois pour toutes.
global using Application = System.Windows.Application;
global using Button = System.Windows.Controls.Button;
global using MessageBox = System.Windows.MessageBox;
global using Orientation = System.Windows.Controls.Orientation;
global using TextBox = System.Windows.Controls.TextBox;
global using UserControl = System.Windows.Controls.UserControl;
global using HorizontalAlignment = System.Windows.HorizontalAlignment;
global using VerticalAlignment = System.Windows.VerticalAlignment;
global using Brush = System.Windows.Media.Brush;
global using Color = System.Windows.Media.Color;
global using FontFamily = System.Windows.Media.FontFamily;
