using System.Collections.Specialized;
using System.Windows.Controls;
using System.Windows.Input;
using EscapeTogether.Client.ViewModels;

namespace EscapeTogether.Client.Views;

public partial class GameplayView : UserControl
{
    public GameplayView()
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
        if (GameChatList.Items.Count > 0)
        {
            GameChatList.ScrollIntoView(GameChatList.Items[^1]);
        }
    }

    private void OnGameChatKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel vm && vm.SendChatCommand.CanExecute(null))
        {
            vm.SendChatCommand.Execute(null);
        }
    }

    private void OnPuzzleInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel vm && vm.Gameplay.SubmitPuzzleCommand.CanExecute(null))
        {
            vm.Gameplay.SubmitPuzzleCommand.Execute(null);
        }
    }
}
