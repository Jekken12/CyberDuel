using System;
using System.Collections.Generic;

namespace CyberDuel.V4
{
    public enum FirewallPayload { Basic, Corruption, Decoy, Legitimate, Intense }
    public enum FirewallClue { Signed, Open, Altered }
    public enum FirewallVerdict { Pending, Blocked, Damage, Legitimate, Harmless }

    [Serializable]
    public struct FirewallPacket
    {
        public int id, channel, payload;
        public FirewallClue clue;
        public FirewallVerdict verdict;
        public long sent, arrival, inspectEnd;
        // The inspector reveals this value only after its timer has elapsed.
        public int seal;
    }

    [Serializable]
    public sealed class FirewallState
    {
        public const int MaxActive = 6, MaxRecent = 3;
        public FirewallPacket[] traffic = Array.Empty<FirewallPacket>();
        public FirewallPacket[] recent = Array.Empty<FirewallPacket>();
        public int integrity, maxIntegrity, maxEnergy, sent, blocked, threatsThrough, allowed, falsePositives;
        public float energy;
        public long sendAfter;

        internal FirewallState ForDefender()
        {
            var copy = (FirewallState)MemberwiseClone();
            copy.traffic = Array.ConvertAll(traffic, HidePayload);
            copy.recent = Array.ConvertAll(recent, HidePayload);
            return copy;
        }

        private static FirewallPacket HidePayload(FirewallPacket packet)
        {
            packet.payload = -1;
            return packet;
        }
    }

    public sealed class FirewallRules
    {
        public const int Channels = 3, PerChannel = FirewallState.MaxActive / Channels;
        public static readonly FirewallRules Beginner = new(false);
        public static readonly FirewallRules Expert = new(true);
        public static FirewallRules For(bool expert) => expert ? Expert : Beginner;

        public readonly bool Advanced;
        public readonly int Duration, Integrity, Energy, Regen, FalsePositive, Cooldown, Inspection, BasicDamage;

        public FirewallRules(bool expert, int duration = 45000, int integrity = 100, int energy = 100,
            int basicDamage = 10)
        {
            Advanced = expert;
            Duration = duration;
            Integrity = integrity;
            Energy = energy;
            Regen = expert ? 8 : 10;
            FalsePositive = expert ? 8 : 5;
            Cooldown = expert ? 1050 : 1150;
            Inspection = expert ? 650 : 700;
            BasicDamage = basicDamage;
        }

        public bool Available(FirewallPayload payload) =>
            payload >= FirewallPayload.Basic && payload <= (Advanced ? FirewallPayload.Intense : FirewallPayload.Legitimate);

        public int Cost(FirewallPayload payload) => payload switch
        {
            FirewallPayload.Basic => 21, FirewallPayload.Corruption => 30,
            FirewallPayload.Decoy => 10, FirewallPayload.Legitimate => 8,
            FirewallPayload.Intense => 43, _ => int.MaxValue
        };

        public int Travel(FirewallPayload payload) => (payload switch
        {
            FirewallPayload.Basic => 5700, FirewallPayload.Corruption => 6600,
            FirewallPayload.Decoy => 5000, FirewallPayload.Legitimate => 5200, _ => 4600
        }) - (Advanced ? 1400 : 0);

        public int Damage(FirewallPayload payload) => payload switch
        {
            FirewallPayload.Basic => BasicDamage, FirewallPayload.Corruption => 17,
            FirewallPayload.Intense => 27, _ => 0
        };
    }

    public sealed class FirewallReferee : IOperationReferee
    {
        public OperationState State { get; }
        private readonly FirewallRules rules;
        private readonly List<FirewallPacket> traffic = new(FirewallState.MaxActive);
        private readonly List<FirewallPacket> recent = new(FirewallState.MaxRecent);
        private FirewallState Data => State.firewall;

        public FirewallReferee(int seed, bool expert, FirewallRules rules = null)
        {
            this.rules = rules ?? FirewallRules.For(expert);
            State = new OperationState
            {
                seed = seed, expert = expert, kind = OperationKind.Firewall, deadlineMs = this.rules.Duration,
                firewall = new FirewallState
                {
                    integrity = this.rules.Integrity, maxIntegrity = this.rules.Integrity,
                    energy = this.rules.Energy, maxEnergy = this.rules.Energy
                }
            };
        }

        public void Tick(long elapsedMs)
        {
            if (State.phase == OperationPhase.Finished) return;
            long now = Math.Min(State.deadlineMs, Math.Max(State.nowMs, elapsedMs));
            bool changed = false;
            // Resolve all events up to the requested time in order of arrival, even after a slow frame.
            while (true)
            {
                int next = -1;
                long earliest = State.deadlineMs;
                for (int i = 0; i < traffic.Count; i++)
                    if (traffic[i].arrival <= now && traffic[i].arrival < earliest)
                    {
                        next = i;
                        earliest = traffic[i].arrival;
                    }
                if (next < 0) break;
                Advance(earliest);
                Resolve(next, false);
                changed = true;
                if (State.phase == OperationPhase.Finished) break;
            }
            if (State.phase != OperationPhase.Finished)
            {
                Advance(now);
                if (now >= State.deadlineMs) Finish(false, OperationOutcome.ServerSurvived);
                for (int i = 0; i < traffic.Count; i++)
                {
                    var packet = traffic[i];
                    if (packet.inspectEnd == 0 || packet.inspectEnd > now || packet.seal != 0) continue;
                    var payload = (FirewallPayload)packet.payload;
                    packet.seal = payload == FirewallPayload.Legitimate ? 1 : payload == FirewallPayload.Decoy ? 2 : 3;
                    traffic[i] = packet;
                    changed = true;
                }
            }
            if (changed) SyncTraffic();
        }

