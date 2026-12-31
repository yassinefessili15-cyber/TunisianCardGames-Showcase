using System;
using System.Collections.Generic;

namespace TunisianChkobba.Core
{
    public enum ChkobbaSuit
    {
        Dinari = 0, // D - Diamonds ♦
        Hearts = 1, // H - Hearts ♥
        Spades = 2, // S - Spades ♠
        Clubs = 3   // C - Clubs ♣
    }

    /// <summary>
    /// Immutable 40-card Tunisian Chkobba card (Id 0..39).
    /// Classic Tunisian Chkobba values:
    ///   1 = Las (Ace), 2..7 = Face Value, 8 = Mjira (Queen), 9 = Kawwal (Jack), 10 = Rai (King).
    /// </summary>
    [Serializable]
    public readonly struct ChkobbaCard : IEquatable<ChkobbaCard>
    {
        public const int TotalCards = 40;
        public const int El7ayyaId = 6; // Suit=Dinari(0), Value=7 -> 0*10 + (7-1) = 6

        public readonly int Id;

        public ChkobbaCard(int id)
        {
            if (id < 0 || id >= TotalCards)
                throw new ArgumentOutOfRangeException(nameof(id), $"Card ID must be 0..39, got {id}.");
            Id = id;
        }

        public ChkobbaCard(ChkobbaSuit suit, int value)
        {
            if (value < 1 || value > 10)
                throw new ArgumentOutOfRangeException(nameof(value), $"Card value must be 1..10, got {value}.");
            Id = ((int)suit * 10) + (value - 1);
        }

        public ChkobbaSuit Suit => (ChkobbaSuit)(Id / 10);

        /// <summary>Classic Chkobba capture value (1..10: 1=Las, 8=Mjira, 9=Kawwal, 10=Rai).</summary>
        public int Value => (Id % 10) + 1;

        public bool IsDinari => Suit == ChkobbaSuit.Dinari;
        public bool IsEl7ayya => Id == El7ayyaId;
        public bool IsSeven => Value == 7;
        public bool IsSix => Value == 6;

        public string SuitCode
        {
            get
            {
                switch (Suit)
                {
                    case ChkobbaSuit.Dinari: return "D";
                    case ChkobbaSuit.Hearts: return "H";
                    case ChkobbaSuit.Spades: return "S";
                    default: return "C";
                }
            }
        }

        public string SuitSymbol
        {
            get
            {
                switch (Suit)
                {
                    case ChkobbaSuit.Dinari: return "♦";
                    case ChkobbaSuit.Hearts: return "♥";
                    case ChkobbaSuit.Spades: return "♠";
                    default: return "♣";
                }
            }
        }

        /// <summary>Exact resource filename key (without extension): D_1..C_10.</summary>
        public string ResourceKey => $"{SuitCode}_{Value}";

        public static bool TryFromId(int id, out ChkobbaCard card)
        {
            if (id < 0 || id >= TotalCards)
            {
                card = default;
                return false;
            }
            card = new ChkobbaCard(id);
            return true;
        }

        public static ChkobbaCard FromKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Card key cannot be empty.", nameof(key));

            string[] parts = key.Trim().ToUpperInvariant().Split('_');
            if (parts.Length != 2 || !int.TryParse(parts[1], out int val))
                throw new ArgumentException($"Invalid card key '{key}'. Expected format e.g. D_7.", nameof(key));

            ChkobbaSuit suit;
            switch (parts[0])
            {
                case "D": suit = ChkobbaSuit.Dinari; break;
                case "H": suit = ChkobbaSuit.Hearts; break;
                case "S": suit = ChkobbaSuit.Spades; break;
                case "C": suit = ChkobbaSuit.Clubs; break;
                default: throw new ArgumentException($"Unknown suit code '{parts[0]}'.", nameof(key));
            }
            return new ChkobbaCard(suit, val);
        }

        public static List<ChkobbaCard> CreateFullDeck()
        {
            var deck = new List<ChkobbaCard>(TotalCards);
            for (int id = 0; id < TotalCards; id++)
                deck.Add(new ChkobbaCard(id));
            return deck;
        }

        public string DisplayLabel => $"{Value}{SuitSymbol}";

        public override string ToString() => ResourceKey;
        public bool Equals(ChkobbaCard other) => Id == other.Id;
        public override bool Equals(object obj) => obj is ChkobbaCard other && Equals(other);
        public override int GetHashCode() => Id;
        public static bool operator ==(ChkobbaCard a, ChkobbaCard b) => a.Id == b.Id;
        public static bool operator !=(ChkobbaCard a, ChkobbaCard b) => a.Id != b.Id;
    }
}
