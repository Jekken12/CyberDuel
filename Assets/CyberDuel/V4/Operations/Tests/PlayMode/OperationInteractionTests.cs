using System;
using System.Collections;
using CyberDuel.V4;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CyberDuel.Tests.V4
{
    public class OperationInteractionTests
    {
        private GameObject station;
        private PanelSettings panel;
        private RenderTexture target;
        private VisualElement root;
        private TrainingOperationSession session;
        private OperationView view;
        private long ms;
        private bool? completed;

        private IEnumerator Open(bool ghost)
        {
            station = new GameObject("Operation interaction fixture");
            station.SetActive(false);
            var document = station.AddComponent<UIDocument>();
            panel = Object.Instantiate(Resources.Load<PanelSettings>("StationPanel"));
            target = new RenderTexture(1920,1080,0);
            panel.targetTexture = target;
            document.panelSettings = panel;
            station.SetActive(true);
            root = document.rootVisualElement;
            session = new TrainingOperationSession(ghost,false,seed: 1302,clock: () => ms);
            view = new OperationView(root,ghost,false,won => completed = won,_ => {},true,session);
            yield return null;
            yield return null;
            Assert.Greater(root.worldBound.width, 0);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            view?.Dispose();
            session?.Dispose();
            if (station) Object.Destroy(station);
            yield return null;
            if (panel) Object.Destroy(panel);
            if (target) { target.Release(); Object.Destroy(target); }
            ms = 0;
            completed = null;
        }

        [UnityTest]
        public IEnumerator ActualDragValidatesPackageStartsTransferAndGrantsStar()
        {
            yield return Open(true);
            var manifest = new DeliveryManifest(session.State.seed,false);
            for (int i=0; i<manifest.Order.Length; i++)
            {
                var file = root.Q("op-file-"+manifest.Order[i]);
                Vector2 from = file.worldBound.center;
                Vector2 to = root.Q("op-slot-"+i).worldBound.center;
                using (var down = PointerDownEvent.GetPooled(Mouse(EventType.MouseDown,from))) Dispatch(file, down);
                yield return null;
                using (var move = PointerMoveEvent.GetPooled(Mouse(EventType.MouseDrag,to))) Dispatch(file, move);
                using (var up = PointerUpEvent.GetPooled(Mouse(EventType.MouseUp,to))) Dispatch(file, up);
                view.Tick();
                Assert.AreEqual(manifest.Order[i],session.State.slots[i], "El destino debe recibir el archivo arrastrado.");
            }
            Activate(root.Q<Button>("op-send"));
            view.Tick();
            Assert.AreEqual(OperationPhase.Transfer,session.State.phase);
            ms = 4999;
            view.Tick();
            Assert.AreEqual(OperationPhase.Transfer,session.State.phase);
            ms = 5000;
            view.Tick();
            Assert.AreEqual(OperationOutcome.PackageArrived,session.State.outcome);
            Assert.IsNotNull(root.Q("op-results"));
            Activate(root.Q<Button>("op-return"));
            Assert.AreEqual(true,completed);
        }

        [UnityTest]
        public IEnumerator TerminalAcceptsCorrectionAndCreditsTheFourthDefense()
        {
            yield return Open(false);
            var input = root.Q<TextField>("op-input");
            input.value = "q";
            view.Tick();
            Assert.AreEqual("95",root.Q<Label>("op-points").text);
            input.value = "";
            foreach (string command in new DeliveryManifest(session.State.seed,false).Commands)
            {
                foreach (char c in command) input.value += c;
                using (var key = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown,
                    keyCode = KeyCode.Return,character = '\n' })) Dispatch(input,key);
                view.Tick();
            }
            Assert.AreEqual(OperationOutcome.DefenseReady,session.State.outcome);
            Assert.IsNotNull(root.Q("op-results"));
            Activate(root.Q<Button>("op-return"));
            Assert.AreEqual(true,completed);
        }

        private static Event Mouse(EventType type,Vector2 position)
            => new Event {type=type, mousePosition=position,button=0,pointerType=UnityEngine.PointerType.Mouse};

        private static void Activate(Button button)
        {
            Assert.IsTrue(button.enabledInHierarchy,button.name);
            using var evt = NavigationSubmitEvent.GetPooled();
            Dispatch(button,evt);
        }

        private static void Dispatch(VisualElement target,EventBase evt)
        {
            evt.target = target;
            target.SendEvent(evt);
        }
    }
}
