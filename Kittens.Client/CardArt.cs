using Kittens.Core;

namespace Kittens.Client;

public static class CardArt
{
    public static string FileName(CardType type) => type switch
    {
        CardType.ExplodingKitten => "cardkitten.png",
        CardType.Defuse => "carddefuse.png",
        CardType.Attack => "cardattack.png",
        CardType.Skip => "cardskip.png",
        CardType.Nope => "cardnope.png",
        CardType.Shuffle => "cardshuffle.png",
        CardType.SeeTheFuture => "cardsee.png",
        CardType.Favor => "cardfavor.png",
        CardType.Tacocat => "cardtaco.png",
        CardType.Cattermelon => "cardmelon.png",
        CardType.HairyPotatoCat => "cardpotato.png",
        CardType.BeardCat => "cardbeard.png",
        CardType.RainbowCat => "cardrainbow.png",
        _ => "cardkitten.png"
    };
}