using Kittens.Core;

namespace Kittens.Server;

public class Player
{
    public string Nick { get; }
    public string Email { get; }
    public ClientConnection Connection { get; }

    public List<Card> Hand { get; } = new();
    
    public bool Alive { get; set; } = true;

    /// <summary>
    /// Сколько карт игрок обязан взять в этот ход
    /// </summary>
    public int PendingDraws { get; set; } = 0;

    public Player(string nick, string email, ClientConnection connection)
    {
        Nick = nick;
        Email = email;
        Connection = connection;
    }

    public bool HasCard(CardType type) => Hand.Any(c => c.Type == type);

    public Card? FindCard(int cardId) => Hand.FirstOrDefault(c => c.Id == cardId);

    public override string ToString() => Nick;
}
