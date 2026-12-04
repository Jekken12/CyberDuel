using System;
using System.Diagnostics;

namespace CyberDuel.V4
{
    public sealed class FirewallTrainingSession : IOperationSession
    {
        private readonly FirewallReferee referee;
        private readonly RoundStart start;
        private readonly Func<long> clock;
        private readonly bool localGhost;
        private readonly Random random;
        private long botTurn = 1100;
        public OperationState State => referee.State;
        public bool IsTraining => true;

        public FirewallTrainingSession(bool ghost, bool expert, int? seed = null, Func<long> clock = null)
        {
            localGhost = ghost;
            int roundSeed = seed ?? Guid.NewGuid().GetHashCode();
            referee = new FirewallReferee(roundSeed, expert);
            random = new Random(roundSeed);
            start = new RoundStart(State, true, ghost);
            var watch = Stopwatch.StartNew();
            this.clock = clock ?? (() => watch.ElapsedMilliseconds);
        }

        public void Tick()
        {
            long now = start.Elapsed(clock());
            if (State.roundStage != RoundStage.Playing) return;
            while (botTurn <= now && State.phase != OperationPhase.Finished)
            {
                referee.Tick(botTurn);
                if (State.phase == OperationPhase.Finished) break;
                if (localGhost) Defend();
                else Attack();
                botTurn += localGhost ? (State.expert ? 450 : 750) : (State.expert ? 1250 : 2000);
            }
            referee.Tick(now);
        }

        private void Attack()
        {
            int choice = random.Next(100);
            var payload = choice < 35 ? FirewallPayload.Basic : choice < 57 ? FirewallPayload.Corruption :
                choice < (State.expert ? 77 : 68) ? FirewallPayload.Decoy :
                choice < 90 || !State.expert ? FirewallPayload.Legitimate : FirewallPayload.Intense;
            int lane = random.Next(FirewallRules.Channels);
            for (int i = 0; i < FirewallRules.Channels; i++)
                if (referee.Apply(true, new OperationIntent(OperationAction.FirewallSend, (int)payload,
                    (lane + i) % FirewallRules.Channels), botTurn)) return;
        }

        private void Defend()
        {
            // Deliberately make decisions using the same public clue and revealed seal as AEGIS.
            foreach (var packet in State.ForViewer(false).firewall.traffic)
            {
                if (botTurn - packet.sent < (State.expert ? 1150 : 2550) || packet.inspectEnd > botTurn) continue;
                if (packet.seal == 0 && packet.clue != FirewallClue.Signed && packet.inspectEnd == 0 &&
                    (packet.clue == FirewallClue.Open || State.expert) &&
                    referee.Apply(false, new OperationIntent(OperationAction.FirewallInspect, packet.id), botTurn))
                    return;
                bool block = packet.seal switch
                {
                    1 or 2 => false,
                    3 => true,
                    _ => packet.clue == FirewallClue.Altered
                };
                if (random.Next(100) < (State.expert ? 12 : 27)) block = !block;
                referee.Apply(false, new OperationIntent(block ? OperationAction.FirewallBlock :
                    OperationAction.FirewallAllow, packet.id), botTurn);
                return;
            }
        }

        public void Send(OperationIntent intent)
        {
            long time = clock();
            if (!start.Accept(localGhost, intent, time)) return;
            Tick();
            referee.Apply(localGhost, intent, Math.Max(State.nowMs, start.Elapsed(time)));
        }

        public void Dispose() { }
    }
}
