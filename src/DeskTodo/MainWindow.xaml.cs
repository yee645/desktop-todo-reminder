using System.Windows;
using System.Windows.Input;
using DeskTodo.Native;

namespace DeskTodo;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DesktopLayer.Attach(this);
        VersionText.Text = $"版本 {((App)Application.Current).Updates.CurrentVersion}";
    }

    private void OnDragArea(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
