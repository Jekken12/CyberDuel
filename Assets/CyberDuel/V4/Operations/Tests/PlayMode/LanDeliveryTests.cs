using System;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CyberDuel.V4.Tests
{
    public sealed class LanDeliveryTests
    {
        [TestCase(false, 10000)]
        [TestCase(true, 5000)]
        public void TrainingKeepsTheTimerAndBotIdleUntilTheScheduledStart(bool expert, int duration)
        {
            long now = 0;
            using var session = new TrainingOperationSession(false, expert, seed: 7, clock: () => now, briefing: true);
            Assert.AreEqual(duration, session.State.briefingEndsMs);
            now = duration - 1;
            session.Send(new OperationIntent(OperationAction.Type, 'x'));
            Assert.AreEqual(0, session.State.typed);
            now = duration;
            session.Tick();
            Assert.AreEqual(RoundStage.Countdown, session.State.roundStage);
            now = duration + RoundStart.CountdownMs - 1;
            session.Tick();
            Assert.AreEqual(0, session.State.nowMs);
            Assert.AreEqual(-1, session.State.slots[0]);
            now += 2;
            session.Tick();
            Assert.AreEqual(RoundStage.Playing, session.State.roundStage);
            Assert.AreEqual(1, session.State.nowMs);
        }

        [UnityTest]
        public IEnumerator LoopbackEnforcesRolesAndReplicatesTransferAndAegisWin()
        {
            ushort port = FreePort();
            using var host = new NgoLanLobby();
            using var guest = new NgoLanLobby();
            using var extra = new NgoLanLobby();
            Assert.IsTrue(host.Host(false, true, "Líder", port), host.Status);
            Assert.IsTrue(extra.Join(false, "Mismo rol", "127.0.0.1", port), extra.Status);
            yield return Until(() => !extra.Active);
            StringAssert.Contains("facción contraria", extra.Status);

            Assert.IsTrue(guest.Join(true, "Rival", "127.0.0.1", port), guest.Status);
            yield return Until(() => host.BothPresent && guest.BothPresent);
            Assert.AreEqual("Rival", host.PeerAlias);
            Assert.AreEqual("Líder", guest.PeerAlias);
            Assert.IsTrue(guest.Expert);
            Assert.IsTrue(extra.Join(true, "Tercero", "127.0.0.1", port), extra.Status);
            yield return Until(() => !extra.Active);
            StringAssert.Contains("Sala llena", extra.Status);

            host.SetReady(true);
            yield return Until(() => guest.PeerReady);
            Assert.IsNull(host.Operation);
            guest.SetReady(true);
            yield return Until(() => guest.Operation != null);
            var authority = host.Operation;
            var replica = guest.Operation;
            Assert.AreEqual(RoundStage.Instructions, replica.State.roundStage);
            Assert.AreEqual(5000, replica.State.briefingEndsMs);
            authority.Send(new OperationIntent(OperationAction.Type, 'z'));
            replica.Send(new OperationIntent(OperationAction.InsertFile, 0));
            authority.Send(new OperationIntent(OperationAction.ReadyForRound));
            Assert.AreEqual(RoundStage.Instructions, authority.State.roundStage);
            replica.Send(new OperationIntent(OperationAction.ReadyForRound));
            yield return Until(() => replica.State.roundStage == RoundStage.Countdown);
            Assert.AreEqual(0, replica.State.nowMs);
            Assert.AreEqual(0, replica.State.typed);
            Assert.AreEqual(-1, replica.State.slots[0]);
            yield return Until(() => replica.State.roundStage == RoundStage.Playing);

            var manifest = new DeliveryManifest(replica.State.seed, replica.State.expert);
            foreach (int file in manifest.Order) replica.Send(new OperationIntent(OperationAction.InsertFile, file));
            replica.Send(new OperationIntent(OperationAction.SubmitPackage));
            yield return Until(() => replica.State.phase == OperationPhase.Transfer);
            Assert.AreEqual(authority.State.arrivalMs, replica.State.arrivalMs);
            Assert.That(replica.State.arrivalMs - replica.State.nowMs, Is.InRange(4500, 5000));
            authority.Send(new OperationIntent(OperationAction.Type, '~'));
            authority.Send(new OperationIntent(OperationAction.Backspace));
            foreach (string command in manifest.Commands)
            {
                foreach (char c in command) authority.Send(new OperationIntent(OperationAction.Type, c));
                authority.Send(new OperationIntent(OperationAction.SubmitDefense));
            }
            yield return Until(() => replica.State.phase == OperationPhase.Finished);
            Assert.AreEqual(OperationOutcome.DefenseReady, replica.State.outcome);
            Assert.AreEqual(authority.State.ghostWon, replica.State.ghostWon);
            Assert.IsFalse(replica.State.ghostWon);
            Assert.AreEqual(95, replica.State.Points);
            authority.Dispose();
            replica.Dispose();
            yield return Until(() => !host.Active && !guest.Active);

            IEnumerator Until(Func<bool> condition)
            {
                float stop = Time.realtimeSinceStartup + 7;
                while (!condition() && Time.realtimeSinceStartup < stop)
                {
                    host.Tick();
                    guest.Tick();
                    extra.Tick();
                    yield return null;
                }
                Assert.IsTrue(condition(), $"{host.Status} | {guest.Status} | {extra.Status}");
            }
        }

        private static ushort FreePort()
        {
            using var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            return (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
        }
    }
}
