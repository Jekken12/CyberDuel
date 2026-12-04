using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CyberDuel.V4.Tests
{
    public sealed class FirewallStationTests
    {
        [UnityTest] public IEnumerator DefenderAt1366x768() => Journey(false, 1366, 768);
        [UnityTest] public IEnumerator DefenderAt1920x1080() => Journey(false, 1920, 1080);
        [UnityTest] public IEnumerator AttackerAt1366x768() => Journey(true, 1366, 768);
        [UnityTest] public IEnumerator AttackerAt1920x1080() => Journey(true, 1920, 1080);

        private static IEnumerator Journey(bool ghost, int width, int height)
        {
            yield return SceneManager.LoadSceneAsync("ProtocoloCero");
            yield return null;
            var doc = Object.FindAnyObjectByType<StationShell>().GetComponent<UIDocument>();
            var panel = doc.panelSettings;
            var root = doc.rootVisualElement;
            var previous = panel.targetTexture;
            var frame = new RenderTexture(width, height, 24);
            frame.Create();
            panel.targetTexture = frame;
            try
            {
                Click("start"); Click("skip");
                root.Q<TextField>("guest-alias").value = "Prueba";
                Click("guest"); Click(ghost ? "pick-ghost" : "pick-aegis"); Click("skip");
                Click("desktop-work");
                Assert.AreEqual("Malware Delivery", root.Q<Label>("work-operation").text);
                Click("select-firewall");
                Assert.AreEqual("Firewall Siege", root.Q<Label>("work-operation").text);
                if (ghost) Click("difficulty-hard");
                Click("launch-training");
                yield return null;
                Assert.IsNull(root.Q("firewall"));
                Click("briefing-ready");
                yield return null;
                Assert.IsNotNull(root.Q("briefing-countdown"));
                Assert.IsNull(root.Q("firewall"));
                yield return new WaitForSecondsRealtime(3.55f);
                Contains("firewall"); Contains("fw-lane-0"); Contains("fw-lane-1"); Contains("fw-lane-2");
                Contains(ghost ? "fw-send" : "fw-drop-2");
                Click("operation-help");
                Assert.IsNotNull(root.Q("briefing-close"));
                Click("briefing-close");

                if (ghost)
                {
                    Click("fw-payload-4"); Click("fw-channel-2"); Click("fw-send");
                }
                double deadline = Time.realtimeSinceStartupAsDouble + 4;
                while (root.Q("fw-packet-1") == null && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                yield return null;
                var packet = Contains("fw-packet-1");
                float x = packet.worldBound.x;
                yield return new WaitForSecondsRealtime(.25f);
                Assert.Greater(packet.worldBound.x, x, "El paquete debe avanzar por la ruta.");
                Capture(root, frame, $"{(ghost ? "GHOST" : "AEGIS")}-{width}x{height}");
                if (!ghost)
                {
                    Drag(packet, Contains("fw-drop-1"));
                    yield return null;
                    var inspector = root.Q<Label>(className: "fw-detail");
                    StringAssert.Contains("en curso", inspector.text);
                    yield return new WaitForSecondsRealtime(.8f);
                    StringAssert.Contains("Sello", inspector.text);
                    Drag(Contains("fw-packet-1"), Contains("fw-drop-2"));
                    yield return null;
                    Assert.IsNull(root.Q("fw-packet-1"));
                    Assert.IsNotNull(root.Q(className: "fw-verdict-1"));
                }
            }
            finally
            {
                panel.targetTexture = previous;
                frame.Release();
                Object.Destroy(frame);
            }

            void Click(string name)
            {
                var button = root.Q<Button>(name);
                Assert.IsNotNull(button, name);
                Assert.IsTrue(button.enabledInHierarchy, name);
                using var evt = NavigationSubmitEvent.GetPooled();
                evt.target = button;
                button.SendEvent(evt);
            }

            VisualElement Contains(string name)
            {
                var element = root.Q(name);
                Assert.IsNotNull(element, name);
                Assert.Greater(element.worldBound.width, 0, name);
                Assert.IsTrue(root.worldBound.Contains(element.worldBound.center), name);
                return element;
            }

            void Drag(VisualElement source, VisualElement zone)
            {
                Vector2 from = source.worldBound.center, to = zone.worldBound.center;
                using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = from, button = 0 }))
                { down.target = source; source.SendEvent(down); }
                var board = root.Q("firewall");
                using (var move = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseDrag, mousePosition = to, button = 0 }))
                { move.target = board; board.SendEvent(move); }
                using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = to, button = 0 }))
                { up.target = board; board.SendEvent(up); }
            }
        }

        internal static void Capture(VisualElement root, RenderTexture frame, string name, string directory = "Logs/FirewallReview")
        {
            var utility = typeof(UIDocument).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility", true);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var previous = RenderTexture.active;
            var pixels = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
            try
            {
                utility.GetMethod("RepaintPanel", flags).Invoke(null, new object[] { root.panel });
                utility.GetMethod("RenderPanel", flags).Invoke(null, new object[] { root.panel, true });
                RenderTexture.active = frame;
                pixels.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                pixels.Apply();
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(pixels);
            }
        }
    }
}
