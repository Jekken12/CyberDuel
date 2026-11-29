using System;
using System.Diagnostics;

namespace CyberDuel.V4
{
    // The practice partner submits exactly the same intents as a human peer.
    public sealed class TrainingOperationSession : IOperationSession
    {
        private readonly MalwareReferee referee;
        private readonly bool localGhost;
        private readonly Func<long> milliseconds;
        private readonly RoundStart start;
        private long nextBotMs;
        private int botSlot;
        public OperationState State => referee.State;
        public bool IsTraining => true;

        public TrainingOperationSession(bool ghost, bool expert, bool ghostCharge = false, bool aegisCharge = false,
            int? seed = null, Func<long> clock = null, bool briefing = false)
        {
            localGhost = ghost;
            var watch = Stopwatch.StartNew();
            milliseconds = clock ?? (() => watch.ElapsedMilliseconds);
            referee = new MalwareReferee(seed ?? Guid.NewGuid().GetHashCode(), expert, ghostCharge, aegisCharge);
            start = new RoundStart(State, briefing, ghost);
            nextBotMs = ghost ? 2800 : expert ? 7000 : 13000;
        }

        public void Tick()
        {
            long now = start.Elapsed(milliseconds());
            if (State.roundStage != RoundStage.Playing) return;
            while (nextBotMs <= now && State.phase != OperationPhase.Finished)
            {
                if (localGhost) BotDefense();
                else BotPackage();
            }
            referee.Tick(now);
        }

        private void BotPackage()
        {
            if (botSlot < referee.Manifest.Order.Length)
                referee.Apply(true, new OperationIntent(OperationAction.InsertFile, referee.Manifest.Order[botSlot++]), nextBotMs);
            else
                referee.Apply(true, new OperationIntent(OperationAction.SubmitPackage), nextBotMs);
            nextBotMs += State.expert ? 5300 : 9000;
        }

        private void BotDefense()
        {
            string command = referee.Manifest.Commands[State.commandsDone];
            bool ready = State.entry.Length == command.Length;
            var intent = ready ? new OperationIntent(OperationAction.SubmitDefense)
                : new OperationIntent(OperationAction.Type, command[State.entry.Length]);
            referee.Apply(false, intent, nextBotMs);
            nextBotMs += ready ? 1100 : State.expert ? 400 : 790;
        }

        public void Send(OperationIntent intent)
        {
            long now = milliseconds();
            if (!start.Accept(localGhost, intent, now)) return;
            Tick();
            referee.Apply(localGhost, intent, Math.Max(State.nowMs, start.Elapsed(now)));
        }

        public void Dispose() { }
    }
}
