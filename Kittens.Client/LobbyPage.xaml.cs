using System.Collections.ObjectModel;
using Kittens.Core;

namespace Kittens.Client;
public partial class LobbyPage : ContentPage
{
    private readonly NetworkClient _net;

    // ObservableCollection: при изменении списка интерфейс обновляется сам
    private readonly ObservableCollection<string> _players = new();

    // Защита от двойного перехода на игровой стол
    private bool _navigated;

    public LobbyPage(NetworkClient net)
    {
        InitializeComponent();
        _net = net;
        PlayersView.ItemsSource = _players;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _net.MessageReceived += OnMessage;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), async () =>
        {
            if (_navigated) return;

            if (_net.GameStarted)
            {
                _navigated = true;
                await Navigation.PushAsync(new GamePage(_net));
            }
            else if (_net.LastLobbyPlayers != null)
            {
                ApplyLobby(_net.LastLobbyPlayers);
            }
        });
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _net.MessageReceived -= OnMessage;
    }

    private void OnMessage(GameMessage msg)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                switch (msg.Type)
                {
                    case MessageType.Lobby:
                        ApplyLobby(msg[0].Split(';', StringSplitOptions.RemoveEmptyEntries));
                        break;

                    case MessageType.Started:
                        if (_navigated) return;
                        _navigated = true;
                        await Navigation.PushAsync(new GamePage(_net));
                        break;

                    case MessageType.Error:
                        await DisplayAlert("Сервер", msg.Count > 0 ? msg[0] : "Ошибка", "OK");
                        break;
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        });
    }

    private void ApplyLobby(string[] players)
    {
        _players.Clear();
        foreach (var nick in players)
            _players.Add(nick);
        StatusLabel.Text = $"Ожидание игроков... ({_players.Count}/4)";
    }
}