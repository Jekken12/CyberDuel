using System;
using System.Collections;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CyberDuel.V4.Tests
{
    public sealed class FirewallLanTests
    {
        [UnityTest]
        public IEnumerator FirewallUsesHostSelectionAndSyncsDecisionsAndDisconnect()
        {
            ushort port;
            using (var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            using var host = new NgoLanLobby();
            using var client = new NgoLanLobby();
            Assert.IsTrue(host.Host(true, true, "Operador", port, OperationKind.Firewall), host.Status);
            Assert.IsTrue(client.Join(false, "Defensa", "127.0.0.1", port), client.Status);
            yield return Until(() => host.BothPresent && client.BothPresent);
            Assert.That(client.SelectedOperation, Is.EqualTo(OperationKind.Firewall));
            Assert.IsTrue(client.Expert);
            host.SetReady(true);
            client.SetReady(true);
            yield return Until(() => client.Operation != null);
            var authority = host.Operation;
            var replica = client.Operation;
            authority.Send(new OperationIntent(OperationAction.FirewallSend, 0));
            Assert.That(authority.State.firewall.sent, Is.Zero);
            authority.Send(new OperationIntent(OperationAction.ReadyForRound));
            replica.Send(new OperationIntent(OperationAction.ReadyForRound));
            yield return Until(() => replica.State.roundStage == RoundStage.Playing);

            replica.Send(new OperationIntent(OperationAction.FirewallSend, 0));
            authority.Send(new OperationIntent(OperationAction.FirewallSend, (int)FirewallPayload.Legitimate, 2));
            yield return Until(() => replica.State.firewall.traffic.Length == 1);
            Assert.That(replica.State.firewall.traffic[0].channel, Is.EqualTo(2));
            Assert.That(replica.State.firewall.traffic[0].payload, Is.EqualTo(-1));
            Assert.That(replica.State.firewall.sent, Is.EqualTo(1));
            replica.Send(new OperationIntent(OperationAction.FirewallInspect, 1));
            yield return Until(() => replica.State.firewall.traffic[0].seal == 1);
            replica.Send(new OperationIntent(OperationAction.FirewallBlock, 1));
            replica.Send(new OperationIntent(OperationAction.FirewallBlock, 1));
            yield return Until(() => replica.State.firewall.falsePositives == 1);
            Assert.That(authority.State.firewall.integrity, Is.EqualTo(92));
            Assert.That(replica.State.firewall.integrity, Is.EqualTo(92));
            Assert.That(replica.State.firewall.blocked, Is.EqualTo(1));

            authority.Send(new OperationIntent(OperationAction.Concede));
            yield return Until(() => replica.State.phase == OperationPhase.Finished);
            Assert.That(replica.State.outcome, Is.EqualTo(authority.State.outcome));
            Assert.IsFalse(replica.State.ghostWon);
            host.Cancel();
            yield return Until(() => !client.Connected);
            Assert.That(client.Operation.State.outcome, Is.EqualTo(OperationOutcome.Conceded));
            client.Operation.Dispose();

            IEnumerator Until(Func<bool> predicate)
            {
                double limit = Time.realtimeSinceStartupAsDouble + 6;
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
