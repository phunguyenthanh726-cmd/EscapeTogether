using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EscapeTogether.Client.ViewModels;

namespace EscapeTogether.Client.Views;

public partial class LoginView : UserControl
{
    public LoginView() => InitializeComponent();

    private async void OnLoginClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            await vm.LoginAsync(LoginPasswordBox.Password);
        }
    }

    private async void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel vm)
        {
            await vm.LoginAsync(LoginPasswordBox.Password);
        }
    }
}
