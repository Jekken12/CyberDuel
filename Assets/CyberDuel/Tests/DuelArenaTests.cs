using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CyberDuel.Tests
{
    public class DuelArenaTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void FirstToFiveEndsMatchAndRestartClearsBothScores(bool whiteWins)
        {
            var match = new DuelMatch();
            for (int round = 1; round <= 9; round++)
            {
                Assert.AreEqual(round, match.Round);
                Assert.AreEqual(string.Empty, match.Entry);
                bool whitePoint = round % 2 == 1 ? whiteWins : !whiteWins;
                if (whitePoint)
                {
                    foreach (char c in match.Target.ToLowerInvariant()) match.Type(c);
                    match.Submit();
                }
                else match.Advance(match.Duration);
                Assert.AreEqual(round, match.WhiteStars + match.BlackStars);
                if (round < 9) Assert.AreEqual(DuelPhase.RoundResult, match.Phase);
                match.Submit();
                match.Advance(60);
            }
            Assert.AreEqual(DuelPhase.Finished, match.Phase);
            Assert.AreEqual(whiteWins ? 5 : 4, match.WhiteStars);
            Assert.AreEqual(whiteWins ? 4 : 5, match.BlackStars);
            match.Restart();
            Assert.AreEqual(0, match.WhiteStars + match.BlackStars);
            Assert.AreEqual(1, match.Round);
            Assert.AreEqual(DuelPhase.Typing, match.Phase);
        }

        [UnityTest]
        public IEnumerator SavedArenaAcceptsKeyboardInputAndRestarts()
        {
            yield return SceneManager.LoadSceneAsync("DuelArena");
            var game = Object.FindAnyObjectByType<DuelController>();
            Assert.IsNotNull(game);
            Assert.IsNotNull(Camera.main);
            Assert.IsNotNull(GraphicsSettings.currentRenderPipeline, "La arena necesita URP");
            Assert.IsNotNull(GameObject.Find("White Hat"));
            Assert.IsNotNull(GameObject.Find("Black Hat"));
            Assert.AreEqual(10, Object.FindObjectsByType<ScoreStar>().Length);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cyberDuelCapture") >= 0)
            {
                CaptureArena(Camera.main, game.GetComponent<Canvas>());
            }
            var keyboard = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
            var routing = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            try
            {
                keyboard.MakeCurrent();
                yield return null;
                InputSystem.QueueTextEvent(keyboard, 'x');
                yield return null;
                Assert.AreEqual("X", game.Match.Entry);
                Press(keyboard, Key.Enter);
                Assert.IsTrue(game.Match.NeedsCorrection, $"Fase {game.Match.Phase}, entrada '{game.Match.Entry}', tiempo {game.Match.Remaining}");
                Press(keyboard, Key.Backspace);
                Assert.AreEqual(string.Empty, game.Match.Entry);
                foreach (char c in game.Match.Target.ToLowerInvariant()) InputSystem.QueueTextEvent(keyboard, c);
                yield return null;
                Press(keyboard, Key.Enter);
                Assert.AreEqual(1, game.Match.WhiteStars);
                Press(keyboard, Key.F2);
                Assert.AreEqual(0, game.Match.WhiteStars);
                Assert.AreEqual(DuelPhase.Typing, game.Match.Phase);
                game.Match.Advance(game.Match.Remaining);
                Assert.AreEqual(1, game.Match.BlackStars);
                Object.FindAnyObjectByType<Button>().onClick.Invoke();
                Assert.AreEqual(0, game.Match.BlackStars);
                Assert.AreEqual(1, game.Match.Round);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = routing;
#endif
            }
        }

        private static void Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            InputSystem.Update();
            Assert.IsTrue(keyboard[key].isPressed, key.ToString());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
        }

        private static void CaptureArena(Camera camera, Canvas canvas)
        {
            var frame = RenderTexture.GetTemporary(1280, 720, 24);
            var pixels = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
#if UNITY_EDITOR
            bool asyncCompilation = UnityEditor.ShaderUtil.allowAsyncCompilation;
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            try
            {
                camera.targetTexture = frame;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1;
                Canvas.ForceUpdateCanvases();
                var request = new RenderPipeline.StandardRequest { destination = frame };
                Assert.IsTrue(RenderPipeline.SupportsRenderRequest(camera, request), "La cámara debe renderizar con URP");
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = frame;
                pixels.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                pixels.Apply();
                System.IO.File.WriteAllBytes("Logs/CyberDuel-arena.png", pixels.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(frame);
                Object.Destroy(pixels);
#if UNITY_EDITOR
                UnityEditor.ShaderUtil.allowAsyncCompilation = asyncCompilation;
#endif
            }
        }
    }
}
