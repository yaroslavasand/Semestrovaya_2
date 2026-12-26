using System.Net.Sockets;
using System.Text;
using Kittens.Core;

namespace Kittens.Server;

public class ClientConnection : IDisposable
{
    private readonly TcpClient _tcp;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _writeLock = new(1, 1); // чтобы два потока не писали в сокет одновременно

    /// <summary>Срабатывает на каждое корректно разобранное сообщение от клиента.</summary>
    public event Action<ClientConnection, GameMessage>? MessageReceived;

    /// <summary>Срабатывает, когда клиент отключился (сам или с ошибкой).</summary>
    public event Action<ClientConnection>? Disconnected;

    public bool IsConnected => _tcp.Connected;

    public ClientConnection(TcpClient tcp)
    {
        _tcp = tcp;
        var stream = tcp.GetStream();
        _reader = new StreamReader(stream, new UTF8Encoding(false));
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
    }

    /// <summary>Отправить одно сообщение клиенту (шифруется внутри).</summary>
    public async Task SendAsync(GameMessage message)
    {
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

    /// <summary>
    /// Бесконечный цикл чтения: ждёт строку из сокета, расшифровывает,
    /// разбирает в GameMessage и кидает событие. Завершается при отключении клиента.
    /// </summary>
    public async Task ReceiveLoopAsync()
    {
        try
        {
            while (IsConnected)
            {
                string? line = await _reader.ReadLineAsync();
                if (line == null) break; // клиент закрыл соединение

                var message = GameMessage.Parse(CryptoHelper.Decrypt(line));
                if (message != null)
                    MessageReceived?.Invoke(this, message);
            }
        }
        catch (IOException) { /* соединение оборвалось */ }
        catch (Exception ex)
        {
            Console.WriteLine($"[СЕТЬ] Ошибка чтения: {ex.Message}");
        }
        finally
        {
            Disconnected?.Invoke(this);
        }
    }

    public void Dispose()
    {
        try { _tcp.Close(); } catch { /* уже закрыт */ }
        _tcp.Dispose();
    }
}
