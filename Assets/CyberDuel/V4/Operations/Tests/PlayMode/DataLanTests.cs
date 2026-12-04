using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CyberDuel.V4.Tests
{
    public sealed class DataLanTests
    {
        [UnityTest]
        public IEnumerator HostPublishesAttacksAndBothSidesGetTheSameHashes()
        {
            ushort port;
            using (var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            using var host = new NgoLanLobby();
            using var client = new NgoLanLobby();
            Assert.IsTrue(host.Host(true, true, "Operador", port, OperationKind.Data), host.Status);
            Assert.IsTrue(client.Join(false, "Defensa", "127.0.0.1", port), client.Status);
            yield return Until(() => host.BothPresent && client.BothPresent);
            Assert.AreEqual(OperationKind.Data, client.SelectedOperation);
            host.SetReady(true);
            client.SetReady(true);
            yield return Until(() => client.Operation != null);
            var authority = host.Operation;
            var replica = client.Operation;
            var eligible = authority.State.data.fragments.Where(item => !item.decoy && !item.damaged).Take(3).ToArray();
            authority.Send(new OperationIntent(OperationAction.DataDamage, eligible[0].id));
            Assert.AreEqual(0, authority.State.data.disruptions);
            authority.Send(new OperationIntent(OperationAction.ReadyForRound));
            replica.Send(new OperationIntent(OperationAction.ReadyForRound));
            yield return Until(() => replica.State.roundStage == RoundStage.Playing);
            authority.Send(new OperationIntent(OperationAction.DataDecoy, eligible[0].id));
            yield return Until(() => replica.State.data.fragments.Length == 10 && Ready());
            authority.Send(new OperationIntent(OperationAction.DataDecoy, eligible[1].id));
            yield return Until(() => replica.State.data.fragments.Length == DataRules.MaxFragments && Ready());
            Assert.IsFalse(replica.State.data.fragments.Any(item => item.decoy));
            authority.Send(new OperationIntent(OperationAction.DataDamage, eligible[2].id));
            yield return Until(() => replica.State.data.fragments.Single(item => item.id == eligible[2].id).damaged);
            foreach (var fragment in replica.State.data.fragments)
                if (fragment.damaged) replica.Send(new OperationIntent(OperationAction.DataRepair, fragment.id));
            yield return Until(() => replica.State.data.fragments.All(item => !item.damaged));
            var board = replica.State.data;
            var recovered = board.clues.Select((clue, slot) => board.fragments.Single(item =>
                item.trace == slot && DataReferee.Clue(item.bytes) == clue)).ToArray();
            for (int i = 0; i < recovered.Length; i++)
                replica.Send(new OperationIntent(OperationAction.DataPlace, recovered[i].id, (i + 1) % recovered.Length));
            replica.Send(new OperationIntent(OperationAction.DataVerify));
            replica.Send(new OperationIntent(OperationAction.DataVerify));
            yield return Until(() => replica.State.data.attempts == 1);
            Assert.AreEqual(54000, replica.State.deadlineMs);
            Assert.AreNotEqual(replica.State.data.originalHash, replica.State.data.rebuiltHash);
            // Removing first avoids swapping into the slot still to be processed.
            foreach (var item in recovered) replica.Send(new OperationIntent(OperationAction.DataRemove, item.id));
            for (int i = 0; i < recovered.Length; i++)
                replica.Send(new OperationIntent(OperationAction.DataPlace, recovered[i].id, i));
            replica.Send(new OperationIntent(OperationAction.DataVerify));
            yield return Until(() => replica.State.phase == OperationPhase.Finished);
            Assert.AreEqual(OperationOutcome.IntegrityRestored, authority.State.outcome);
            Assert.AreEqual(authority.State.outcome, replica.State.outcome);
            Assert.AreEqual(replica.State.data.originalHash, replica.State.data.rebuiltHash);
            Assert.AreEqual(authority.State.data.rebuiltHash, replica.State.data.rebuiltHash);
            Assert.AreEqual(2, replica.State.data.attempts);
            Assert.IsFalse(replica.State.ghostWon);

            bool Ready() => authority.State.nowMs >= authority.State.data.actionAt;
            IEnumerator Until(Func<bool> predicate)
            {
                double limit = Time.realtimeSinceStartupAsDouble + 7;
                while (!predicate() && Time.realtimeSinceStartupAsDouble < limit)
                {
                    host.Tick(); client.Tick();
                    yield return null;
                }
                Assert.IsTrue(predicate(), $"{host.Status} | {client.Status}");
            }
        }
    }
}
