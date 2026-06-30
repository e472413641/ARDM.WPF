using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ARDM.Core.Models;
using MahApps.Metro.Controls;
using ARDM.WPF.ViewModels;
using ARDM.WPF.ViewModels.Tabs;

namespace ARDM.WPF.Views
{
    public partial class MainWindow : MetroWindow
    {
        public MainViewModel ViewModel { get; }

        public MainWindow()
        {
            InitializeComponent();
            ViewModel = new MainViewModel();
            DataContext = ViewModel;
        }

        private void AsideSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            ViewModel.PersistAsideWidth();
        }

        private void TabItem_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (TabsControl.Items.Count <= 1) return;
            var idx = TabsControl.SelectedIndex;
            if (e.Delta > 0 && idx > 0) TabsControl.SelectedIndex = idx - 1;
            else if (e.Delta < 0 && idx < TabsControl.Items.Count - 1) TabsControl.SelectedIndex = idx + 1;
        }

        private void TabClose_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is TabItemViewModel tab)
                ViewModel.CloseTab(tab);
        }

        private void ConnectionEdit_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is ConnectionPanelViewModel panel)
                _ = ViewModel.EditConnectionAsync(panel);
        }

        private void ConnectionDuplicate_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is ConnectionPanelViewModel panel)
                ViewModel.DuplicateConnection(panel);
        }

        private void ConnectionDelete_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is ConnectionPanelViewModel panel)
                ViewModel.DeleteConnection(panel);
        }

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            if ((sender as FrameworkElement)?.DataContext is ConnectionPanelViewModel panel)
            {
                if (panel.SearchKeysCommand.CanExecute(null))
                    panel.SearchKeysCommand.Execute(null);
            }
            e.Handled = true;
        }

        private void KeyList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ListBox lb && lb.DataContext is ConnectionPanelViewModel panel)
                panel.SyncSelectedKeysFromList(lb.SelectedItems);
        }

        private void KeyList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBox lb && lb.DataContext is ConnectionPanelViewModel panel)
                panel.OpenKeyCommand.Execute(null);
        }

        private void KeyList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Delete) return;
            if (sender is ListBox lb && lb.DataContext is ConnectionPanelViewModel panel)
            {
                if (panel.DeleteKeysCommand.CanExecute(null))
                    panel.DeleteKeysCommand.Execute(null);
            }
            e.Handled = true;
        }

        private void KeyTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (sender is TreeView tree && tree.DataContext is ConnectionPanelViewModel panel
                && e.NewValue is KeyTreeNode node)
            {
                panel.SelectKeyFromTree(node);
            }
        }

        private void KeyTree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is TreeView tree && tree.DataContext is ConnectionPanelViewModel panel
                && tree.SelectedItem is KeyTreeNode node)
            {
                panel.OpenKeyFromTree(node);
            }
        }
    }
}
