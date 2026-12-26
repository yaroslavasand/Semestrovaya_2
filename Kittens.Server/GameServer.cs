using System.Net;
using System.Net.Sockets;
using Kittens.Core;

namespace Kittens.Server;

public class GameServer
{
    public const int DefaultPort = 5000;
    private const int MaxPlayers = 4;

    private readonly TcpListener _listener;
    private readonly List<Player> _players = new();
    private readonly object _lobbyLock = new();
    private GameSession? _session;

    public GameServer(int port)
    {
        _listener = new TcpListener(IPAddress.Any, port);
    }

    public async Task RunAsync()
    {
        _listener.Start();
        Console.WriteLine($"[СЕРВЕР] Запущен на порту {((IPEndPoint)_listener.LocalEndpoint).Port}. Жду игроков (нужно {MaxPlayers})...");

        while (true)
        {
            TcpClient tcp = await _listener.AcceptTcpClientAsync();
            Console.WriteLine($"[СЕРВЕР] Подключение от {tcp.Client.RemoteEndPoint}");

            var connection = new ClientConnection(tcp);
            connection.MessageReceived += OnMessageReceived;
            connection.Disconnected += OnDisconnected;

            _ = Task.Run(connection.ReceiveLoopAsync);
        }
    }


    //  Сообщения от клиентов
    private void OnMessageReceived(ClientConnection connection, GameMessage msg)
    {
        Console.WriteLine($"[СЕТЬ] Получено: {msg.Serialize()}");
        
        switch (msg.Type)
        {
            case MessageType.Join:
                _ = HandleJoinAsync(connection, msg);
                break;

            default:
                Player? player = FindPlayer(connection);
                if (player == null || _session == null) return;

                _ = SafeRunAsync(msg.Type switch
                {
                    MessageType.Play => _session.HandlePlayAsync(player, msg),
                    MessageType.Pair => _session.HandlePairAsync(player, msg),
                    MessageType.Draw => _session.HandleDrawAsync(player),
                    MessageType.Nope => _session.HandleNopeAsync(player, msg),
                    _ => Task.CompletedTask
                });
                break;
        }
    }

    /// <summary>ловит и логирует исключения.</summary>
    private static async Task SafeRunAsync(Task task)
    {
        try { await task; }
        catch (Exception ex)
        {
            Console.WriteLine($"[ОШИБКА] {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    /// <summary>Обработка входа в лобби</summary>
    private async Task HandleJoinAsync(ClientConnection connection, GameMessage msg)
    {
        if (msg.Count < 2 || string.IsNullOrWhiteSpace(msg[0]))
        {
            await connection.SendAsync(new GameMessage(MessageType.Error, "Нужны ник и почта: JOIN|ник|почта"));
            return;
        }
        
        string nick = msg[0].Replace("|", " ").Replace(";", " ").Trim();
        string email = msg[1].Replace("|", " ").Replace(";", " ").Trim();
        
        if (!email.Contains('@'))
        {
            await connection.SendAsync(new GameMessage(MessageType.Error, "Некорректная почта: нужен символ @."));
            return;
        }

        lock (_lobbyLock)
        {
            if (_session != null)
            {
                _ = connection.SendAsync(new GameMessage(MessageType.Error, "Партия уже идёт, мест нет."));
                return;
            }
            if (_players.Count >= MaxPlayers)
            {
                _ = connection.SendAsync(new GameMessage(MessageType.Error, "Лобби заполнено (4 игрока)."));
                return;
            }
            if (_players.Any(p => p.Nick.Equals(nick, StringComparison.OrdinalIgnoreCase)))
            {
                _ = connection.SendAsync(new GameMessage(MessageType.Error, "Такой ник уже занят."));
                return;
            }

            var player = new Player(nick, email, connection);
            _players.Add(player);
            Console.WriteLine($"[ЛОББИ] +{nick} ({email}). Игроков: {_players.Count}/{MaxPlayers}");
        }

        await connection.SendAsync(new GameMessage(MessageType.Welcome, nick));
        await BroadcastLobbyAsync();
        
        GameSession? sessionToStart = null;
        lock (_lobbyLock)
        {
            if (_players.Count == MaxPlayers && _session == null)
            {
                _session = new GameSession(new List<Player>(_players));
                sessionToStart = _session;
            }
        }

        if (sessionToStart != null)
        {
            Console.WriteLine("[ИГРА] Четыре игрока на месте. Партия начинается!");
            sessionToStart.Setup();
            await sessionToStart.BroadcastAsync(new GameMessage(MessageType.Started));
            await sessionToStart.BroadcastAsync(new GameMessage(MessageType.Event,
                "Партия началась! Каждому роздано 8 карт, в колоду подмешаны взрывные котята. Удачи!"));
            await sessionToStart.BroadcastAsync(new GameMessage(MessageType.Event,
                "Ходит первый игрок. Сыграйте карты или берите из колоды."));
            await sessionToStart.SendInitialStateAsync();
        }
    }


    private void OnDisconnected(ClientConnection connection)
    {
        Player? player = FindPlayer(connection);
        if (player == null) return;

        Console.WriteLine($"[СЕТЬ] {player.Nick} отключился.");

        if (_session == null)
        {
            lock (_lobbyLock) _players.Remove(player);
            _ = BroadcastLobbyAsync();
        }
        else
        {
            _ = _session.HandleDisconnectAsync(player);
        }
        connection.Dispose();
    }

    /// <summary>Рассылает всем в лобби актуальный список игроков.</summary>
    private async Task BroadcastLobbyAsync()
    {
        List<Player> snapshot;
        lock (_lobbyLock) snapshot = new List<Player>(_players);

        string list = string.Join(";", snapshot.Select(p => p.Nick));
        var msg = new GameMessage(MessageType.Lobby, list);

        foreach (var p in snapshot)
        {
            try { await p.Connection.SendAsync(msg); } catch { /* отвалится сам */ }
        }
    }

    private Player? FindPlayer(ClientConnection connection)
    {
        lock (_lobbyLock)
            return _players.FirstOrDefault(p => ReferenceEquals(p.Connection, connection));
    }
}
