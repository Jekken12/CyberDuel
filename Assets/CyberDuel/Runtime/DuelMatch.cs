using System;
using UnityEngine;

namespace CyberDuel
{
    public enum DuelPhase { Typing, RoundResult, Finished }

    public sealed class DuelMatch
    {
        public const int WinningScore = 5;
        private const float ResultSeconds = 1.4f;
        private static readonly string[] Sequences =
        {
            "ORBITA 07", "NODO LUNAR", "VECTOR AZUL", "PULSO NEON", "ECO DIGITAL",
            "TORRE CERO", "CANAL SIETE", "CLAVE SOLAR", "MODO PRISMA", "CIRCUITO 09",
            "FARO NORTE", "NEXO COBALTO"
        };

        private int firstSequence;
        private float resultRemaining;
        public DuelPhase Phase { get; private set; }
        public int Round { get; private set; }
        public int WhiteStars { get; private set; }
        public int BlackStars { get; private set; }
        public float Duration { get; private set; }
        public float Remaining { get; private set; }
        public bool WhiteWonRound { get; private set; }
        public string Entry { get; private set; }
        public bool NeedsCorrection { get; private set; }
        public string Target => Sequences[(firstSequence + Round - 1) % Sequences.Length];

        public DuelMatch() => Restart();

        public void Restart()
        {
            firstSequence = UnityEngine.Random.Range(0, Sequences.Length);
            Round = WhiteStars = BlackStars = 0;
            WhiteWonRound = false;
            NextRound();
        }

        private void NextRound()
        {
            Round++;
            Entry = string.Empty;
            NeedsCorrection = false;
            Duration = Mathf.Max(6f, 12f - (Round - 1) * 0.65f);
            Remaining = Duration;
            Phase = DuelPhase.Typing;
        }

        public void Type(char character)
        {
            if (Phase != DuelPhase.Typing || char.IsControl(character) || Entry.Length >= 32) return;
            Entry += char.ToUpperInvariant(character);
            NeedsCorrection = false;
        }

        public void Backspace()
        {
            if (Phase != DuelPhase.Typing || Entry.Length == 0) return;
            Entry = Entry.Substring(0, Entry.Length - 1);
            NeedsCorrection = false;
        }

        public void Submit()
        {
            if (Phase != DuelPhase.Typing) return;
            if (string.Equals(Entry, Target, StringComparison.Ordinal)) Award(true);
            else NeedsCorrection = true;
        }

        public void Advance(float seconds)
        {
            if (Phase == DuelPhase.Typing)
            {
                Remaining = Mathf.Max(0f, Remaining - seconds);
                if (Remaining == 0f) Award(false);
            }
            else if (Phase == DuelPhase.RoundResult)
            {
                resultRemaining -= seconds;
                if (resultRemaining <= 0f) NextRound();
            }
        }

        private void Award(bool white)
        {
            WhiteWonRound = white;
            if (white) WhiteStars++;
            else BlackStars++;
            Phase = Math.Max(WhiteStars, BlackStars) == WinningScore ? DuelPhase.Finished : DuelPhase.RoundResult;
            resultRemaining = ResultSeconds;
        }
    }
}
