namespace RadOne.App.Views;

public partial class PlaceholderView
{
    public PlaceholderView(string title, string subtitle)
    {
        InitializeComponent();
        TitleText.Text = title;
        SubtitleText.Text = subtitle;
    }
}
