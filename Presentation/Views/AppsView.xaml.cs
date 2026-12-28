using Microsoft.UI.Xaml.Controls;
using SpaceLens.App.Presentation.ViewModels;

namespace SpaceLens.App.Presentation.Views;

public sealed partial class AppsView : UserControl
{
    public AppsView()
    {
        this.InitializeComponent();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (this.DataContext is MainViewModel vm)
        {
            vm.FilterApps(SearchBox.Text);
        }
    }
}
