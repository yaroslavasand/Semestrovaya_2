namespace Kittens.Core;
public static class CardInfo
{
    public record Info(string Name, string Description, bool IsCatCard);

    private static readonly Dictionary<CardType, Info> Infos = new()
    {
        [CardType.ExplodingKitten] = new("Взрывной котёнок",
            "Если вы вытянули эту карту и у вас нет «Обезвреди» — вы взрываетесь и выбываете из игры.", false),
        [CardType.Defuse] = new("Обезвредь",
            "Спасает от Взрывного котёнка. Котёнок тайно возвращается в колоду.", false),
        [CardType.Attack] = new("Нападай",
            "Следующий игрок берёт 2 карты вместо 1. Вы сами карту не берёте.", false),
        [CardType.Skip] = new("Слиняй",
            "Закончите ход, не беря карту из колоды.", false),
        [CardType.Nope] = new("Неть",
            "Отменяет действие только что сыгранной карты (кроме Взрывного котёнка и Обезвреди).", false),
        [CardType.Shuffle] = new("Затасуй",
            "Перемешайте колоду.", false),
        [CardType.SeeTheFuture] = new("Подсмуртри грядущее",
            "Тайно посмотрите 3 верхние карты колоды и верните их обратно в том же порядке.", false),
        [CardType.Favor] = new("Подлижись",
            "Выбранный игрок отдаёт вам одну случайную карту со своей руки.", false),
        [CardType.Tacocat] = new("Такокот", "Кошкокарта. Пара одинаковых — украсть случайную карту у соперника.", true),
        [CardType.Cattermelon] = new("Котэ-арбуз", "Кошкокарта. Пара одинаковых — украсть случайную карту у соперника.", true),
        [CardType.HairyPotatoCat] = new("Котикартофель", "Кошкокарта. Пара одинаковых — украсть случайную карту у соперника.", true),
        [CardType.BeardCat] = new("Бородатый кот", "Кошкокарта. Пара одинаковых — украсть случайную карту у соперника.", true),
        [CardType.RainbowCat] = new("Радужный кот", "Кошкокарта. Пара одинаковых — украсть случайную карту у соперника.", true),
    };
    
    public static Info Get(CardType type) => Infos[type];
    
    /// Собирает колоду для партии на 4 игрока.
    public static List<Card> BuildDeck()
    {
        var deck = new List<Card>();
        int id = 0;

        // добавляет count карт одного типа
        void Add(CardType type, int count)
        {
            for (int i = 0; i < count; i++)
                deck.Add(new Card(id++, type));
        }

        
        Add(CardType.Attack, 4);
        Add(CardType.Skip, 4);
        Add(CardType.Nope, 5);
        Add(CardType.Shuffle, 4);
        Add(CardType.SeeTheFuture, 5);
        Add(CardType.Favor, 4);
        Add(CardType.Tacocat, 4);
        Add(CardType.Cattermelon, 4);
        Add(CardType.HairyPotatoCat, 4);
        Add(CardType.BeardCat, 4);
        Add(CardType.RainbowCat, 4);
        
        var rng = new Random();
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }

        return deck;
    }
}
