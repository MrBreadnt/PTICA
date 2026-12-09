using System.Windows;
using System.Windows.Controls;
using PTICA.ViewModels.Editor;

namespace PTICA.Views.Editor;

// Класс EditorOverlayView: интерфейс редактора сцены.
public partial class EditorOverlayView : UserControl
{
    // Функция EditorOverlayView: выполняет значимую функцию компонента.
    public EditorOverlayView() => InitializeComponent();

    // Функция Save_Click: выполняет значимую функцию компонента.
    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel vm)
        {
            MessageBox.Show("EditorViewModel not attached to DataContext.",
                "Save failed", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        try
        {
            await vm.SaveAsync();
            MessageBox.Show($"Saved to {PTICA.Data.ScenePaths.Default}",
                "Save", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Save failed",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // Функция Delete_Click: выполняет значимую функцию компонента.
    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is EditorViewModel vm)
            vm.DeleteSelected();
    }
}
