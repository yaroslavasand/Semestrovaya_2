using Kittens.Core;
using Kittens.Server;

int port = GameServer.DefaultPort;

for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--port" && i + 1 < args.Length && int.TryParse(args[i + 1], out int p))
        port = p;

    if (args[i] == "--nocrypto")
    {
        CryptoHelper.Enabled = false;
        Console.WriteLine("[СЕРВЕР] ВНИМАНИЕ: шифрование отключено (режим отладки).");
    }
}

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("=== ВЗРЫВНЫЕ КОТЯТА: сервер ===");
Console.WriteLine("Для остановки нажмите Ctrl+C.");

var server = new GameServer(port);
await server.RunAsync();
