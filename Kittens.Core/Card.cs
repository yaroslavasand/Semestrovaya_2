namespace Kittens.Core;
public class Card
{
    public int Id { get; }
    
    public CardType Type { get; }

    public Card(int id, CardType type)
    {
        Id = id;
        Type = type;
    }
    
    public string Name => CardInfo.Get(Type).Name;

    public override string ToString() => $"{Name} (#{Id})";
}
