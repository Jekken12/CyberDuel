using NUnit.Framework;

namespace CyberDuel.V4.Tests
{
    public sealed class FirewallRefereeTests
    {
        private static OperationIntent Send(FirewallPayload payload, int channel = 0) =>
            new(OperationAction.FirewallSend, (int)payload, channel);
        private static OperationIntent On(OperationAction action, int id) => new(action, id);

        [Test]
        public void ValidatesEnergyRateRoutesAndSender()
        {
            var r = new FirewallReferee(5, false);
            Assert.IsFalse(r.Apply(false, Send(FirewallPayload.Basic), 0));
            Assert.IsFalse(r.Apply(true, Send(FirewallPayload.Intense), 0));
            Assert.IsFalse(r.Apply(true, Send(FirewallPayload.Basic, -1), 0));
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Basic), 0));
            Assert.That(r.State.firewall.energy, Is.EqualTo(79));
            Assert.IsFalse(r.Apply(true, Send(FirewallPayload.Basic, 1), 100));
            r.Tick(1000);
            Assert.That(r.State.firewall.energy, Is.EqualTo(89).Within(.01));
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Corruption), 1150));
            Assert.IsFalse(r.Apply(true, Send(FirewallPayload.Basic), 2300));
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Corruption, 1), 2300));
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Corruption, 2), 3450));
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Corruption, 2), 4600));
            Assert.IsFalse(r.Apply(true, Send(FirewallPayload.Basic, 1), 5750));
            Assert.That(r.State.firewall.sent, Is.EqualTo(5));
        }

        [Test]
        public void InspectAndClassificationAffectOnlyExistingPacketsOnce()
        {
            var r = new FirewallReferee(5, false);
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Legitimate), 0));
            Assert.IsFalse(r.Apply(true, On(OperationAction.FirewallBlock, 1), 100));
            Assert.IsFalse(r.Apply(false, On(OperationAction.FirewallBlock, 999), 100));
            Assert.That(r.State.ForViewer(false).firewall.traffic[0].payload, Is.EqualTo(-1));
            Assert.IsTrue(r.Apply(false, On(OperationAction.FirewallInspect, 1), 100));
            Assert.IsFalse(r.Apply(false, On(OperationAction.FirewallBlock, 1), 700));
            r.Tick(800);
            Assert.That(r.State.firewall.traffic[0].seal, Is.EqualTo(1));
            Assert.IsTrue(r.Apply(false, On(OperationAction.FirewallBlock, 1), 800));
            Assert.IsFalse(r.Apply(false, On(OperationAction.FirewallBlock, 1), 801));
            Assert.That(r.State.firewall.falsePositives, Is.EqualTo(1));
            Assert.That(r.State.firewall.integrity, Is.EqualTo(95));

            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Basic, 1), 1200));
            long arrival = r.State.firewall.traffic[0].arrival;
            Assert.IsFalse(r.Apply(false, On(OperationAction.FirewallBlock, 2), arrival));
            Assert.That(r.State.firewall.integrity, Is.EqualTo(85));
            Assert.That(r.State.firewall.threatsThrough, Is.EqualTo(1));
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Legitimate, 2), arrival));
            Assert.IsTrue(r.Apply(false, On(OperationAction.FirewallAllow, 3), arrival + 1));
            Assert.That(r.State.firewall.allowed, Is.EqualTo(1));
        }

        [Test]
        public void ResultsAreFinalAndEachRoundRestartsFresh()
        {
            var rules = new FirewallRules(false, integrity: 10);
            var r = new FirewallReferee(5, false, rules);
            Assert.IsTrue(r.Apply(true, Send(FirewallPayload.Basic), 0));
            r.Tick(8000);
            Assert.That(r.State.nowMs, Is.EqualTo(5700));
            Assert.That(r.State.outcome, Is.EqualTo(OperationOutcome.ServerDown));
            Assert.IsTrue(r.State.ghostWon);
            r.Disconnect(true, 9000);
            Assert.IsFalse(r.Apply(true, Send(FirewallPayload.Basic), 9001));
            Assert.That(r.State.outcome, Is.EqualTo(OperationOutcome.ServerDown));

            var reset = new FirewallReferee(5, false, rules);
            Assert.That(reset.State.firewall.sent, Is.Zero);
            Assert.That(reset.State.firewall.integrity, Is.EqualTo(10));
            reset.Tick(45000);
            Assert.That(reset.State.outcome, Is.EqualTo(OperationOutcome.ServerSurvived));
            Assert.IsFalse(reset.State.ghostWon);
            Assert.IsFalse(reset.Apply(true, Send(FirewallPayload.Basic), 45000));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TrainingUsesBriefingAndAnOpponentWithDelayedActions(bool ghost)
        {
            long t = 0;
            using var session = new FirewallTrainingSession(ghost, ghost, 4, () => t);
            Assert.That(session.State.briefingEndsMs, Is.EqualTo(ghost ? 5000 : 10000));
            session.Send(Send(FirewallPayload.Basic));
            Assert.That(session.State.firewall.sent, Is.Zero);
            session.Send(new OperationIntent(OperationAction.ReadyForRound));
            Assert.That(session.State.roundStage, Is.EqualTo(RoundStage.Countdown));
            t = 3000;
            session.Tick();
            if (ghost) session.Send(Send(FirewallPayload.Corruption));
            Assert.That(session.State.firewall.sent, Is.EqualTo(ghost ? 1 : 0));
            t += 600;
            session.Tick();
            Assert.That(session.State.firewall.blocked, Is.Zero);
            Assert.That(session.State.firewall.sent, Is.EqualTo(ghost ? 1 : 0));
            t = 8000;
            session.Tick();
            if (ghost) Assert.That(session.State.firewall.recent, Has.Length.EqualTo(1));
            else Assert.That(session.State.firewall.sent, Is.GreaterThan(1));
        }
    }
}
