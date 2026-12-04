using System;
using System.Diagnostics;

namespace CyberDuel.V4
{
    // The room drives time even when the operator minimizes the window.
    public sealed class NetworkOperation : IOperationSession
    {
        private readonly bool localGhost;
        private readonly IOperationReferee referee;
        private readonly DeliveryManifest manifest;
        private readonly Stopwatch clock;
        private readonly RoundStart start;
        private readonly Action<OperationIntent> publishIntent;
        private readonly Action release;
        private OperationState replica;
        private bool released;

        public OperationState State => referee?.State ?? replica;
        public bool IsTraining => false;

        private NetworkOperation(bool ghost, IOperationReferee authority, OperationState initial,
            Action<OperationIntent> send, Action onRelease, bool briefing = false)
        {
            localGhost = ghost;
            referee = authority;
            replica = initial;
            manifest = (authority as MalwareReferee)?.Manifest;
            if (initial?.kind == OperationKind.Delivery)
                manifest = new DeliveryManifest(initial.seed, initial.expert);
            publishIntent = send;
            release = onRelease;
            if (authority != null)
            {
                start = new RoundStart(authority.State, briefing);
                clock = Stopwatch.StartNew();
            }
        }

        public static NetworkOperation Host(bool ghost, bool expert, int seed, Action onRelease,
            bool ghostCharge = false, bool aegisCharge = false, bool briefing = false,
            OperationKind kind = OperationKind.Delivery)
        {
            IOperationReferee referee = kind switch
            {
                OperationKind.Delivery => new MalwareReferee(seed, expert, ghostCharge, aegisCharge),
                OperationKind.Firewall => new FirewallReferee(seed, expert),
                OperationKind.Data => new DataReferee(seed, expert),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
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
            if (next.kind != replica.kind || next.expert != replica.expert || next.nowMs < replica.nowMs ||
                next.briefingClockMs < replica.briefingClockMs ||
                replica.phase == OperationPhase.Finished || !CanDisplay(next)) return;
            replica = next;
        }

        private bool CanDisplay(OperationState state)
        {
            if (!Enum.IsDefined(typeof(OperationPhase), state.phase) || !Enum.IsDefined(typeof(OperationOutcome), state.outcome) ||
                !Enum.IsDefined(typeof(RoundStage), state.roundStage) || state.briefingClockMs < 0 ||
                state.briefingEndsMs < state.briefingClockMs || state.briefingEndsMs > 13000 ||
                state.deadlineMs < 1 || state.deadlineMs > 3600000 || state.nowMs < 0 ||
                state.arrivalMs < 0 || state.arrivalMs > state.deadlineMs + MalwareReferee.TransferMs ||
                state.nowMs > state.deadlineMs + MalwareReferee.TransferMs)
                return false;

            if (state.kind == OperationKind.Firewall) return ValidFirewall(state);
            if (state.kind == OperationKind.Data) return ValidData(state);
            if (manifest == null || state.slots == null || state.slots.Length != manifest.Order.Length ||
                state.entry == null || state.entry.Length > 48 || state.commandsDone < 0 ||
                state.commandsDone > manifest.Commands.Length ||
                (state.commandsDone == manifest.Commands.Length && state.phase != OperationPhase.Finished))
                return false;

            foreach (int slot in state.slots)
                if (slot < -1 || slot >= manifest.Files.Length) return false;
            foreach (char character in state.entry)
                if (character < 32 || character > 126) return false;
            return state.typed >= 0 && state.typed <= 1000000 && state.errors >= 0 && state.errors <= state.typed;
        }

        private static bool ValidFirewall(OperationState state)
        {
            var data = state.firewall;
            if (data == null || data.traffic == null || data.recent == null ||
                data.traffic.Length > FirewallState.MaxActive || data.recent.Length > FirewallState.MaxRecent ||
                state.nowMs > state.deadlineMs || data.maxIntegrity <= 0 || data.maxEnergy <= 0 ||
                data.integrity < 0 || data.integrity > data.maxIntegrity || !float.IsFinite(data.energy) ||
                data.energy < 0 || data.energy > data.maxEnergy || data.sent < 0) return false;
            foreach (var packet in data.traffic)
                if (!ValidPacket(packet, data.sent) || packet.verdict != FirewallVerdict.Pending) return false;
            foreach (var packet in data.recent)
                if (!ValidPacket(packet, data.sent) || packet.verdict == FirewallVerdict.Pending) return false;
            return true;
        }

        private static bool ValidPacket(FirewallPacket packet, int sent) =>
            packet.id > 0 && packet.id <= sent && packet.channel >= 0 && packet.channel < FirewallRules.Channels &&
            packet.payload >= -1 && packet.payload <= (int)FirewallPayload.Intense &&
            packet.sent >= 0 && packet.arrival > packet.sent && packet.seal >= 0 && packet.seal <= 3 &&
            Enum.IsDefined(typeof(FirewallClue), packet.clue) && Enum.IsDefined(typeof(FirewallVerdict), packet.verdict);

        private static bool ValidData(OperationState state)
        {
            var board = state.data;
            int count = DataRules.For(state.expert).Slots;
            if (board?.fragments == null || board.slots?.Length != count || board.clues?.Length != count ||
                board.fragments.Length < count || board.fragments.Length > DataRules.MaxFragments ||
                !float.IsFinite(board.energy) || board.energy < 0 || board.energy > DataRules.MaxEnergy ||
                state.nowMs > state.deadlineMs || board.mistakes < 0 || board.attempts < board.mistakes ||
                !ValidHash(board.originalHash) || board.rebuiltHash == null ||
                (board.attempts == 0 ? board.rebuiltHash.Length != 0 : !ValidHash(board.rebuiltHash))) return false;
            int visibleIds = 0;
            foreach (var fragment in board.fragments)
            {
                if (fragment.id <= 0 || fragment.id > DataRules.MaxFragments || fragment.trace < 0 || fragment.trace >= count ||
                    fragment.bytes?.Length != DataRules.BlockLength || fragment.repairAt < 0 || fragment.shieldUntil < 0) return false;
                foreach (char c in fragment.bytes)
                    if (!(c >= '2' && c <= '9') && !(c >= 'A' && c <= 'Z')) return false;
                int bit = 1 << fragment.id;
                if ((visibleIds & bit) != 0) return false;
                visibleIds |= bit;
            }
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                int id = board.slots[i];
                if (board.clues[i] < 0 || board.clues[i] >= 97 || id < 0 || id > DataRules.MaxFragments) return false;
                if (id == 0) continue;
                int bit = 1 << id;
                if ((visibleIds & bit) == 0 || (placed & bit) != 0) return false;
                placed |= bit;
            }
            return true;
        }

        private static bool ValidHash(string value)
        {
            if (value?.Length != 64) return false;
            foreach (char c in value)
                if (!(c >= '0' && c <= '9') && !(c >= 'A' && c <= 'F')) return false;
            return true;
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
