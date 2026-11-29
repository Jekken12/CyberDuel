using System;

namespace CyberDuel.V4
{
    public enum OperationAction
    {
        InsertFile, RemoveFile, SubmitPackage, Type, Backspace, SubmitDefense,
        Jam, Counter, SwapSlots, Concede, ReadyForRound
    }

    [Serializable]
    public struct OperationIntent
    {
        public OperationAction action;
        public int value;

        public OperationIntent(OperationAction action, int value = 0)
        {
            this.action = action;
            this.value = value;
        }
    }

    public enum OperationPhase { Live, Transfer, Finished }
    public enum OperationOutcome { None, DefenseReady, PackageArrived, AttackTimedOut, Disconnected, Conceded }
    public enum RoundStage { Playing, Instructions, Countdown }

    // Wire state contains the referee's decisions. Only the host constructs or mutates it.
    [Serializable]
    public sealed class OperationState
    {
        public int seed;
        public bool expert;
        public long nowMs;
        public long deadlineMs;
        public long arrivalMs;
        public OperationPhase phase;
        public OperationOutcome outcome;
        public bool ghostWon;
        public RoundStage roundStage;
        public long briefingClockMs;
        public long briefingEndsMs;
        public bool ghostReady;
        public bool aegisReady;
        public int[] slots;
        public string entry = "";
        public int commandsDone;
        public int typed;
        public int errors;
        public int rejectedPackages;
        public int rejectedCommands;
        public bool ghostCharge;
        public bool aegisCharge;
        public long ghostNoiseUntil;
        public long aegisNoiseUntil;
        public int Points => 100 - errors * 5;
        public int Accuracy => typed == 0 ? 100 : (typed - errors) * 100 / typed;
    }

    public interface IOperationSession : IDisposable
    {
        OperationState State { get; }
        bool IsTraining { get; }
        void Send(OperationIntent intent);
        void Tick();
    }
}
