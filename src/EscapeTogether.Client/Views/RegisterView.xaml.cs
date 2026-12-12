using System.Windows;
using System.Windows.Controls;
using EscapeTogether.Client.ViewModels;

namespace EscapeTogether.Client.Views;

public partial class RegisterView : UserControl
{
    public RegisterView() => InitializeComponent();

    private async void OnRegisterClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            await vm.RegisterAsync(RegPasswordBox.Password, RegConfirmPasswordBox.Password);
        }
    }
}