        private void Advance(long now)
        {
            Data.energy = Math.Min(rules.Energy, Data.energy + rules.Regen * (now - State.nowMs) / 1000f);
            State.nowMs = now;
        }

        public bool Apply(bool ghost, OperationIntent intent, long elapsedMs)
        {
            Tick(elapsedMs);
            if (State.phase == OperationPhase.Finished) return false;
            if (intent.action == OperationAction.Concede)
            {
                Finish(!ghost, OperationOutcome.Conceded);
                return true;
            }
            if (ghost) return intent.action == OperationAction.FirewallSend &&
                Send((FirewallPayload)intent.value, intent.channel);
            if (intent.action != OperationAction.FirewallInspect && intent.action != OperationAction.FirewallAllow &&
                intent.action != OperationAction.FirewallBlock) return false;

            int index = traffic.FindIndex(packet => packet.id == intent.value);
            if (index < 0) return false;
            var target = traffic[index];
            if (target.inspectEnd > State.nowMs) return false;
            if (intent.action == OperationAction.FirewallInspect)
            {
                if (target.inspectEnd != 0 || State.nowMs + rules.Inspection >= target.arrival) return false;
                target.inspectEnd = State.nowMs + rules.Inspection;
                traffic[index] = target;
            }
            else Resolve(index, intent.action == OperationAction.FirewallBlock);
            SyncTraffic();
            return true;
        }

        private bool Send(FirewallPayload payload, int channel)
        {
            if (!rules.Available(payload) || channel < 0 || channel >= FirewallRules.Channels ||
                State.nowMs < Data.sendAfter || Data.energy < rules.Cost(payload)) return false;
            int queued = 0;
            foreach (var packet in traffic)
                if (packet.channel == channel) queued++;
            if (queued >= FirewallRules.PerChannel) return false;

            Data.energy -= rules.Cost(payload);
            Data.sendAfter = State.nowMs + rules.Cooldown;
            int id = ++Data.sent;
            uint variant = unchecked((uint)(State.seed + id * 17)) % 4;
            FirewallClue clue = payload switch
            {
                FirewallPayload.Legitimate => rules.Advanced && variant == 0 ? FirewallClue.Open : FirewallClue.Signed,
                FirewallPayload.Decoy => variant == 0 ? FirewallClue.Altered : FirewallClue.Open,
                FirewallPayload.Basic when rules.Advanced && variant != 0 => FirewallClue.Open,
                FirewallPayload.Intense when variant == 1 => FirewallClue.Open,
                _ => FirewallClue.Altered
            };
            traffic.Add(new FirewallPacket
            {
                id = id, payload = (int)payload, channel = channel, clue = clue, sent = State.nowMs,
                arrival = State.nowMs + rules.Travel(payload)
            });
            SyncTraffic();
            return true;
        }

        private void Resolve(int index, bool block)
        {
            var packet = traffic[index];
            traffic.RemoveAt(index);
            var payload = (FirewallPayload)packet.payload;
            if (block)
            {
                packet.verdict = FirewallVerdict.Blocked;
                Data.blocked++;
                if (payload == FirewallPayload.Legitimate)
                {
                    Data.falsePositives++;
                    Damage(rules.FalsePositive);
                }
            }
            else if (rules.Damage(payload) != 0)
            {
                packet.verdict = FirewallVerdict.Damage;
                Data.threatsThrough++;
                Damage(rules.Damage(payload));
            }
            else if (payload == FirewallPayload.Legitimate)
            {
                packet.verdict = FirewallVerdict.Legitimate;
                Data.allowed++;
            }
            else packet.verdict = FirewallVerdict.Harmless;
            recent.Insert(0, packet);
            if (recent.Count > FirewallState.MaxRecent) recent.RemoveAt(FirewallState.MaxRecent);
        }

        private void Damage(int amount)
        {
            Data.integrity = Math.Max(0, Data.integrity - amount);
            if (Data.integrity == 0) Finish(true, OperationOutcome.ServerDown);
        }

        private void SyncTraffic()
        {
            State.firewall.traffic = traffic.ToArray();
            State.firewall.recent = recent.ToArray();
        }

        public void Disconnect(bool ghost, long elapsedMs)
        {
            Tick(elapsedMs);
            if (State.phase != OperationPhase.Finished) Finish(!ghost, OperationOutcome.Disconnected);
        }

        private void Finish(bool ghost, OperationOutcome outcome)
        {
            State.phase = OperationPhase.Finished;
            State.ghostWon = ghost;
            State.outcome = outcome;
        }
    }
}
