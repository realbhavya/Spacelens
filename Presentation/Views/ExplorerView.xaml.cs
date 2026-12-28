using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SpaceLens.App.Domain.Entities;
using SpaceLens.App.Presentation.ViewModels;

namespace SpaceLens.App.Presentation.Views;

public sealed partial class ExplorerView : UserControl
{
    public ExplorerView()
    {
        this.InitializeComponent();

        MainViewModel? subscribed = null;
        DataContextChanged += (_, _) =>
        {
            if (subscribed != null) subscribed.TreeChanged -= RefreshTreemap;
            subscribed = DataContext as MainViewModel;
            if (subscribed != null) subscribed.TreeChanged += RefreshTreemap;
        };

        TreemapViewer.FolderDrillDown += folder =>
        {
            if (this.DataContext is MainViewModel vm)
            {
                vm.DrillDown(folder);
            }
        };

        TreemapViewer.NodeSelected += node =>
        {
            if (this.DataContext is MainViewModel vm)
            {
                vm.SelectedNode = node;
            }
        };
    }

    public void RefreshTreemap()
    {
        TreemapViewer?.RenderTreemap();
    }
}
