using Kittens.Core;

namespace Kittens.Server;
public class GameSession
{
    private const int InitialHandSize = 7;
    
    private static readonly int NopeWindowMs =
        int.TryParse(Environment.GetEnvironmentVariable("KITTENS_NOPE_MS"), out int ms) ? ms : 5000;

    private readonly List<Player> _players;
    private readonly List<Card> _deck = new();
    private readonly List<Card> _discard = new();// сброс
    private readonly Random _rng = new();

    private int _currentIndex; 
    private bool _gameOver;

    // Защита от одновременного изменения состояния из разных потоков
    private readonly SemaphoreSlim _gate = new(1, 1);
    
    private PendingAction? _pending;

    /// <summary>Класс для хранения действия, которое пока нельзя окончательно применить</summary>
    private class PendingAction
    {
        public required Player Actor;
        public required Card Card;             // для PAIR — первая карта пары
        public Card? SecondCard;               // вторая карта пары (для PAIR)
        public Player? Target;                 // цель
        public required string Kind;           // "PLAY" или "PAIR"
        public int NopeCount;                
    }

    public GameSession(List<Player> players)
    {
        _players = players;
    }

    public Player CurrentPlayer => _players[_currentIndex];
    
    public void Setup()// подготовка партии
    {
        _deck.AddRange(CardInfo.BuildDeck());

        int nextId = 1000; // Id для карт, добавляемых после сборки колоды
        foreach (var p in _players)
        {
            for (int i = 0; i < InitialHandSize; i++)
                p.Hand.Add(TakeTopCard());
            p.Hand.Add(new Card(nextId++, CardType.Defuse)); // гарантированная "Обезвредь"
        }

        // подмешиваем в колоду: 2 запасные "Обезвреди"
        // и взрывных котят на одного меньше, чем игроков 
        for (int i = 0; i < 2; i++)
            _deck.Add(new Card(nextId++, CardType.Defuse));
        for (int i = 0; i < _players.Count - 1; i++)
            _deck.Add(new Card(nextId++, CardType.ExplodingKitten));

        ShuffleDeck();

        _players[0].PendingDraws = 1; 
        _currentIndex = 0;
    }


    //  Обработка сообщений от клиентов
    public async Task HandlePlayAsync(Player player, GameMessage msg)
    {
        if (msg.Count < 1 || !int.TryParse(msg[0], out int cardId))
            return;

        Player? target = msg.Count >= 2 ? FindPlayer(msg[1]) : null;
        PendingAction? pending = null;

        // проверки и открытие окна "Нетя" 
        await _gate.WaitAsync();
        try
        {
            if (!await ValidatePlayAsync(player, cardId, target)) return;

            Card card = player.FindCard(cardId)!;
            player.Hand.Remove(card);
            _discard.Add(card);

            pending = new PendingAction//запоминаем, что сыграно, но ещё не применено
            {
                Actor = player, Card = card, Target = target, Kind = "PLAY"
            };
            _pending = pending;

            await BroadcastAsync(new GameMessage(MessageType.React, player.Nick, card.Type.ToString()));
            await BroadcastEventAsync($"{player.Nick} играет «{card.Name}». {NopeWindowMs / 1000} сек на «Неть»!");
        }
        finally { _gate.Release(); }

        // турникет свободен
        await Task.Delay(NopeWindowMs);

        // применить или отменить эффект
        await _gate.WaitAsync();
        try
        {
            if (_pending != pending || _gameOver) return; 
            _pending = null;

            if (pending.NopeCount % 2 == 1)
            {
                await BroadcastEventAsync($"«Неть»! Карта «{pending.Card.Name}» не сработала.");
            }
            else
            {
                await ApplyCardEffectAsync(pending);
            }
            await BroadcastStateAsync();
        }
        finally { _gate.Release(); }
    }

