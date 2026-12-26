using System.Collections.ObjectModel;
using Microsoft.Maui.Layouts;
using Kittens.Core;

namespace Kittens.Client;

public partial class GamePage : ContentPage
{
    private readonly NetworkClient _net;
    public ObservableCollection<PlayerRow> Players { get; } = new();

    private readonly ObservableCollection<CardRow> _hand = new();
    private readonly ObservableCollection<string> _log = new();

    private string _currentPlayer = "";   // чей сейчас ход 
    private CardRow? _selected;           // выбранная карта на руке
    private CardRow? _pairFirst;          // первая карта пары (для кнопки "Пара")
    private bool _iAmDead;                // мы уже взорвались — только наблюдаем
    private int _lastHandCount = -1;      // для анимации "взял карту"
    
    private const int ReactWindowMs = 5000;
    private CancellationTokenSource? _nopeWindowCts;

    public GamePage(NetworkClient net)
    {
        InitializeComponent();
        _net = net;
        HandView.ItemsSource = _hand;
        LogView.ItemsSource = _log;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _net.MessageReceived += OnMessage;
        _net.Disconnected += OnDisconnected;
        
        Title = $"Игровой стол — вы: {_net.Nick}";

        try
        {
            if (_log.Count == 0)
                foreach (var e in _net.RecentEvents)
                    _log.Add(e);

            if (_net.LastState != null)
                ApplyState(_net.LastState);
        }
        catch (Exception ex)
        {
            AddLog("Ошибка отображения: " + ex.Message);
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _net.MessageReceived -= OnMessage;
        _net.Disconnected -= OnDisconnected;
    }

   //  Приём сообщений от сервера
    private void OnMessage(GameMessage msg)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                switch (msg.Type)
                {
                    case MessageType.State:
                        ApplyState(msg);
                        break;

                    case MessageType.Event:
                        AddLog(msg[0]);
                        break;

                    case MessageType.React:
                        ShowPlayedCard(msg[0], msg[1]);
                        OnReactWindowOpened(msg);
                        break;

                    case MessageType.See:
                        await ShowFutureAsync(msg);
                        break;

                    case MessageType.Exploded:
                        AddLog($"💥 {msg[0]} взорвался!");
                        await PlayExplosionAnimationAsync();
                        if (msg[0] == _net.Nick)
                        {
                            _iAmDead = true;
                            await DisplayAlert("💥 Бум!", "Вы взорвались и выбываете из игры. Можете понаблюдать за партией.", "OK");
                        }
                        UpdateButtons();
                        break;

                    case MessageType.Defused:
                        AddLog($"😅 {msg[0]} спасся «Обезвредью»!");
                        await PlayExplosionAnimationAsync(small: true);
                        break;

                    case MessageType.Win:
                        await ShowWinAsync(msg[0]);
                        break;

                    case MessageType.Error:
                        await DisplayAlert("Сервер", msg.Count > 0 ? msg[0] : "Ошибка", "OK");
                        break;
                }
            }
            catch (Exception ex)
            {
                // Вместо вылета приложения показываем ошибку окном
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        });
    }

    private void OnDisconnected()
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await DisplayAlert("Сеть", "Соединение с сервером потеряно.", "OK");
            await Navigation.PopToRootAsync();
        });
    }

    //  Полоса-подсказка
    private void SetDefaultHint()
    {
        if (_iAmDead)
        {
            HintLabel.Text = "💀 Вы выбыли и наблюдаете за партией.";
        }
        else if (_currentPlayer == _net.Nick)
        {
            HintLabel.Text = "✅ Ваш ход! Можете сыграть любые карты с руки " +
                             "(клик по карте → «Сыграть карту»), затем обязательно нажмите «Взять карту».";
        }
        else
        {
            HintLabel.Text = $"⏳ Сейчас ходит {_currentPlayer}. Ждите. Если у вас есть «Неть», " +
                             "кнопка «НЕТЬ!» появится на 5 секунд, когда кто-то сыграет карту.";
        }
    }
    
    private void SetCardHint(CardRow card)
    {
        if (!Enum.TryParse<CardType>(card.Type, out var type)) return;
        var info = CardInfo.Get(type);

        string how = info.IsCatCard
            ? "Кошкокарта: сыграйте две одинаковые через «Пара кошкокарт»."
            : type switch
            {
                CardType.Nope => "Не играется с руки: жмите «НЕТЬ!», когда она появится.",
                CardType.Defuse => "Не играется: спасёт вас автоматически при взрыве.",
                CardType.ExplodingKitten => "Не играется: срабатывает при взятии из колоды.",
                CardType.Favor => "Выберите её и нажмите «Сыграть карту», потом выберите жертву.",
                _ => "Выберите её и нажмите «Сыграть карту»."
            };

        HintLabel.Text = $"🃏 «{card.Name}»: {info.Description} {how}";
    }
    
    //  Применение состояния игры
    private void ApplyState(GameMessage msg)
    {
        _currentPlayer = msg[0];
        DeckCountLabel.Text = $"Колода: {msg[1]}";
        
        string topDiscard = msg[2];
        if (topDiscard != "-" && Enum.TryParse<CardType>(topDiscard, out var topType))
        {
            PlayedCardImage.IsVisible = true;
            PlayedCardImage.Source = CardArt.FileName(topType);
            PlayedCardName.Text = CardInfo.Get(topType).Name;
        }
        
        bool myTurn = _currentPlayer == _net.Nick && !_iAmDead;
        if (myTurn)
        {
            TurnLabel.Text = "✅ ВАШ ХОД!";
            TurnLabel.TextColor = Colors.LightGreen;
        }
        else
        {
            TurnLabel.Text = $"⏳ Ходит: {_currentPlayer}";
            TurnLabel.TextColor = Color.FromArgb("#FFA600");
        }
        
        Players.Clear();
        foreach (var p in msg[3].Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = p.Split(':');
            Players.Add(new PlayerRow
            {
                Nick = parts[0],
                Alive = parts[1] == "1",
                CardsCount = int.Parse(parts[2]),
                IsCurrent = parts[0] == _currentPlayer
            });
        }

        // Моя рука: id:тип;id:тип;...
        int newCount = 0;
        _hand.Clear();
        if (msg.Count > 4 && msg[4] != "")
        {
            foreach (var c in msg[4].Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = c.Split(':');
                var type = Enum.Parse<CardType>(parts[1]);
                _hand.Add(new CardRow
                {
                    Id = int.Parse(parts[0]),
                    Type = parts[1],
                    Name = CardInfo.Get(type).Name,
                    ImageName = CardArt.FileName(type)
                });
                newCount++;
            }
        }

        // Анимация взятия карты: рука пополнилась — "прилетает" карта из колоды
        if (_lastHandCount >= 0 && newCount > _lastHandCount)
            _ = PlayDrawAnimationAsync();
        _lastHandCount = newCount;

        _selected = null;
        SetDefaultHint();
        UpdateButtons();
    }

    /// <summary>Кнопки активны только в наш ход и пока мы живы.</summary>
    private void UpdateButtons()
    {
        bool myTurn = _currentPlayer == _net.Nick && !_iAmDead;
        DrawButton.IsEnabled = myTurn;
        PlayButton.IsEnabled = myTurn && _selected != null;
        PairButton.IsEnabled = myTurn && _selected != null;
    }

    private void AddLog(string text)
    {
        _log.Insert(0, text); // новые события сверху
        if (_log.Count > 60) _log.RemoveAt(_log.Count - 1);
    }
    
    //  Действия игрока (кнопки)
    private void OnHandSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _selected = e.CurrentSelection.FirstOrDefault() as CardRow;

        // Подсветка: выбранная карточка получает золотую рамку, остальные — нет
        foreach (var row in _hand)
            row.IsSelected = row == _selected;

        // Подсказка: рассказываем про выбранную карту
        if (_selected != null)
            SetCardHint(_selected);
        else
            SetDefaultHint();

        UpdateButtons();
    }

    private async void OnDrawClicked(object? sender, EventArgs e)
    {
        DrawButton.IsEnabled = false; // защита от двойного клика
        await _net.SendAsync(new GameMessage(MessageType.Draw));
    }

    private async void OnPlayClicked(object? sender, EventArgs e)
    {
        if (_selected == null) return;
        var card = _selected;

        if (!Enum.TryParse<CardType>(card.Type, out var type)) return;

        switch (type)
        {
            case CardType.Nope:
                await DisplayAlert("Неть", "«Неть» играется кнопкой «НЕТЬ!», когда открыто окно реакции.", "OK");
                return;
            case CardType.ExplodingKitten:
            case CardType.Defuse:
                await DisplayAlert("Нельзя", "Эта карта не играется с руки.", "OK");
                return;
        }

        if (CardInfo.Get(type).IsCatCard)
        {
            await DisplayAlert("Кошкокарта", "Кошкокарты играются парой: выберите первую карту и нажмите «Пара кошкокарт».", "OK");
            return;
        }

        // "Подлижись" требует выбора цели
        string? target = null;
        if (type == CardType.Favor)
        {
            target = await PickTargetAsync();
            if (target == null) return; // отменили выбор
        }

        var msg = target != null
            ? new GameMessage(MessageType.Play, card.Id.ToString(), target)
            : new GameMessage(MessageType.Play, card.Id.ToString());

        await _net.SendAsync(msg);
        ClearSelection();
    }

    /// <summary>Игра пары кошкокарт: два шага — выбрать первую, потом вторую такую же.</summary>
    private async void OnPairClicked(object? sender, EventArgs e)
    {
        if (_selected == null) return;
        var card = _selected;

        if (!Enum.TryParse<CardType>(card.Type, out var type) || !CardInfo.Get(type).IsCatCard)
        {
            await DisplayAlert("Пара", "Пара складывается из двух одинаковых кошкокарт.", "OK");
            return;
        }

        if (_pairFirst == null)
        {
            _pairFirst = card;
            await DisplayAlert("Пара", $"Первая карта пары: «{card.Name}». Теперь выберите вторую такую же и снова нажмите «Пара кошкокарт».", "OK");
            return;
        }

        if (_pairFirst.Type != card.Type || _pairFirst.Id == card.Id)
        {
            await DisplayAlert("Пара", "Нужна вторая ТАКАЯ ЖЕ кошкокарта.", "OK");
            _pairFirst = null;
            return;
        }

        string? target = await PickTargetAsync();
        if (target == null) { _pairFirst = null; return; }

        await _net.SendAsync(new GameMessage(
            MessageType.Pair, _pairFirst.Id.ToString(), card.Id.ToString(), target));

        _pairFirst = null;
        ClearSelection();
    }

    private async void OnNopeClicked(object? sender, EventArgs e)
    {
        var nope = _hand.FirstOrDefault(c => c.Type == nameof(CardType.Nope));
        if (nope == null) return;

        NopeButton.IsVisible = false;
        await _net.SendAsync(new GameMessage(MessageType.Nope, nope.Id.ToString()));
    }

    /// <summary>Выбор живого соперника-цели через стандартный диалог.</summary>
    private async Task<string?> PickTargetAsync()
    {
        var targets = Players.Where(p => p.Alive && p.Nick != _net.Nick).ToList();
        if (targets.Count == 0)
        {
            await DisplayAlert("Цель", "Некого выбрать.", "OK");
            return null;
        }
        string[] names = targets.Select(t => t.Nick).ToArray();
        return await DisplayActionSheet("Выберите цель:", "Отмена", null, names);
    }

    private void ClearSelection()
    {
        _selected = null;
        HandView.SelectedItem = null;
        foreach (var row in _hand) row.IsSelected = false;
        SetDefaultHint();
        UpdateButtons();
    }
    
    //  Окно "Нетя"
    private async void ShowPlayedCard(string nick, string typeName)
    {
        if (!Enum.TryParse<CardType>(typeName, out var type)) return;

        PlayedByLabel.Text = $"{nick} сыграл:";
        PlayedCardImage.IsVisible = true;
        PlayedCardImage.Source = CardArt.FileName(type);
        PlayedCardName.Text = CardInfo.Get(type).Name;

        // Анимация вброса: карта вырастает из точки с "пружинкой"
        PlayedCardImage.Scale = 0.3;
        PlayedCardImage.Opacity = 0.3;
        await PlayedCardImage.ScaleTo(1, 280, Easing.SpringOut);
        await PlayedCardImage.FadeTo(1, 120);
    }

    private void OnReactWindowOpened(GameMessage msg)
    {
        _nopeWindowCts?.Cancel();
        _nopeWindowCts = new CancellationTokenSource();
        var token = _nopeWindowCts.Token;

        bool hasNope = _hand.Any(c => c.Type == nameof(CardType.Nope));
        NopeButton.IsVisible = hasNope && !_iAmDead;
        
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(ReactWindowMs, token);
                MainThread.BeginInvokeOnMainThread(() => NopeButton.IsVisible = false);
            }
            catch (TaskCanceledException) { /* окно уже закрыто */ }
        });
    }
    
    //  Анимации (связаны с бизнес-логикой: взятие карты и взрыв)
    private async Task PlayDrawAnimationAsync()
    {
        var flying = new Frame
        {
            BackgroundColor = Color.FromArgb("#3A5A78"),
            CornerRadius = 10,
            Padding = 10,
            HasShadow = true,
            Content = new Label { Text = "🐾", FontSize = 30, HorizontalOptions = LayoutOptions.Center }
        };

        AbsoluteLayout.SetLayoutFlags(flying, AbsoluteLayoutFlags.PositionProportional);
        AbsoluteLayout.SetLayoutBounds(flying, new Rect(0.12, 0.45, 80, 110));
        OverlayHost.Children.Add(flying);
        
        await flying.TranslateTo(100, 320, 450, Easing.CubicIn);
        await flying.FadeTo(0, 120);
        OverlayHost.Children.Remove(flying);
    }
    
    private async Task PlayExplosionAnimationAsync(bool small = false)
    {
        ExplosionLabel.FontSize = small ? 55 : 90;
        ExplosionLabel.Scale = 0.2;
        ExplosionLabel.Opacity = 1;
        ExplosionLabel.Rotation = 0;
        ExplosionLabel.IsVisible = true;

        await ExplosionLabel.ScaleTo(1.6, 350, Easing.SpringOut);
        _ = ExplosionLabel.RotateTo(small ? 15 : 25, 200);
        await Task.Delay(600);
        await ExplosionLabel.FadeTo(0, 350);
        ExplosionLabel.IsVisible = false;
    }
    
    private async Task ShowWinAsync(string winner)
    {
        WinLabel.Text = winner == _net.Nick
            ? "Вы победили! Поздравляем! 🎉"
            : $"Победил(а) {winner}!";
        WinPanel.Scale = 0.3;
        WinPanel.Opacity = 0;
        WinPanel.IsVisible = true;

        await Task.WhenAll(
            WinPanel.ScaleTo(1, 450, Easing.SpringOut),
            WinPanel.FadeTo(1, 250));
    }

    /// <summary>Показ результата "Подсмуртри грядущее" (только тому, кто играл карту).</summary>
    private async Task ShowFutureAsync(GameMessage msg)
    {
        var names = msg[0].Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => CardInfo.Get(Enum.Parse<CardType>(t)).Name);
        await DisplayAlert("🔮 Грядущее",
            "Три верхние карты колоды:\n" + string.Join("\n", names.Select((n, i) => $"{i + 1}. {n}")), "Понятно");
    }

    private async void OnExitClicked(object? sender, EventArgs e)
    {
        await Navigation.PopToRootAsync();
    }
}