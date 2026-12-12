using System.Collections.Specialized;
using System.Windows.Controls;
using System.Windows.Input;
using EscapeTogether.Client.ViewModels;

namespace EscapeTogether.Client.Views;

public partial class LobbyView : UserControl
{
    public LobbyView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainViewModel vm)
            {
                vm.ChatMessages.CollectionChanged += OnChatChanged;
            }
        };
    }

    private void OnChatChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (LobbyChatList.Items.Count > 0)
        {
            LobbyChatList.ScrollIntoView(LobbyChatList.Items[^1]);
        }
    }

    private void OnChatKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel vm && vm.SendChatCommand.CanExecute(null))
        {
            vm.SendChatCommand.Execute(null);
        }
    }
}
