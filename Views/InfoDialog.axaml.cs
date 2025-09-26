using Avalonia.Controls;

namespace kurkur.Views;

public partial class InfoDialog : Window
{
    public InfoDialog(string text)
    {
        InitializeComponent();
        InfoText.Text = text;
    }

    private void Close_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Close();
    }
}