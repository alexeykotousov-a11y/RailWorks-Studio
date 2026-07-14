using RailWorksStudio.Core.Application.PredictiveRecovery;
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace RailWorksStudio.App;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        ConfigureExceptionHandlers();
        ConfigureRussianCulture();
        PredictiveRecoveryModule.RegisterFoundation();

        base.OnStartup(e);

        try
        {
            RuntimeDiagnosticsService.RecordInfo("Startup", "RailWorks Studio RC27.3 startup diagnostics initialized. Manual WPF startup enabled.");
            ShutdownMode = ShutdownMode.OnMainWindowClose;

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException("AppStartup", ex);
            MessageBox.Show(
                RuntimeDiagnosticsService.ToUserMessage("запуск приложения", ex),
                "Диагностика RailWorks Studio",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static void ConfigureRussianCulture()
    {
        try
        {
            var russianCulture = new CultureInfo(RussianLocalizationPack.CultureName);
            CultureInfo.DefaultThreadCurrentCulture = russianCulture;
            CultureInfo.DefaultThreadCurrentUICulture = russianCulture;
            Thread.CurrentThread.CurrentCulture = russianCulture;
            Thread.CurrentThread.CurrentUICulture = russianCulture;
        }
        catch (Exception ex)
        {
            RuntimeDiagnosticsService.RecordException("Culture", ex);
        }
    }

    private void ConfigureExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        RuntimeDiagnosticsService.RecordException("Dispatcher", e.Exception);
        MessageBox.Show(
            RuntimeDiagnosticsService.ToUserMessage("операция интерфейса", e.Exception),
            "Диагностика RailWorks Studio",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            RuntimeDiagnosticsService.RecordException("Unhandled", exception);
        }
        else
        {
            RuntimeDiagnosticsService.RecordWarning("Unhandled", "Captured unknown non-Exception failure object.");
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        RuntimeDiagnosticsService.RecordException("TaskScheduler", e.Exception);
        e.SetObserved();
    }
}
