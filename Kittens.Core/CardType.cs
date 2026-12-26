namespace Kittens.Core;
public enum CardType
{
    /// <summary>Взрывной котёнок. Вытянул без "Обезвреди" — выбыл из игры.</summary>
    ExplodingKitten,

    /// <summary>Обезвредь. Спасает от взрыва, котёнок возвращается в колоду.</summary>
    Defuse,

    /// <summary>Нападай. Следующий игрок берёт 2 карты вместо 1.</summary>
    Attack,

    /// <summary>Слиняй. Закончить ход, не беря карту из колоды.</summary>
    Skip,

    /// <summary>Неть. Отменяет действие только что сыгранной карты.</summary>
    Nope,

    /// <summary>Затасуй. Перемешать колоду.</summary>
    Shuffle,

    /// <summary>Подсмуртри грядущее. Посмотреть 3 верхние карты колоды.</summary>
    SeeTheFuture,

    /// <summary>Подлижись. Забрать случайную карту у выбранного игрока.</summary>
    Favor,

    // --- Кошкокарты: сами по себе ничего не делают,
    // но пару одинаковых можно сыграть, чтобы украсть карту у соперника ---

    /// <summary>Кошкокарта: Такокот.</summary>
    Tacocat,

    /// <summary>Кошкокарта: Котэ-арбуз.</summary>
    Cattermelon,

    /// <summary>Кошкокарта: Котикартофель.</summary>
    HairyPotatoCat,

    /// <summary>Кошкокарта: Бородатый кот.</summary>
    BeardCat,

    /// <summary>Кошкокарта: Радужный кот.</summary>
    RainbowCat
}
