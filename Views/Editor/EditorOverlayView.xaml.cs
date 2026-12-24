using System.Windows;
using System.Windows.Controls;
using PTICA.ViewModels.Editor;

namespace PTICA.Views.Editor;

public partial class EditorOverlayView : UserControl
{
    public EditorOverlayView() => InitializeComponent();

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var vm = (EditorViewModel)DataContext;
        try
        {
            await vm.SaveAsync();
            MessageBox.Show($"Сохранено в {PTICA.Data.ScenePaths.Default}",
                "Сохранение", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка сохранения",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e) =>
        ((EditorViewModel)DataContext).DeleteSelected();
}