    /// <summary>Игрок сыграл пару кошкокарт, чтобы украсть карту</summary>
    public async Task HandlePairAsync(Player player, GameMessage msg)
    {
        if (msg.Count < 3 || !int.TryParse(msg[0], out int id1) || !int.TryParse(msg[1], out int id2))
            return;

        Player? target = FindPlayer(msg[2]);
        PendingAction? pending = null;

        await _gate.WaitAsync();
        try
        {
            if (_gameOver || _pending != null) { await SendErrorAsync(player, "Подождите окончания окна «Нетя»."); return; }
            if (player != CurrentPlayer) { await SendErrorAsync(player, "Сейчас не ваш ход."); return; }

            Card? c1 = player.FindCard(id1);
            Card? c2 = player.FindCard(id2);
            if (c1 == null || c2 == null || c1.Id == c2.Id) { await SendErrorAsync(player, "У вас нет таких карт."); return; }
            if (!CardInfo.Get(c1.Type).IsCatCard || c1.Type != c2.Type)
            { await SendErrorAsync(player, "Пара должна быть из двух одинаковых кошкокарт."); return; }
            if (target == null || !target.Alive || target == player) { await SendErrorAsync(player, "Некорректная цель."); return; }
            if (target.Hand.Count == 0) { await SendErrorAsync(player, "У цели нет карт."); return; }

            player.Hand.Remove(c1);
            player.Hand.Remove(c2);
            _discard.Add(c1);
            _discard.Add(c2);

            pending = new PendingAction
            {
                Actor = player, Card = c1, SecondCard = c2, Target = target, Kind = "PAIR"
            };
            _pending = pending;

            
            await BroadcastAsync(new GameMessage(MessageType.React, player.Nick, c1.Type.ToString()));
            await BroadcastEventAsync($"{player.Nick} играет пару «{c1.Name}» против {target.Nick}. {NopeWindowMs / 1000} сек на «Неть»!");
        }
        finally { _gate.Release(); }

        await Task.Delay(NopeWindowMs);

        await _gate.WaitAsync();
        try
        {
            if (_pending != pending || _gameOver) return;
            _pending = null;

            if (pending.NopeCount % 2 == 1)
            {
                await BroadcastEventAsync($"«Неть»! Пара {player.Nick} не сработала.");
            }
            else
            {
                StealRandomCard(player, target!);
                await BroadcastEventAsync($"{player.Nick} крадёт случайную карту у {target!.Nick}!");
            }
            await BroadcastStateAsync();
        }
        finally { _gate.Release(); }
    }


    public async Task HandleNopeAsync(Player player, GameMessage msg)
    {
        if (msg.Count < 1 || !int.TryParse(msg[0], out int cardId)) return;

        await _gate.WaitAsync();
        try
        {
            if (_gameOver || _pending == null) { await SendErrorAsync(player, "Сейчас нечего отменять."); return; }

            Card? card = player.FindCard(cardId);
            if (card == null || card.Type != CardType.Nope)
            { await SendErrorAsync(player, "У вас нет карты «Неть»."); return; }

            player.Hand.Remove(card);
            _discard.Add(card);
            _pending.NopeCount++; 

            string effect = _pending.NopeCount % 2 == 1 ? "отменяет действие" : "снова разрешает его";
            await BroadcastEventAsync($"{player.Nick} говорит «НЕТЬ» — {effect}! ({_pending.NopeCount})");
            await BroadcastStateAsync();
        }
        finally { _gate.Release(); }
    }

    /// <summary>Игрок берёт карту из колоды</summary>
    public async Task HandleDrawAsync(Player player)
    {
        await _gate.WaitAsync();
        try
        {
            if (_gameOver) return;
            if (_pending != null) { await SendErrorAsync(player, "Подождите окончания окна «Нетя»."); return; }
            if (player != CurrentPlayer) { await SendErrorAsync(player, "Сейчас не ваш ход."); return; }
            if (player.PendingDraws <= 0) { await SendErrorAsync(player, "Сыграйте карту или ждите — брать не нужно."); return; }

            if (_deck.Count == 0) ReshuffleDiscardIntoDeck();

            Card card = TakeTopCard();
            player.PendingDraws--;

            if (card.Type == CardType.ExplodingKitten)
            {
                await ResolveExplosionAsync(player, card);
            }
            else
            {
                player.Hand.Add(card);
                await BroadcastEventAsync($"{player.Nick} берёт карту из колоды. В колоде: {_deck.Count}.");
            }
            
            if (!_gameOver && (!player.Alive || player.PendingDraws == 0))
                AdvanceTurn(nextDraws: 1);

            await BroadcastStateAsync();
        }
        finally { _gate.Release(); }
    }

