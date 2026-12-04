using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace CyberDuel.V4
{
    [Serializable]
    public struct DataFragment
    {
        public int id, trace;
        public string bytes;
        public bool decoy, damaged, damagedOnce, movedOnce, copiedOnce, shieldUsed;
        public long repairAt, shieldUntil;
    }

    [Serializable]
    public sealed class DataState
    {
        public DataFragment[] fragments;
        public int[] slots, clues;
        public string originalHash = "", rebuiltHash = "";
        public float energy;
        public long actionAt;
        public int attempts, mistakes, disruptions, revision;
        public bool verifiedCurrent;

        internal DataState ForDefender()
        {
            var copy = (DataState)MemberwiseClone();
            copy.fragments = Array.ConvertAll(fragments, fragment =>
            {
                fragment.decoy = false;
                return fragment;
            });
            return copy;
        }
    }

    public sealed class DataRules
    {
        public const int MaxEnergy = 100, BlockLength = 8, MaxSlots = 7, MaxFragments = 11;
        public const int DamageCost = 28, DecoyCost = 19, ShuffleCost = 24;
        public static readonly DataRules Beginner = new(false);
        public static readonly DataRules Expert = new(true);
        public static DataRules For(bool expert) => expert ? Expert : Beginner;
        public readonly int Duration, Penalty, Slots, Decoys, Regen, Repair, Shield, Cooldown;

        public DataRules(bool expert, int duration = 60000, int? penalty = null)
        {
            if (duration <= 0 || duration > 3600000) throw new ArgumentOutOfRangeException(nameof(duration));
            if (penalty < 0) throw new ArgumentOutOfRangeException(nameof(penalty));
            Duration = duration;
            Penalty = penalty ?? (expert ? 6000 : 4000);
            Slots = expert ? 7 : 5;
            Decoys = expert ? 4 : 3;
            Regen = expert ? 8 : 6;
            Repair = expert ? 2300 : 1600;
            Shield = expert ? 4500 : 6500;
            Cooldown = expert ? 1750 : 2100;
        }
    }

    public sealed class DataReferee : IOperationReferee
    {
        private const string Symbols = "23456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        public OperationState State { get; }
        private readonly DataRules rules;
        private readonly string[] backup;
        private readonly List<DataFragment> tray;
        private int nextId, decoys, checkedRevision = -1;
        private DataState Board => State.data;

        public DataReferee(int seed, bool expert, DataRules rules = null)
        {
            this.rules = rules ?? DataRules.For(expert);
            var random = new Random(seed);
            backup = new string[this.rules.Slots];
            var content = new char[DataRules.BlockLength];
            for (int i = 0; i < backup.Length; i++)
            {
                for (int j = 0; j < content.Length; j++) content[j] = Symbols[random.Next(Symbols.Length)];
                backup[i] = new string(content);
            }
            State = new OperationState
            {
                seed = seed, expert = expert, kind = OperationKind.Data, deadlineMs = this.rules.Duration,
                data = new DataState
                {
                    slots = new int[backup.Length], clues = Array.ConvertAll(backup, Clue),
                    originalHash = Hash(string.Concat(backup)), energy = DataRules.MaxEnergy
                }
            };
            tray = new List<DataFragment>(DataRules.MaxFragments);
            for (int i = 0; i < backup.Length; i++)
                tray.Add(new DataFragment { trace = i, bytes = backup[i] });
            if (expert)
            {
                int i = random.Next(backup.Length);
                var damaged = tray[i];
                damaged.damaged = damaged.damagedOnce = true;
                damaged.bytes = Alter(damaged.bytes, i);
                tray[i] = damaged;
            }
            for (int i = 0; i < (expert ? 2 : 1); i++)
            {
                int trace = (i + random.Next(backup.Length)) % backup.Length;
                tray.Add(MakeDecoy(trace, i));
                decoys++;
            }
            for (int i = tray.Count - 1; i > 0; i--)
            {
                int swap = random.Next(i + 1);
                (tray[i], tray[swap]) = (tray[swap], tray[i]);
            }
            for (int i = 0; i < tray.Count; i++)
            {
                var fragment = tray[i];
                fragment.id = ++nextId;
                tray[i] = fragment;
            }
            Publish();
        }

        // A small visible clue for the puzzle. Only SHA-256 decides integrity.
        public static int Clue(string bytes)
        {
            int sum = 0;
            foreach (char c in bytes) sum += c;
            return sum % 97;
        }

        public static string Hash(string content)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.ASCII.GetBytes(content))).Replace("-", "");
        }

        private static string Alter(string bytes, int salt)
        {
            char[] chars = bytes.ToCharArray();
            int position = salt % chars.Length;
            chars[position] = Symbols[(Symbols.IndexOf(chars[position]) + 1) % Symbols.Length];
            return new string(chars);
        }

        private DataFragment MakeDecoy(int trace, int salt) =>
            new() { trace = trace, bytes = Alter(backup[trace], salt), decoy = true };

        public void Tick(long elapsedMs)
        {
            if (State.phase == OperationPhase.Finished) return;
            long now = Math.Min(State.deadlineMs, Math.Max(State.nowMs, elapsedMs));
            Board.energy = Math.Min(DataRules.MaxEnergy, Board.energy + rules.Regen * (now - State.nowMs) / 1000f);
            State.nowMs = now;
            if (now >= State.deadlineMs)
            {
                Finish(true, OperationOutcome.IntegrityTimedOut);
                return;
            }
            bool changed = false;
            for (int i = 0; i < tray.Count; i++)
            {
                var fragment = tray[i];
                if (fragment.repairAt == 0 || fragment.repairAt > now) continue;
                fragment.repairAt = 0;
                fragment.damaged = false;
                fragment.bytes = backup[fragment.trace];
                fragment.shieldUntil = Math.Max(fragment.shieldUntil, now + rules.Shield);
                tray[i] = fragment;
                changed = true;
            }
            if (changed) Publish();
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
            if (!ghost && intent.action == OperationAction.DataVerify) return Verify();
            int index = tray.FindIndex(fragment => fragment.id == intent.value);
            if (index < 0) return false;
            return ghost ? Disrupt(intent.action, index) : Recover(intent, index);
        }

        private bool Disrupt(OperationAction action, int index)
        {
            var target = tray[index];
            if (target.decoy || target.damaged || target.shieldUntil > State.nowMs || Board.actionAt > State.nowMs)
                return false;
            int cost = action switch
            {
                OperationAction.DataDamage when !target.damagedOnce => DataRules.DamageCost,
                OperationAction.DataDecoy when !target.copiedOnce && decoys < rules.Decoys => DataRules.DecoyCost,
                OperationAction.DataShuffle when !target.movedOnce => DataRules.ShuffleCost,
                _ => int.MaxValue
            };
            if (Board.energy < cost) return false;
            Board.energy -= cost;
            Board.actionAt = State.nowMs + rules.Cooldown;
            Board.disruptions++;
            if (action == OperationAction.DataDamage)
            {
                target.damaged = target.damagedOnce = true;
                target.bytes = Alter(target.bytes, target.id);
                Remove(target.id);
            }
            else if (action == OperationAction.DataDecoy)
            {
                target.copiedOnce = true;
                var decoy = MakeDecoy(target.trace, nextId);
                decoy.id = ++nextId;
                tray.Add(decoy);
                decoys++;
            }
            else
            {
                target.movedOnce = true;
                Remove(target.id);
                tray.RemoveAt(index);
                tray.Insert((index + tray.Count / 2) % tray.Count, target);
                Publish();
                return true;
            }
            tray[index] = target;
            Publish();
            return true;
        }

        private bool Recover(OperationIntent intent, int index)
        {
            var target = tray[index];
            switch (intent.action)
            {
                case OperationAction.DataRepair:
                    if (!target.damaged || target.repairAt != 0) return false;
                    target.repairAt = State.nowMs + rules.Repair;
                    break;
                case OperationAction.DataShield:
                    if (target.damaged || target.shieldUsed || target.shieldUntil > State.nowMs ||
                        Array.IndexOf(Board.slots, target.id) < 0) return false;
                    target.shieldUsed = true;
                    target.shieldUntil = State.nowMs + rules.Shield;
                    break;
                case OperationAction.DataPlace:
                    if (target.damaged || intent.channel < 0 || intent.channel >= Board.slots.Length) return false;
                    int from = Array.IndexOf(Board.slots, target.id);
                    if (from == intent.channel) return false;
                    if (from >= 0) Board.slots[from] = Board.slots[intent.channel];
                    Board.slots[intent.channel] = target.id;
                    ChangedAssembly();
                    return true;
                case OperationAction.DataRemove:
                    return Remove(target.id);
                default:
                    return false;
            }
            tray[index] = target;
            Publish();
            return true;
        }

        private bool Remove(int id)
        {
            int slot = Array.IndexOf(Board.slots, id);
            if (slot < 0) return false;
            Board.slots[slot] = 0;
            ChangedAssembly();
            return true;
        }

        private void ChangedAssembly()
        {
            Board.revision++;
            Board.verifiedCurrent = false;
        }

        private bool Verify()
        {
            if (checkedRevision == Board.revision || Array.IndexOf(Board.slots, 0) >= 0) return false;
            var reconstructed = new StringBuilder(Board.slots.Length * DataRules.BlockLength);
            foreach (int id in Board.slots) reconstructed.Append(tray.Find(fragment => fragment.id == id).bytes);
            checkedRevision = Board.revision;
            Board.attempts++;
            Board.rebuiltHash = Hash(reconstructed.ToString());
            Board.verifiedCurrent = true;
            if (string.Equals(Board.rebuiltHash, Board.originalHash, StringComparison.Ordinal))
                Finish(false, OperationOutcome.IntegrityRestored);
            else
            {
                Board.mistakes++;
                State.deadlineMs = Math.Max(State.nowMs, State.deadlineMs - rules.Penalty);
                if (State.deadlineMs == State.nowMs) Finish(true, OperationOutcome.IntegrityTimedOut);
            }
            return true;
        }

        private void Publish() => Board.fragments = tray.ToArray();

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
