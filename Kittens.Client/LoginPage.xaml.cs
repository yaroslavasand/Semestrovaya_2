using Kittens.Core;

namespace Kittens.Client;

public partial class LoginPage : ContentPage
{
    private readonly NetworkClient _net;

    public LoginPage(NetworkClient net)
    {
        InitializeComponent();
        _net = net;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _net.MessageReceived += OnMessage;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _net.MessageReceived -= OnMessage;
    }

    private async void OnConnectClicked(object? sender, EventArgs e)
    {
        string nick = (NickEntry.Text ?? "").Trim();
        string email = (EmailEntry.Text ?? "").Trim();
        string host = (HostEntry.Text ?? "").Trim();
        string portText = (PortEntry.Text ?? "").Trim();

        if (nick == "" || email == "")
        {
            await DisplayAlert("Ошибка", "Введите никнейм и почту.", "OK");
            return;
        }
        if (!email.Contains('@'))
        {
            await DisplayAlert("Ошибка", "Почта должна содержать символ @ (например, murka@mail.ru).", "OK");
            return;
        }
        if (!int.TryParse(portText, out int port))
        {
            await DisplayAlert("Ошибка", "Порт должен быть числом.", "OK");
            return;
        }

        ConnectButton.IsEnabled = false;
        BusyIndicator.IsVisible = true;
        BusyIndicator.IsRunning = true;

        try
        {
            // Сетевой вызов асинхронный — интерфейс не подвисает
            await _net.ConnectAsync(host, port, nick, email);
            // Дальше ждём ответ сервера: WELCOME или ERROR придут в OnMessage
        }
        catch (Exception)
        {
            await DisplayAlert("Ошибка", $"Не удалось подключиться к {host}:{port}. Сервер запущен?", "OK");
            ConnectButton.IsEnabled = true;
            BusyIndicator.IsVisible = false;
            BusyIndicator.IsRunning = false;
        }
    }

    private void OnMessage(GameMessage msg)
    {
        // Событие приходит из фонового потока — обновляем UI через MainThread
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            switch (msg.Type)
            {
                case MessageType.Welcome:
                    await Navigation.PushAsync(new LobbyPage(_net));
                    break;

                case MessageType.Error:
                    await DisplayAlert("Сервер ответил", msg.Count > 0 ? msg[0] : "Ошибка", "OK");
                    ConnectButton.IsEnabled = true;
                    BusyIndicator.IsVisible = false;
                    BusyIndicator.IsRunning = false;
                    break;
            }
        });
    }
}
