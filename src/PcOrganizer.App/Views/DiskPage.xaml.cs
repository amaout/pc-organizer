using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PcOrganizer.App.Helpers;
using PcOrganizer.App.ViewModels;
using PcOrganizer.Core.Scan;
using PcOrganizer.Core.Util;
using Windows.UI;

namespace PcOrganizer.App.Views;

public sealed partial class DiskPage : Page
{
    // Teintes douces, lisibles en thème clair comme sombre (texte blanc dessus).
    private static readonly Color[] Palette =
    {
        Color.FromArgb(255, 0x1F, 0x6F, 0xC5), Color.FromArgb(255, 0x6B, 0x4F, 0xBB),
        Color.FromArgb(255, 0x0F, 0x7B, 0x6C), Color.FromArgb(255, 0xC2, 0x5B, 0x1F),
        Color.FromArgb(255, 0xA4, 0x2E, 0x6A), Color.FromArgb(255, 0x3B, 0x6D, 0x11),
        Color.FromArgb(255, 0x85, 0x4F, 0x0B), Color.FromArgb(255, 0x0C, 0x5E, 0x8A),
    };

    public DiskViewModel VM { get; } = new();

    public DiskPage()
    {
        InitializeComponent();
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled;
        VM.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(DiskViewModel.Current)) Draw(); };
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await VM.ScanAsync();

    private void Cancel_Click(object sender, RoutedEventArgs e) => VM.Cancel();

    private async void Pick_Click(object sender, RoutedEventArgs e)
    {
        string? folder = await Ui.PickFolderAsync();
        if (folder is null) return;
        if (!VM.Locations.Contains(folder)) VM.Locations.Add(folder);
        VM.SelectedLocation = folder;
        await VM.ScanAsync();
    }

    private void Crumb_Clicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (args.Item is Crumb c) VM.Open(c.Node);
    }

    private void Top_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is TopFolderItem t) VM.Open(t.Node);
    }

    private void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if (VM.Current is { } node) Ui.Reveal(node.Path);
    }

    private void MapCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => Draw();

    private void Draw()
    {
        MapCanvas.Children.Clear();
        var node = VM.Current;
        double w = MapCanvas.ActualWidth, h = MapCanvas.ActualHeight;
        if (node is null || w < 10 || h < 10) return;

        var items = new List<(FolderNode Item, double Value)>();
        if (node.Children.Count > 0)
            foreach (var c in node.Children) items.Add((c, c.Size));
        else
            items.Add((node, node.Size));
        var rects = Treemap.Layout<FolderNode>(items, 0, 0, w, h);

        int i = 0;
        foreach (var r in rects)
        {
            var color = r.Item.IsFilesBlock ? Color.FromArgb(255, 0x5F, 0x5E, 0x5A) : Palette[i++ % Palette.Length];
            var label = new StackPanel { Margin = new Thickness(8, 6, 8, 6) };
            if (r.Width > 60 && r.Height > 28)
            {
                label.Children.Add(new TextBlock
                {
                    Text = r.Item.Name,
                    Foreground = new SolidColorBrush(Colors.White),
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
                if (r.Height > 48)
                {
                    label.Children.Add(new TextBlock
                    {
                        Text = Format.Bytes(r.Item.Size),
                        Foreground = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                        FontSize = 12,
                    });
                }
            }

            var block = new Border
            {
                Width = Math.Max(0, r.Width - 3),
                Height = Math.Max(0, r.Height - 3),
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(color),
                Child = label,
                Tag = r.Item,
            };
            ToolTipService.SetToolTip(block, $"{r.Item.Path}\n{Format.Bytes(r.Item.Size)} · {Format.Number(r.Item.FileCount)} fichiers");
            block.Tapped += (s, _) =>
            {
                if (s is FrameworkElement { Tag: FolderNode n } && n.Children.Count > 0) VM.Open(n);
            };
            Canvas.SetLeft(block, r.X);
            Canvas.SetTop(block, r.Y);
            MapCanvas.Children.Add(block);
        }
    }
}