    /// <summary>
    /// Игрок отключился посреди партии
    /// </summary>
    public async Task HandleDisconnectAsync(Player player)
    {
        await _gate.WaitAsync();
        try
        {
            if (_gameOver || !player.Alive) return;

            player.Alive = false;
            _discard.AddRange(player.Hand);
            player.Hand.Clear();
            await BroadcastEventAsync($"{player.Nick} отключился и выбывает из игры.");

            if (!CheckWin())
            {
                if (player == CurrentPlayer) AdvanceTurn(nextDraws: 1);
                await BroadcastStateAsync();
            }
        }
        finally { _gate.Release(); }
    }
    
    private async Task<bool> ValidatePlayAsync(Player player, int cardId, Player? target)
    {
        if (_gameOver) return false;
        if (_pending != null) { await SendErrorAsync(player, "Подождите окончания окна «Нетя»."); return false; }
        if (player != CurrentPlayer) { await SendErrorAsync(player, "Сейчас не ваш ход."); return false; }

        Card? card = player.FindCard(cardId);
        if (card == null) { await SendErrorAsync(player, "У вас нет такой карты."); return false; }

        switch (card.Type)
        {
            case CardType.ExplodingKitten:
            case CardType.Defuse:
                await SendErrorAsync(player, "Эту карту нельзя играть с руки."); return false;
            case CardType.Nope:
                await SendErrorAsync(player, "«Неть» играется только в окно реакции кнопкой «Неть!»."); return false;
            case CardType.Favor:
                if (target == null || !target.Alive || target == player)
                { await SendErrorAsync(player, "Для «Подлижись» нужна живая цель."); return false; }
                if (target.Hand.Count == 0)
                { await SendErrorAsync(player, "У цели нет карт."); return false; }
                break;
            default:
                if (CardInfo.Get(card.Type).IsCatCard)
                { await SendErrorAsync(player, "Кошкокарты играются только парой (кнопка «Пара»)."); return false; }
                break;
        }
        return true;
    }

    /// <summary>Применяет эффект сыгранной карты</summary>
    private async Task ApplyCardEffectAsync(PendingAction action)
    {
        Player actor = action.Actor;
        switch (action.Card.Type)
        {
            case CardType.Skip://Слиняй
                actor.PendingDraws = Math.Max(0, actor.PendingDraws - 1);
                await BroadcastEventAsync($"{actor.Nick} сливается и не берёт карту.");
                if (actor.PendingDraws == 0) AdvanceTurn(nextDraws: 1);
                break;

            case CardType.Attack://Нападай
                int transfer = actor.PendingDraws + 1;
                actor.PendingDraws = 0;
                AdvanceTurn(nextDraws: transfer);
                await BroadcastEventAsync($"{actor.Nick} нападает! {CurrentPlayer.Nick} берёт {transfer} карты.");
                break;

            case CardType.Shuffle://Затасуй
                ShuffleDeck();
                await BroadcastEventAsync($"{actor.Nick} тасует колоду.");
                break;

            case CardType.SeeTheFuture://Подсмуртри грядущее
            {
                var top = _deck.Take(3).Select(c => c.Type.ToString());
                await actor.Connection.SendAsync(new GameMessage(MessageType.See, string.Join(";", top)));
                await BroadcastEventAsync($"{actor.Nick} подсматривает грядущее...");
                break;
            }

            case CardType.Favor://Подлижись
                StealRandomCard(actor, action.Target!);
                await BroadcastEventAsync($"{action.Target!.Nick} отдаёт карту {actor.Nick}. Щедрость на грани!");
                break;
        }
    }

