using System;
using System.Diagnostics;

namespace CyberDuel.V4
{
    // The room drives time even when the operator minimizes the window.
    public sealed class NetworkOperation : IOperationSession
    {
        private readonly bool localGhost;
        private readonly MalwareReferee referee;
        private readonly DeliveryManifest manifest;
        private readonly Stopwatch clock;
        private readonly RoundStart start;
        private readonly Action<OperationIntent> publishIntent;
        private readonly Action release;
        private OperationState replica;
        private bool released;

        public OperationState State => referee?.State ?? replica;
        public bool IsTraining => false;

        private NetworkOperation(bool ghost, MalwareReferee authority, OperationState initial,
            Action<OperationIntent> send, Action onRelease, bool briefing = false)
        {
            localGhost = ghost;
            referee = authority;
            replica = initial;
            manifest = authority?.Manifest ?? new DeliveryManifest(initial.seed, initial.expert);
            publishIntent = send;
            release = onRelease;
            if (authority != null)
            {
                start = new RoundStart(authority.State, briefing);
                clock = Stopwatch.StartNew();
            }
        }

        public static NetworkOperation Host(bool ghost, bool expert, int seed, Action onRelease,
            bool ghostCharge = false, bool aegisCharge = false, bool briefing = false)
        {
            var referee = new MalwareReferee(seed, expert, ghostCharge, aegisCharge);
            return new NetworkOperation(ghost, referee, null, null, onRelease, briefing);
        }

        public static NetworkOperation Client(bool ghost, OperationState initial,
            Action<OperationIntent> send, Action onRelease)
        {
            if (initial == null || send == null) throw new ArgumentNullException();
            var session = new NetworkOperation(ghost, null, initial, send, onRelease);
            if (!session.CanDisplay(initial)) throw new ArgumentException("Estado inicial de operación inválido.");
            return session;
        }

        public void Send(OperationIntent intent)
        {
            if (released || State.phase == OperationPhase.Finished) return;
            if (referee != null) Apply(localGhost, intent);
            else if ((State.roundStage == RoundStage.Playing && intent.action != OperationAction.ReadyForRound) ||
                (State.roundStage == RoundStage.Instructions && intent.action == OperationAction.ReadyForRound))
                publishIntent(intent);
        }

        public void ApplyPeerIntent(OperationIntent intent)
        {
            if (!released && referee != null) Apply(!localGhost, intent);
        }

        private void Apply(bool ghost, OperationIntent intent)
        {
            if (State.phase == OperationPhase.Finished) return;
            long now = clock.ElapsedMilliseconds;
            if (start.Accept(ghost, intent, now)) referee.Apply(ghost, intent, start.Elapsed(now));
        }

        public void ApplyHostSnapshot(OperationState next)
        {
            if (released || referee != null || next == null || next.seed != replica.seed) return;
            if (next.expert != replica.expert || next.nowMs < replica.nowMs || next.briefingClockMs < replica.briefingClockMs ||
                replica.phase == OperationPhase.Finished || !CanDisplay(next)) return;
            replica = next;
        }

        private bool CanDisplay(OperationState state)
        {
            if (state.slots == null || state.slots.Length != manifest.Order.Length ||
                state.entry == null || state.entry.Length > 48 || state.commandsDone < 0 ||
                state.commandsDone > manifest.Commands.Length ||
                (state.commandsDone == manifest.Commands.Length && state.phase != OperationPhase.Finished))
                return false;

            if (!Enum.IsDefined(typeof(OperationPhase), state.phase) || !Enum.IsDefined(typeof(OperationOutcome), state.outcome) ||
                !Enum.IsDefined(typeof(RoundStage), state.roundStage) || state.briefingClockMs < 0 ||
                state.briefingEndsMs < state.briefingClockMs || state.briefingEndsMs > 13000 ||
                state.deadlineMs < 1 || state.deadlineMs > 3600000 || state.nowMs < 0 ||
                state.arrivalMs < 0 || state.arrivalMs > state.deadlineMs + MalwareReferee.TransferMs ||
                state.nowMs > state.deadlineMs + MalwareReferee.TransferMs)
                return false;

            foreach (int slot in state.slots)
                if (slot < -1 || slot >= manifest.Files.Length) return false;
            foreach (char character in state.entry)
                if (character < 32 || character > 126) return false;
            return state.typed >= 0 && state.typed <= 1000000 && state.errors >= 0 && state.errors <= state.typed;
        }

        public void PeerLeft()
        {
            if (!released && referee != null) referee.Disconnect(!localGhost, start.Elapsed(clock.ElapsedMilliseconds));
        }

        public void Tick()
        {
            if (released || referee == null || State.phase == OperationPhase.Finished) return;
            long now = start.Elapsed(clock.ElapsedMilliseconds);
            if (State.roundStage == RoundStage.Playing) referee.Tick(now);
        }

        public void Dispose()
        {
            if (released) return;
            released = true;
            clock?.Stop();
            release?.Invoke();
        }
    }
}
