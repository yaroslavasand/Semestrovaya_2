namespace Kittens.Core;

public enum MessageType
{
    // ---- Клиент → Сервер ----
    Join,   // JOIN|ник|почта            — представиться серверу
    Play,   // PLAY|idКарты             — сыграть карту с руки
            // PLAY|idКарты|никЦели     — для карт, которым нужна цель (Подлижись)
    Pair,   // PAIR|id1|id2|никЦели     — сыграть пару кошкокарт, украсть карту у цели
    Draw,   // DRAW                     — взять карту из колоды (завершает ход)
    Nope,   // NOPE|idКарты             — сыграть "Неть" в окне реакции

    // ---- Сервер → Клиент ----
    Welcome,  // WELCOME|ник            — сервер принял подключение
    Error,    // ERROR|текст            — отказ или ошибка (например, лобби полное)
    Lobby,    // LOBBY|ник1;ник2;...    — актуальный список игроков в лобби
    Started,  // STARTED                — набралось 4 игрока, партия началась
    State,    // STATE|...              — полное состояние игры (каждому — своё, персональное)
    Event,    // EVENT|текст            — строчка в игровой журнал
    React,    // REACT|ник|типКарты     — сыграна карта, открыто окно 5 сек для "Нетя"
    See,      // SEE|тип1;тип2;тип3     — результат "Подсмуртри грядущее" (лично игроку)
    Defused,  // DEFUSED|ник            — игрок спасся "Обезвредью"
    Exploded, // EXPLODED|ник           — игрок взорвался и выбыл
    Win       // WIN|ник                — победитель партии
}

public class GameMessage
{
    public MessageType Type { get; }
    
    public string[] Fields { get; }

    public GameMessage(MessageType type, params string[] fields)
    {
        Type = type;
        Fields = fields;
    }

    public string this[int i] => Fields[i];
    
    public int Count => Fields.Length;

    /// <summary>Превращает сообщение в строку для отправки по сети.</summary>
    public string Serialize()
    {
        string head = Type.ToString().ToUpperInvariant();
        return Fields.Length == 0 ? head : head + "|" + string.Join("|", Fields);
    }

    /// <summary>
    /// Разбирает строку из сети обратно в сообщение.
    /// </summary>
    public static GameMessage? Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        string[] parts = line.Split('|');
        
        if (!Enum.TryParse<MessageType>(parts[0], ignoreCase: true, out var type))
            return null;
        
        return new GameMessage(type, parts.Skip(1).ToArray());
    }

    public override string ToString() => Serialize();
}
