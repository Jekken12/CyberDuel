using System;
using System.Linq;
using NUnit.Framework;

namespace CyberDuel.V4.Tests
{
    public sealed class DataRefereeTests
    {
        [Test]
        public void AssemblesAndChecksRealSha256WithWrongAndCorrectOrders()
        {
            Assert.AreEqual("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
                DataReferee.Hash("abc"));
            var game = new DataReferee(19, false);
            var board = game.State.data;
            var real = board.fragments.Where(item => !item.decoy).OrderBy(item => item.trace).ToArray();
            Assert.IsFalse(game.Apply(false, new OperationIntent(OperationAction.DataVerify), 1));
            for (int i = 0; i < real.Length; i++)
                Assert.IsTrue(game.Apply(false, Place(real[i].id, i), 1));
            Assert.IsTrue(game.Apply(false, Place(real[0].id, 1), 2));
            Assert.IsFalse(game.Apply(false, Place(real[0].id, 1), 2));
            Assert.IsTrue(game.Apply(false, new OperationIntent(OperationAction.DataVerify), 3));
            Assert.AreNotEqual(board.originalHash, board.rebuiltHash);
            Assert.AreEqual(DataReferee.Hash(real[1].bytes + real[0].bytes + string.Concat(real.Skip(2).Select(item => item.bytes))),
                board.rebuiltHash);
            Assert.AreEqual(56000, game.State.deadlineMs);
            Assert.AreEqual(1, board.mistakes);
            Assert.IsFalse(game.Apply(false, new OperationIntent(OperationAction.DataVerify), 4));
            Assert.IsTrue(game.Apply(false, Place(real[0].id, 0), 5));
            Assert.IsTrue(game.Apply(false, new OperationIntent(OperationAction.DataVerify), 6));
            Assert.AreEqual(board.originalHash, board.rebuiltHash);
            Assert.AreEqual(OperationOutcome.IntegrityRestored, game.State.outcome);
            Assert.IsFalse(game.State.ghostWon);
            Assert.IsFalse(game.Apply(false, new OperationIntent(OperationAction.DataVerify), 7));
            Assert.AreEqual(2, board.attempts);
        }

        [Test]
        public void DisruptionCostsEnergyAndRecoveryCannotBeRepeatedIndefinitely()
        {
            var game = new DataReferee(19, false);
            var board = game.State.data;
            var target = board.fragments.First(item => !item.decoy);
            Assert.IsFalse(game.Apply(false, new OperationIntent(OperationAction.DataDamage, target.id), 0));
            Assert.IsFalse(game.Apply(true, Place(target.id, 0), 0));
            Assert.IsTrue(game.Apply(false, Place(target.id, 0), 0));
            Assert.IsTrue(game.Apply(false, new OperationIntent(OperationAction.DataShield, target.id), 1));
            Assert.IsFalse(game.Apply(true, new OperationIntent(OperationAction.DataDamage, target.id), 100));
            Assert.IsTrue(game.Apply(true, new OperationIntent(OperationAction.DataDamage, target.id), 7000));
            Assert.AreEqual(72, board.energy);
            Assert.AreEqual(0, board.slots[0]);
            Assert.IsFalse(game.Apply(true, new OperationIntent(OperationAction.DataDecoy, target.id), 7001));
            Assert.IsTrue(game.Apply(false, new OperationIntent(OperationAction.DataRepair, target.id), 7001));
            Assert.IsFalse(game.Apply(false, new OperationIntent(OperationAction.DataRepair, target.id), 7002));
            game.Tick(9000);
            Assert.Greater(board.energy, 72);
            Assert.AreEqual(target.bytes, board.fragments.First(item => item.id == target.id).bytes);
            Assert.IsFalse(game.Apply(true, new OperationIntent(OperationAction.DataDamage, target.id), 17000));
            Assert.IsTrue(game.Apply(true, new OperationIntent(OperationAction.DataDecoy, target.id), 17000));
            var decoy = board.fragments.Last();
            Assert.AreEqual(target.trace, decoy.trace);
            Assert.AreNotEqual(DataReferee.Clue(target.bytes), DataReferee.Clue(decoy.bytes));
            Assert.IsFalse(game.State.ForViewer(false).data.fragments.Last().decoy);
            Assert.IsFalse(game.Apply(true, new OperationIntent(OperationAction.DataDecoy, target.id), 20000));
            Assert.IsTrue(game.Apply(true, new OperationIntent(OperationAction.DataShuffle, target.id), 20000));
            Assert.IsFalse(game.Apply(true, new OperationIntent(OperationAction.DataShuffle, target.id), 24000));
        }

        [Test]
        public void DeadlineAndCustomPenaltyCannotBeBypassed()
        {
            var game = new DataReferee(8, false, new DataRules(false, duration: 5000, penalty: 1000));
            var board = game.State.data;
            var order = board.fragments.Where(item => !item.decoy).OrderBy(item => item.trace).ToArray();
            for (int i = 0; i < order.Length; i++)
                Assert.IsTrue(game.Apply(false, Place(order[i].id, (i + 1) % order.Length), 1));
            Assert.IsTrue(game.Apply(false, new OperationIntent(OperationAction.DataVerify), 4000));
            Assert.AreEqual(OperationOutcome.IntegrityTimedOut, game.State.outcome);
            Assert.IsTrue(game.State.ghostWon);
            Assert.IsFalse(game.Apply(false, new OperationIntent(OperationAction.DataVerify), 5000));

            var expired = new DataReferee(8, false, new DataRules(false, duration: 5000));
            foreach (var item in expired.State.data.fragments.Where(item => !item.decoy))
                Assert.IsTrue(expired.Apply(false, Place(item.id, item.trace), 4999));
            Assert.IsFalse(expired.Apply(false, new OperationIntent(OperationAction.DataVerify), 5000));
            Assert.AreEqual(OperationOutcome.IntegrityTimedOut, expired.State.outcome);
            Assert.IsTrue(expired.State.ghostWon);
            Assert.AreEqual(0, expired.State.data.attempts);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TrainingUsesBriefingAndAnActiveOpponent(bool ghost)
        {
            long now = 0;
            using var session = new DataTrainingSession(ghost, ghost, 19, () => now);
            var state = session.State;
            Assert.AreEqual(ghost ? 5000 : 10000, state.briefingEndsMs);
            session.Send(new OperationIntent(OperationAction.ReadyForRound));
            Assert.AreEqual(RoundStage.Countdown, state.roundStage);
            now = 2900; session.Tick();
            Assert.AreEqual(0, state.nowMs);
            now = 15000; session.Tick();
            Assert.AreEqual(RoundStage.Playing, state.roundStage);
            if (ghost) Assert.IsTrue(Array.Exists(state.data.slots, value => value != 0));
            else Assert.Greater(state.data.disruptions, 0);
        }

        private static OperationIntent Place(int id, int slot) => new(OperationAction.DataPlace, id, slot);
    }
}
