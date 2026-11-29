using System;
using System.Diagnostics;

namespace CyberDuel.V4
{
    public sealed class DataTrainingSession : IOperationSession
    {
        private readonly DataReferee referee;
        private readonly RoundStart start;
        private readonly Func<long> clock;
        private readonly bool localGhost;
        private readonly Random random;
        private long botTurn;
        public OperationState State => referee.State;
        public bool IsTraining => true;

        public DataTrainingSession(bool ghost, bool expert, int? seed = null, Func<long> clock = null)
        {
            localGhost = ghost;
            int roundSeed = seed ?? Guid.NewGuid().GetHashCode();
            referee = new DataReferee(roundSeed, expert);
            random = new Random(roundSeed);
            start = new RoundStart(State, true, ghost);
            var watch = Stopwatch.StartNew();
            this.clock = clock ?? (() => watch.ElapsedMilliseconds);
            botTurn = ghost ? 4700 : expert ? 3000 : 5000;
        }

        public void Tick()
        {
            long now = start.Elapsed(clock());
            if (State.roundStage != RoundStage.Playing) return;
            while (botTurn <= now && State.phase != OperationPhase.Finished)
            {
                referee.Tick(botTurn);
                if (State.phase == OperationPhase.Finished) break;
                if (localGhost) Defend(); else Attack();
                botTurn += localGhost ? (State.expert ? 5000 : 6600) : (State.expert ? 3300 : 5300);
            }
            referee.Tick(now);
        }

        private void Defend()
        {
            var board = State.ForViewer(false).data;
            for (int slot = 0; slot < board.slots.Length; slot++)
            {
                int placed = board.slots[slot];
                bool correct = false;
                foreach (var fragment in board.fragments)
                    if (fragment.id == placed && fragment.trace == slot &&
                        DataReferee.Clue(fragment.bytes) == board.clues[slot])
                    {
                        correct = true;
                        break;
                    }
                if (correct) continue;
                foreach (var fragment in board.fragments)
                {
                    if (fragment.trace != slot || fragment.damaged ||
                        DataReferee.Clue(fragment.bytes) != board.clues[slot]) continue;
                    referee.Apply(false, new OperationIntent(OperationAction.DataPlace, fragment.id, slot), botTurn);
                    return;
                }
                foreach (var fragment in board.fragments)
                    if (fragment.trace == slot && fragment.damaged && fragment.repairAt == 0 &&
                        referee.Apply(false, new OperationIntent(OperationAction.DataRepair, fragment.id), botTurn))
                        return;
            }
            if (Array.IndexOf(board.slots, 0) < 0)
                referee.Apply(false, new OperationIntent(OperationAction.DataVerify), botTurn);
        }

        private void Attack()
        {
            var board = State.data;
            int choice = random.Next(State.expert ? 3 : 2);
            var action = choice == 0 ? OperationAction.DataDamage : choice == 1 ?
                OperationAction.DataDecoy : OperationAction.DataShuffle;
            if (State.expert && action != OperationAction.DataDecoy)
                foreach (int id in board.slots)
                    if (id != 0 && referee.Apply(true, new OperationIntent(action, id), botTurn)) return;
            var fragments = board.fragments;
            int offset = random.Next(fragments.Length);
            for (int i = 0; i < fragments.Length; i++)
                if (referee.Apply(true, new OperationIntent(action, fragments[(i + offset) % fragments.Length].id), botTurn))
                    return;
        }

        public void Send(OperationIntent intent)
        {
            long now = clock();
            if (!start.Accept(localGhost, intent, now)) return;
            Tick();
            referee.Apply(localGhost, intent, Math.Max(State.nowMs, start.Elapsed(now)));
        }

        public void Dispose() { }
    }
}
