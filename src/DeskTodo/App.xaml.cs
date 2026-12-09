using System.Windows;
using DeskTodo.Services;

namespace DeskTodo;

public partial class App : Application
{
    public UpdateService Updates { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Updates.Start();
    }
}
