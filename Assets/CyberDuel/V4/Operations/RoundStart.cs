using System;

namespace CyberDuel.V4
{
    // Both modes use the same schedule. Only the authority advances it.
    public sealed class RoundStart
    {
        public const long CountdownMs = 3000;
        private readonly OperationState state;
        private long startMs;

        public RoundStart(OperationState state, bool enabled, bool? trainingGhost = null)
        {
            this.state = state;
            if (!enabled) return;
            state.roundStage = RoundStage.Instructions;
            state.briefingEndsMs = state.expert ? 5000 : 10000;
            state.aegisReady = trainingGhost == true;
            state.ghostReady = trainingGhost == false;
        }

        public long Elapsed(long now)
        {
            if (state.roundStage == RoundStage.Instructions && now >= state.briefingEndsMs)
                BeginCountdown(state.briefingEndsMs);
            if (state.roundStage == RoundStage.Countdown && now >= startMs)
                state.roundStage = RoundStage.Playing;
            state.briefingClockMs = Math.Min(now, startMs > 0 ? startMs : state.briefingEndsMs);
            return Math.Max(0, now - startMs);
        }

        public bool Accept(bool ghost, OperationIntent intent, long now)
        {
            // A packet received before the authority has opened play cannot be queued for later.
            bool wasPlaying = state.roundStage == RoundStage.Playing;
            Elapsed(now);
            if (intent.action != OperationAction.ReadyForRound) return wasPlaying;
            if (state.roundStage == RoundStage.Instructions)
            {
                if (ghost) state.ghostReady = true;
                else state.aegisReady = true;
                if (state.ghostReady && state.aegisReady) BeginCountdown(now);
            }
            return false;
        }

        private void BeginCountdown(long now)
        {
            startMs = now + CountdownMs;
            state.briefingEndsMs = startMs;
            state.roundStage = RoundStage.Countdown;
        }
    }
}
