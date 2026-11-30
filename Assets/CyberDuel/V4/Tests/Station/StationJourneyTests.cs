using System;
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
    public class StationJourneyTests
    {
        VisualElement root;
        StationShell app;
        PanelSettings panel;
        RenderTexture frame;
        bool capture;
        int width;

        [Test]
        public void FiveModulesAwardOneStarPerResolvedRound()
        {
            var series=new MatchSeries();
            Assert.IsFalse(series.Record("crypto",true));
            foreach(var def in OperationCatalog.Rounds)
            {
                Assert.IsFalse(series.Record(def.Id,null));
                Assert.IsTrue(series.Record(def.Id,series.Completed%2==0));
            }
            Assert.AreEqual(5,series.Completed);Assert.AreEqual(3,series.GhostStars);
            Assert.IsTrue(series.GhostWinner);Assert.IsFalse(series.Record("blackout",false));
        }

        [UnityTest] public IEnumerator FullHD() => Journey(1920,1080);
        [UnityTest] public IEnumerator Laptop() => Journey(1366,768);

        IEnumerator Journey(int w,int h)
        {
            width=w;capture=Array.IndexOf(Environment.GetCommandLineArgs(),"-cyberReview")>=0;
            yield return SceneManager.LoadSceneAsync("ProtocoloCero");yield return null;
            app=Object.FindAnyObjectByType<StationShell>();
            var doc=app.GetComponent<UIDocument>();panel=doc.panelSettings;root=doc.rootVisualElement;
            frame=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);frame.Create();
            var previous=panel.targetTexture;panel.targetTexture=frame;
            try
            {
                yield return Page("01_MainMenu","start");
                Click("settings");yield return null;Assert.IsNotNull(root.Q<Toggle>("reduce-effects"));Click("close-modal");
                Click("start");Assert.AreEqual(StationShell.ScreenId.Introduction,app.Screen);Click("skip");
                yield return Page("02_Authentication","guest");
                foreach (var action in new[] { "login", "google", "biometric-login", "biometric-register", "register" })
                {
                    var button = root.Q<Button>(action);
                    Assert.IsNotNull(button, action);
                    Assert.IsTrue(root.worldBound.Contains(button.worldBound.min) && root.worldBound.Contains(button.worldBound.max), action);
                }
                Click("guest");Assert.AreEqual(StationShell.ScreenId.Access,app.Screen);
                root.Q<TextField>("guest-alias").value="Vega";Click("guest");
                yield return Page("03_FactionSelection","pick-ghost");
                Click("pick-aegis");Click("skip");
                yield return Page("04_AegisDesktop","desktop-work");Assert.AreEqual("Vega",app.Alias);
                yield return ExpandedCredential("04_AegisCredential", "AEGIS");
                Click("desktop-work");yield return Page("06_WorkFolder","launch-training");
                var win=root.Q("window-0");var grip=win.Q(className:"window-grip");
                var from=grip.worldBound.center;
                SendPointer(grip,EventType.MouseDown,from);
                SendPointer(grip,EventType.MouseDrag,from+new Vector2(120,65));
                SendPointer(grip,EventType.MouseUp,from+new Vector2(120,65));
                yield return null; Assert.Greater(win.resolvedStyle.left,285,"Arrastre de ventana");
                Click("window-0-min");Assert.AreEqual(DisplayStyle.None,win.style.display.value);
                Click("app-0");Assert.AreEqual(DisplayStyle.Flex,win.style.display.value);
                Click("window-0-close");Assert.IsNull(root.Q("window-0"));
                Click("app-0");Click("launch-training");
                yield return StartTraining();
                yield return Page("08_MalwareDelivery_WhiteHat","op-input");
                Click("operation-help");yield return null;
                Assert.IsNotNull(root.Q("briefing-close"));
                Click("briefing-close");
                foreach(var command in new[]{"shield --activate","scan --incoming","quarantine --enable","firewall --lock"})
                {
                    var field=root.Q<TextField>("op-input");field.Focus();
                    foreach(char c in command)field.value+=c;
                    Click("op-submit");yield return new WaitForSecondsRealtime(.12f);
                }
                yield return Page("09_RoundResults","op-return");Click("op-return");yield return null;
                Assert.AreEqual(1,app.Wins);
                Click("logout");Click("confirm-logout");Click("train");Click("skip");
                root.Q<TextField>("guest-alias").value="Vega";Click("guest");Click("pick-ghost");Click("skip");
                Click("window-0-close");
                yield return Page("05_GhostDesktop","desktop-work");
                Assert.IsTrue(app.Ghost);
                yield return ExpandedCredential("05_GhostCredential", "GHOST");
                Click("app-0");Click("launch-training");
                yield return StartTraining();
                yield return Page("07_MalwareDelivery_BlackHat","op-file-0");
            }
            finally
            {
                panel.targetTexture=previous;frame.Release();Object.Destroy(frame);
            }
        }

        IEnumerator ExpandedCredential(string page, string faction)
        {
            Click("expand-credential");
            yield return Page(page, "expanded-credential");
            var card = root.Q("expanded-credential");
            Assert.IsTrue(root.worldBound.Contains(card.worldBound.min) && root.worldBound.Contains(card.worldBound.max));
            Assert.AreEqual("Visitante · sin verificar", card.Q<Label>("expanded-auth-status").text);
            Assert.IsTrue(card.Q<Label>(className: "credential-role").text.StartsWith(faction));
            Assert.Greater(card.Q(className: "avatar").resolvedStyle.width, root.Q("expand-credential").Q(className: "avatar").resolvedStyle.width);
            Click("close-modal");
        }
        IEnumerator StartTraining()
        {
            yield return null;
            Assert.IsNull(root.Q("operation"));
            Click("briefing-ready");
            yield return null;
            Assert.IsNotNull(root.Q("briefing-countdown"));
            Assert.IsNull(root.Q("operation"));
            yield return new WaitForSecondsRealtime(3.1f);
        }

        void Click(string id)
        {
            var button=root.Q<Button>(id);Assert.IsNotNull(button,id);Assert.IsTrue(button.enabledInHierarchy,id);
            using(var evt=NavigationSubmitEvent.GetPooled()){evt.target=button;button.SendEvent(evt);}
        }
        static void SendPointer(VisualElement target,EventType type,Vector2 point)
        {
            var native=new Event{type=type,mousePosition=point,button=0,clickCount=1};
            EventBase ev=type==EventType.MouseDown?(EventBase)PointerDownEvent.GetPooled(native):
                type==EventType.MouseUp?(EventBase)PointerUpEvent.GetPooled(native):PointerMoveEvent.GetPooled(native);
            using(ev){ev.target=target;target.SendEvent(ev);}
        }
        IEnumerator Page(string name,string actionable)
        {
            yield return new WaitForSecondsRealtime(.55f);
            var control=root.Q(actionable);Assert.IsNotNull(control,name+" / "+actionable);
            var bounds=control.worldBound;
            Assert.Greater(bounds.width,0,name);Assert.Greater(bounds.height,0,name);
            Assert.IsTrue(root.worldBound.Contains(bounds.center),name+" / centro fuera de pantalla "+bounds);
            if(!capture)yield break;
            // Batch mode has no Game view repaint. Draw the live UI Toolkit panel into its target.
            var utility=typeof(UIDocument).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility",true);
            const BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
            var previous=RenderTexture.active;
            var pixels=new Texture2D(frame.width,frame.height,TextureFormat.RGB24,false);
            try
            {
                utility.GetMethod("RepaintPanel",flags).Invoke(null,new object[]{root.panel});
                utility.GetMethod("RenderPanel",flags).Invoke(null,new object[]{root.panel,true});
                RenderTexture.active=frame;
                pixels.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);pixels.Apply();
                string dir=width==1920?"Logs/Review":"Logs/Review/1366x768";Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),pixels.EncodeToPNG());
            }
            finally {RenderTexture.active=previous;Object.Destroy(pixels);}
        }
    }
}
