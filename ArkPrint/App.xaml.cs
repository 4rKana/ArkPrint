using System.Windows;
using System.Windows.Threading;
using ArkPrint.Services;

namespace ArkPrint;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        LocalizationService.LoadSavedLanguage();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            LocalizationService.Pick(
                $"Terjadi error tak terduga:\n{e.Exception.Message}",
                $"An unexpected error occurred:\n{e.Exception.Message}"),
            "ArkPrint 2.0",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }
}