    /// <summary>Игрок вытянул взрывного котёнка: либо "Обезвредь", либо бум.</summary>
    private async Task ResolveExplosionAsync(Player player, Card kitten)
    {
        Card? defuse = player.Hand.FirstOrDefault(c => c.Type == CardType.Defuse);
        if (defuse != null)
        {
            // "Обезвредь" тратится, котёнок тайно возвращается в случайное место колоды
            player.Hand.Remove(defuse);
            _discard.Add(defuse);
            _deck.Insert(_rng.Next(_deck.Count + 1), kitten);

            await BroadcastAsync(new GameMessage(MessageType.Defused, player.Nick));
            await BroadcastEventAsync($"💥 {player.Nick} вытянул ВЗРЫВНОГО КОТЁНКА, но спасся «Обезвредью»!");
        }
        else
        {
            player.Alive = false;
            _discard.Add(kitten);
            _discard.AddRange(player.Hand);
            player.Hand.Clear();

            await BroadcastAsync(new GameMessage(MessageType.Exploded, player.Nick));
            await BroadcastEventAsync($"💥💥💥 {player.Nick} ВЗОРВАЛСЯ и выбывает из игры!");

            CheckWin();
        }
    }
    
    private bool CheckWin()
    {
        var alive = _players.Where(p => p.Alive).ToList();
        if (alive.Count == 1)
        {
            _gameOver = true;
            _ = BroadcastAsync(new GameMessage(MessageType.Win, alive[0].Nick));
            _ = BroadcastEventAsync($"🏆 ПОБЕДА! {alive[0].Nick} — последний выживший котоман!");
            _ = BroadcastStateAsync();
            return true;
        }
        return false;
    }

    /// <summary>Передаёт ход следующему живому игроку и задаёт ему число обязательных карт.</summary>
    private void AdvanceTurn(int nextDraws)
    {
        do
        {
            _currentIndex = (_currentIndex + 1) % _players.Count;
        } while (!_players[_currentIndex].Alive);

        CurrentPlayer.PendingDraws = nextDraws;
    }

    // работа с колодой

    private Card TakeTopCard()
    {
        Card card = _deck[0];
        _deck.RemoveAt(0);
        return card;
    }

    private void ShuffleDeck()
    {
        for (int i = _deck.Count - 1; i > 0; i--)
        {
            int j = _rng.Next(i + 1);
            (_deck[i], _deck[j]) = (_deck[j], _deck[i]);
        }
    }

    /// <summary>Если колода кончилась — перемешиваем сброс обратно</summary>
    private void ReshuffleDiscardIntoDeck()
    {
        _deck.AddRange(_discard);
        _discard.Clear();
        ShuffleDeck();
    }

    /// <summary>Переносит случайную карту из руки жертвы в руку вора</summary>
    private void StealRandomCard(Player thief, Player victim)
    {
        Card card = victim.Hand[_rng.Next(victim.Hand.Count)];
        victim.Hand.Remove(card);
        thief.Hand.Add(card);
    }

    private Player? FindPlayer(string nick) =>
        _players.FirstOrDefault(p => p.Nick.Equals(nick, StringComparison.OrdinalIgnoreCase));
    private async Task BroadcastStateAsync()
    {
        string top = _discard.Count > 0 ? _discard[^1].Type.ToString() : "-";
        string playersInfo = string.Join(";",
            _players.Select(p => $"{p.Nick}:{(p.Alive ? 1 : 0)}:{p.Hand.Count}"));

        foreach (var p in _players)
        {
            if (!p.Connection.IsConnected) continue;
            string hand = string.Join(";", p.Hand.Select(c => $"{c.Id}:{c.Type}"));
            try
            {
                await p.Connection.SendAsync(new GameMessage(
                    MessageType.State, CurrentPlayer.Nick, _deck.Count.ToString(), top, playersInfo, hand));
            }
            catch { /* клиент отвалится сам через событие Disconnected */ }
        }
    }

    private Task BroadcastEventAsync(string text)
    {
        Console.WriteLine($"[ИГРА] {text}");
        return BroadcastAsync(new GameMessage(MessageType.Event, text));
    }
 
    /// <summary>Разослать состояние в первый раз (вызывается сразу после Setup).</summary>
    public Task SendInitialStateAsync() => BroadcastStateAsync();

    /// <summary>Отправить одинаковое сообщение всем подключённым игрокам.</summary>
    public async Task BroadcastAsync(GameMessage message)
    {
        foreach (var p in _players)
        {
            if (!p.Connection.IsConnected) continue;
            try { await p.Connection.SendAsync(message); } catch { /* игнор */ }
        }
    }

    private Task SendErrorAsync(Player player, string text) =>
        player.Connection.SendAsync(new GameMessage(MessageType.Error, text));
}
