using NUnit.Framework;

namespace CyberDuel.V4.Tests
{
    public class NetworkOperationTests
    {
        [Test]
        public void HostAssignsPeerRoleAndKeepsTheAuthoritativeScore()
        {
            using var session = NetworkOperation.Host(false, false, 12, null);
            session.ApplyPeerIntent(new OperationIntent(OperationAction.Type, 'x'));
            Assert.AreEqual(0, session.State.typed);
            session.ApplyPeerIntent(new OperationIntent(OperationAction.InsertFile, 0));
            Assert.AreEqual(0, session.State.slots[0]);
            session.Send(new OperationIntent(OperationAction.SubmitPackage));
            Assert.AreEqual(0, session.State.rejectedPackages);
            session.ApplyHostSnapshot(new OperationState { seed = 12, errors = 9 });
            Assert.AreEqual(0, session.State.errors);
            session.PeerLeft();
            Assert.AreEqual(OperationOutcome.Disconnected, session.State.outcome);
            Assert.IsFalse(session.State.ghostWon);
        }

        [Test]
        public void ClientWaitsForAcknowledgedStateAndIgnoresObsoleteRounds()
        {
            var initial = new MalwareReferee(13, false).State;
            int messages = 0;
            int releases = 0;
            var client = NetworkOperation.Client(false, initial, _ => messages++, () => releases++);
            client.Send(new OperationIntent(OperationAction.Type, 's'));
            Assert.AreEqual(1, messages);
            Assert.AreEqual("", client.State.entry);
            var snapshot = new MalwareReferee(13, false).State;
            snapshot.entry = "s";
            snapshot.nowMs = 250;
            client.ApplyHostSnapshot(snapshot);
            client.ApplyHostSnapshot(initial);
            client.ApplyHostSnapshot(new OperationState { seed = 88, nowMs = 500 });
            var malformed = new MalwareReferee(13, false).State;
            malformed.nowMs = 300;
            malformed.slots[0] = 99;
            client.ApplyHostSnapshot(malformed);
            Assert.AreSame(snapshot, client.State);
            client.PeerLeft();
            Assert.AreEqual(OperationOutcome.None, client.State.outcome);
            client.Dispose();
            client.Dispose();
            client.Send(new OperationIntent(OperationAction.Type, 'x'));
            Assert.AreEqual(1, releases);
            Assert.AreEqual(1, messages);
        }
    }
}
