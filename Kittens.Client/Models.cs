using System.ComponentModel;

namespace Kittens.Client;
public class PlayerRow
{
    public string Nick { get; set; } = "";
    public bool Alive { get; set; }
    public int CardsCount { get; set; }
    
    public bool IsCurrent { get; set; }
    
    public string Display => $"{(Alive ? "🐱" : "💀")} {Nick} ({CardsCount} карт)";
}

public class CardRow : INotifyPropertyChanged
{
    public int Id { get; set; }
    public string Type { get; set; } = "";
    public string Name { get; set; } = ""; 
    public string ImageName { get; set; } = ""; 

    private bool _isSelected;

    /// <summary>Выбрана ли карточка сейчас </summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}