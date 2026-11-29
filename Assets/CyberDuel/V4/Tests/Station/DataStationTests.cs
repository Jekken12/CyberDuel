using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CyberDuel.V4.Tests
{
    public sealed class DataStationTests
    {
        [UnityTest] public IEnumerator DefenderDragsBlocksAndVerifies() => Journey(false, 1366, 768);
        [UnityTest] public IEnumerator AttackerDamagesAVirtualBlock() => Journey(true, 1920, 1080);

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
                Click("start"); Click("skip"); root.Q<TextField>("guest-alias").value = "Prueba";
                Click("guest"); Click(ghost ? "pick-ghost" : "pick-aegis"); Click("skip");
                Click("desktop-work"); Click("select-data");
                Assert.AreEqual("Data Corruption", root.Q<Label>("work-operation").text);
                if (ghost) Click("difficulty-hard");
                Click("launch-training");
                yield return null;
                Click("briefing-ready");
                yield return null;
                Assert.IsNotNull(root.Q("briefing-countdown"));
                Assert.IsNull(root.Q("data-corruption"));
                yield return new WaitForSecondsRealtime(3.55f);
                var game = root.Q("data-corruption");
                Assert.IsNotNull(game);
                Assert.IsTrue(root.worldBound.Contains(root.Q("dc-slot-4").worldBound.center));
                Assert.IsTrue(root.worldBound.Contains(root.Q(className: "dc-hashes").worldBound.center));
                FirewallStationTests.Capture(root, frame, ghost ? "GHOST" : "AEGIS", "Logs/DataReview");
                if (ghost)
                {
                    var target = Cards().First(card => card.Q<Label>(className: "dc-status").text == "DISPONIBLE");
                    Activate(target); yield return null;
                    Click("dc-damage"); yield return null;
                    Assert.AreEqual("DAÑADO", target.Q<Label>(className: "dc-status").text);
                }
                else
                {
                    for (int i = 0; i < 5; i++)
                    {
                        var slot = root.Q("dc-slot-" + i);
                        string clue = slot.Q<Label>(className: "dc-slot-clue").text.Replace(" ", "");
                        var source = Cards().Single(card =>
                            card.Q<Label>(className: "dc-card-clue").text.Replace(" ", "") == clue);
                        Drag(source, slot, game);
                        yield return null;
                        Assert.IsTrue(slot.ClassListContains("dc-filled"));
                    }
                    Click("dc-verify");
                    yield return null;
                    Assert.IsNotNull(root.Q("op-results"));
                    var hashes = root.Query<Label>(className: "dc-hash-code").ToList();
                    Assert.AreEqual(hashes[0].text, hashes[1].text);
                    Assert.AreEqual(65, hashes[0].text.Length);
                    FirewallStationTests.Capture(root, frame, "Resultado", "Logs/DataReview");
                }
            }
            finally
            {
                panel.targetTexture = previous;
                frame.Release();
                Object.Destroy(frame);
            }

            System.Collections.Generic.IEnumerable<VisualElement> Cards() =>
                root.Query(className: "dc-fragment").ToList().Where(card => card.style.display.value == DisplayStyle.Flex);

            void Click(string name)
            {
                var button = root.Q<Button>(name);
                Assert.IsNotNull(button, name);
                Assert.IsTrue(button.enabledInHierarchy, name);
                Activate(button);
            }
        }

        private static void Activate(VisualElement element)
        {
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = element;
            element.SendEvent(evt);
        }

        private static void Drag(VisualElement source, VisualElement slot, VisualElement game)
        {
            Vector2 from = source.worldBound.center, to = slot.worldBound.center;
            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = from, button = 0 }))
            { down.target = source; source.SendEvent(down); }
            using (var move = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseDrag, mousePosition = to, button = 0 }))
            { move.target = game; game.SendEvent(move); }
            using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = to, button = 0 }))
            { up.target = game; game.SendEvent(up); }
        }
    }
}
