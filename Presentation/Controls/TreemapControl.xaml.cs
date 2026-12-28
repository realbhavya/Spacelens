using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using SpaceLens.App.Domain.Entities;
using SpaceLens.App.Domain.Models;
using Windows.UI;

namespace SpaceLens.App.Presentation.Controls;

public sealed partial class TreemapControl : UserControl
{
    public static readonly DependencyProperty CurrentFolderProperty =
        DependencyProperty.Register(
            nameof(CurrentFolder),
            typeof(FolderRecord),
            typeof(TreemapControl),
            new PropertyMetadata(null, OnCurrentFolderChanged));

    public FolderRecord? CurrentFolder
    {
        get => (FolderRecord?)GetValue(CurrentFolderProperty);
        set => SetValue(CurrentFolderProperty, value);
    }

    public event Action<StorageNode>? NodeSelected;
    public event Action<FolderRecord>? FolderDrillDown;

    public TreemapControl()
    {
        this.InitializeComponent();
    }

    private static void OnCurrentFolderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TreemapControl control)
        {
            control.RenderTreemap();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        RenderTreemap();
    }

    public void RenderTreemap()
    {
        TreemapCanvas.Children.Clear();

        if (CurrentFolder == null || CurrentFolder.Children == null || CurrentFolder.Children.Count == 0)
        {
            EmptyStateText.Visibility = Visibility.Visible;
            return;
        }

        EmptyStateText.Visibility = Visibility.Collapsed;

        double width = this.ActualWidth - 2;   // 1px border each side
        double height = this.ActualHeight - 2;

        if (width <= 10 || height <= 10)
            return;

        // Take top 40 children sorted by size
        var items = CurrentFolder.Children
            .Where(c => c.LogicalSize > 0)
            .OrderByDescending(c => c.LogicalSize)
            .Take(40)
            .ToList();

        if (items.Count == 0)
        {
            EmptyStateText.Visibility = Visibility.Visible;
            return;
        }

        double totalSize = items.Sum(i => i.LogicalSize);
        if (totalSize <= 0) return;

        // Squarified/Slice subdivision
        var rects = LayoutTreemap(items, 0, 0, width, height, totalSize);

        foreach (var (node, r) in rects)
        {
            if (r.Width < 2 || r.Height < 2) continue;

            var border = new Border
            {
                Width = Math.Max(2, r.Width - 2),
                Height = Math.Max(2, r.Height - 2),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
                Background = new SolidColorBrush(GetColorForNode(node)),
                Tag = node
            };

            // Tooltip
            var tooltipText = $"{node.Name}\nSize: {node.FormattedSize} ({node.PercentOfParent}%)\nPath: {node.Path}";
            ToolTipService.SetToolTip(border, tooltipText);

            // Click & double click
            border.PointerEntered += (s, e) =>
            {
                border.BorderBrush = new SolidColorBrush(Color.FromArgb(255, 28, 27, 31));
                border.Opacity = 0.9;
            };
            border.PointerExited += (s, e) =>
            {
                border.BorderBrush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
                border.Opacity = 1.0;
            };
            border.PointerPressed += (s, e) =>
            {
                NodeSelected?.Invoke(node);
            };
            border.DoubleTapped += (s, e) =>
            {
                if (node is FolderRecord folder)
                {
                    FolderDrillDown?.Invoke(folder);
                }
            };

            // Label if space permits
            if (r.Width > 50 && r.Height > 35)
            {
                var labelStack = new StackPanel
                {
                    Margin = new Thickness(8, 6, 8, 4),
                    VerticalAlignment = VerticalAlignment.Top
                };

                var nameBlock = new TextBlock
                {
                    Text = node.Name,
                    Foreground = new SolidColorBrush(Colors.White),
                    FontSize = 11,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                var sizeBlock = new TextBlock
                {
                    Text = node.FormattedSize,
                    Foreground = new SolidColorBrush(Color.FromArgb(200, 248, 250, 252)),
                    FontSize = 10,
                    Margin = new Thickness(0, 2, 0, 0)
                };

                labelStack.Children.Add(nameBlock);
                labelStack.Children.Add(sizeBlock);
                border.Child = labelStack;
            }

            Canvas.SetLeft(border, r.X + 1);
            Canvas.SetTop(border, r.Y + 1);
            TreemapCanvas.Children.Add(border);
        }
    }

    private struct Rect
    {
        public double X, Y, Width, Height;
        public Rect(double x, double y, double w, double h) { X = x; Y = y; Width = w; Height = h; }
    }

    private List<(StorageNode node, Rect rect)> LayoutTreemap(List<StorageNode> nodes, double x, double y, double w, double h, double totalSize)
    {
        var results = new List<(StorageNode, Rect)>();
        if (nodes.Count == 0 || totalSize <= 0) return results;

        // Recursive slice & dice layout
        LayoutSubdivision(nodes, x, y, w, h, totalSize, results);
        return results;
    }

    private void LayoutSubdivision(List<StorageNode> nodes, double x, double y, double w, double h, double totalSize, List<(StorageNode, Rect)> results)
    {
        if (nodes.Count == 1)
        {
            results.Add((nodes[0], new Rect(x, y, w, h)));
            return;
        }

        bool horizontal = w >= h;
        double halfSize = totalSize / 2.0;

        double currentSum = 0;
        int splitIndex = 0;

        for (int i = 0; i < nodes.Count; i++)
        {
            currentSum += nodes[i].LogicalSize;
            if (currentSum >= halfSize || i == nodes.Count - 1)
            {
                splitIndex = i + 1;
                break;
            }
        }

        if (splitIndex >= nodes.Count) splitIndex = nodes.Count - 1;
        if (splitIndex <= 0) splitIndex = 1;

        var leftNodes = nodes.Take(splitIndex).ToList();
        var rightNodes = nodes.Skip(splitIndex).ToList();

        double leftSize = leftNodes.Sum(n => n.LogicalSize);
        double rightSize = rightNodes.Sum(n => n.LogicalSize);

        if (horizontal)
        {
            double leftW = Math.Round(w * (leftSize / totalSize));
            double rightW = w - leftW;
            LayoutSubdivision(leftNodes, x, y, leftW, h, leftSize, results);
            LayoutSubdivision(rightNodes, x + leftW, y, rightW, h, rightSize, results);
        }
        else
        {
            double topH = Math.Round(h * (leftSize / totalSize));
            double bottomH = h - topH;
            LayoutSubdivision(leftNodes, x, y, w, topH, leftSize, results);
            LayoutSubdivision(rightNodes, x, y + topH, w, bottomH, rightSize, results);
        }
    }

    private Color GetColorForNode(StorageNode node)
    {
        if (node is FileRecord file)
        {
            return file.Category switch
            {
                CategoryType.Videos => Color.FromArgb(255, 179, 38, 30),      // Red
                CategoryType.Audio => Color.FromArgb(255, 161, 64, 0),     // Orange
                CategoryType.Images => Color.FromArgb(255, 122, 89, 0),      // Amber
                CategoryType.Documents => Color.FromArgb(255, 56, 98, 184),  // Blue
                CategoryType.Archives => Color.FromArgb(255, 123, 79, 181),   // Purple
                CategoryType.Development => Color.FromArgb(255, 20, 108, 46),// Emerald
                CategoryType.Executables => Color.FromArgb(255, 168, 50, 110),// Pink
                CategoryType.SystemTemp => Color.FromArgb(255, 98, 91, 113),// Slate
                _ => Color.FromArgb(255, 121, 116, 126)
            };
        }

        // Folders: tones around the Material primary (#6750A4), varied by name hash
        int hash = Math.Abs(node.Name.GetHashCode() % 1000);
        byte r = (byte)(80 + (hash % 40));
        byte g = (byte)(64 + ((hash / 3) % 30));
        byte b = (byte)(140 + ((hash / 7) % 50));
        return Color.FromArgb(255, r, g, b);
    }
}
