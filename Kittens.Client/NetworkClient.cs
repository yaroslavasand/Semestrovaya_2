using System.Net.Sockets;
using System.Text;
using Kittens.Core;

namespace Kittens.Client;
public class NetworkClient
{
    private TcpClient? _tcp;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public string Nick { get; private set; } = "";
    public string Email { get; private set; } = "";

    public bool IsConnected => _tcp?.Connected == true;

    /// <summary>Последний известный список игроков в лобби.</summary>
    public string[]? LastLobbyPlayers { get; private set; }

    /// <summary>Последнее известное состояние игры (сообщение STATE).</summary>
    public GameMessage? LastState { get; private set; }

    /// <summary>Сервер уже объявил начало партии?</summary>
    public bool GameStarted { get; private set; }

    /// <summary>Последние строки игрового журнала </summary>
    public List<string> RecentEvents { get; } = new();


    public event Action<GameMessage>? MessageReceived;

    /// <summary>Соединение разорвано.</summary>
    public event Action? Disconnected;
    
    public async Task ConnectAsync(string host, int port, string nick, string email)
    {
        _tcp = new TcpClient();
        await _tcp.ConnectAsync(host, port);

        var stream = _tcp.GetStream();
        _reader = new StreamReader(stream, new UTF8Encoding(false));
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

        Nick = nick;
        Email = email;

 
        _ = Task.Run(ReceiveLoopAsync);

        await SendAsync(new GameMessage(MessageType.Join, nick, email));
    }

    /// <summary>Отправить сообщение на сервер (шифруется внутри).</summary>
    public async Task SendAsync(GameMessage message)
    {
        if (_writer == null) return;
        string line = CryptoHelper.Encrypt(message.Serialize());
        await _writeLock.WaitAsync();
        try
        {
            await _writer.WriteLineAsync(line);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task ReceiveLoopAsync()
    {
        try
        {
            while (IsConnected)
            {
                string? line = await _reader!.ReadLineAsync();
                if (line == null) break;

                var message = GameMessage.Parse(CryptoHelper.Decrypt(line));
                if (message == null) continue;

                CacheMessage(message);           
                MessageReceived?.Invoke(message);   
            }
        }
        catch (IOException) { /* соединение оборвалось */ }
        catch (Exception) { /* не даём фоновой задаче уронить приложение */ }
        finally
        {
            Disconnected?.Invoke();
        }
    }

    /// <summary>Запоминает важные сообщения</summary>
    private void CacheMessage(GameMessage message)
    {
        switch (message.Type)
        {
            case MessageType.Lobby:
                LastLobbyPlayers = message.Count > 0
                    ? message[0].Split(';', StringSplitOptions.RemoveEmptyEntries)
                    : Array.Empty<string>();
                break;

            case MessageType.Started:
                GameStarted = true;
                break;

            case MessageType.State:
                LastState = message;
                break;

            case MessageType.Event:
                if (message.Count > 0)
                {
                    RecentEvents.Insert(0, message[0]);
                    if (RecentEvents.Count > 60)
                        RecentEvents.RemoveAt(RecentEvents.Count - 1);
                }
                break;
        }
    }
}