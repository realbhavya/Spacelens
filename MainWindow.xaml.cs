using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SpaceLens.App.Presentation.ViewModels;

namespace SpaceLens_App
{
    public sealed partial class MainWindow : Window
    {
        public MainViewModel ViewModel { get; }

        public MainWindow()
        {
            App.MainWindowInstance = this;
            ViewModel = new MainViewModel();
            ViewModel.SetDispatcher(this.DispatcherQueue);

            this.InitializeComponent();

            // Set DataContext for all views
            OverviewPageView.DataContext = ViewModel;
            ExplorerPageView.DataContext = ViewModel;
            CategoriesPageView.DataContext = ViewModel;
            AppsPageView.DataContext = ViewModel;
            DuplicatesPageView.DataContext = ViewModel;
            CleanupPageView.DataContext = ViewModel;
            HistoryPageView.DataContext = ViewModel;
            ExportPageView.DataContext = ViewModel;
            SettingsPageView.DataContext = ViewModel;

            ViewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(ViewModel.CurrentPageTag))
                {
                    SwitchView(ViewModel.CurrentPageTag);
                }
            };

            _ = ViewModel.InitializeAsync();
        }

        private void OnNavItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            if (args.IsSettingsInvoked)
            {
                SwitchView("Settings");
            }
            else if (args.InvokedItemContainer?.Tag is string tag)
            {
                SwitchView(tag);
            }
        }

        private void SwitchView(string pageTag)
        {
            OverviewPageView.Visibility = pageTag == "Overview" ? Visibility.Visible : Visibility.Collapsed;
            ExplorerPageView.Visibility = pageTag == "Explorer" ? Visibility.Visible : Visibility.Collapsed;
            CategoriesPageView.Visibility = pageTag == "Categories" ? Visibility.Visible : Visibility.Collapsed;
            AppsPageView.Visibility = pageTag == "Apps" ? Visibility.Visible : Visibility.Collapsed;
            DuplicatesPageView.Visibility = pageTag == "Duplicates" ? Visibility.Visible : Visibility.Collapsed;
            CleanupPageView.Visibility = pageTag == "Cleanup" ? Visibility.Visible : Visibility.Collapsed;
            HistoryPageView.Visibility = pageTag == "History" ? Visibility.Visible : Visibility.Collapsed;
            ExportPageView.Visibility = pageTag == "Export" ? Visibility.Visible : Visibility.Collapsed;
            SettingsPageView.Visibility = pageTag == "Settings" ? Visibility.Visible : Visibility.Collapsed;

            if (pageTag == "Explorer")
            {
                ExplorerPageView.RefreshTreemap();
            }
        }
    }
}
