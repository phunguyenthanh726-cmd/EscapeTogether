using System.ComponentModel;
using System.Windows;
using EscapeTogether.Client.ViewModels;

namespace EscapeTogether.Client;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
        _viewModel.FullscreenChanged += ApplyFullscreenMode;

        Loaded += async (_, _) => await _viewModel.InitializeSplashAsync();
        Closing += OnWindowClosing;
    }

    private void ApplyFullscreenMode(bool isFullscreen)
    {
        if (isFullscreen)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = WindowState.Normal;
        }
    }

    private async void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        await _viewModel.DisposeAsync();
    }
}
