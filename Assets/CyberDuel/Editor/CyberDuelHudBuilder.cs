using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CyberDuel.Editor
{
    public static partial class CyberDuelSceneBuilder
    {
        private static Font hudFont;
        private static readonly Color Panel = new Color32(13, 21, 35, 247);
        private static readonly Color Muted = new Color32(170, 188, 204, 255);
        private static readonly Color Amber = new Color32(255, 193, 105, 255);

        private static void BuildHud(Transform reactor)
        {
            hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Interfaz de competición", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Transform root = canvasObject.transform;
            var header = Area(root, "Cabecera", 0, 0.90f, 1, 1, Panel);
            Label(header, "Protocolo", "PROTOCOLO  CERO", 0.035f, 0.58f, 0.32f, 0.92f, 14, Amber);
            Label(header, "Título", "CYBER DUEL", 0.035f, 0.06f, 0.40f, 0.60f, 31, Color.white, bold: true);
            var round = Label(header, "Ronda", "RONDA   01", 0.35f, 0.13f, 0.65f, 0.87f, 20, Color.white, TextAnchor.MiddleCenter);
            var control = Area(header, "Reiniciar", 0.835f, 0.21f, 0.965f, 0.79f, new Color32(45, 60, 79, 255));
            var button = control.gameObject.AddComponent<Button>();
            button.targetGraphic = control.GetComponent<Image>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            Label(control, "Acción", "REINICIAR   F2", 0, 0, 1, 1, 16, Color.white, TextAnchor.MiddleCenter);
            var white = Scoreboard(root, true);
            var black = Scoreboard(root, false);

            var deck = Area(root, "Consola de escritura", 0.032f, 0.026f, 0.968f, 0.29f, Panel);
            Area(deck, "Separador", 0, 0.98f, 1, 1, DuelController.Blue);
            Label(deck, "Etiqueta secuencia", "SECUENCIA", 0.025f, 0.68f, 0.48f, 0.89f, 15, Muted);
            var target = Label(deck, "Secuencia", "ORBITA 07", 0.025f, 0.34f, 0.52f, 0.69f, 35, DuelController.Blue, bold: true);
            var input = Area(deck, "Entrada", 0.54f, 0.29f, 0.975f, 0.7f, new Color32(32, 47, 65, 255));
            var entry = Label(input, "Texto escrito", "▏", 0.035f, 0.08f, 0.97f, 0.92f, 25, Color.white);
            Label(deck, "Etiqueta entrada", "TU TERMINAL", 0.54f, 0.70f, 0.79f, 0.89f, 15, Muted);
            var clock = Label(deck, "Tiempo", "12.0 s", 0.79f, 0.70f, 0.975f, 0.89f, 18, Amber, TextAnchor.MiddleRight);
            var hint = Label(deck, "Instrucción", "Copia la secuencia y pulsa Intro", 0.025f, 0.04f, 0.975f, 0.28f, 18, Muted);
            var track = Area(deck, "Pista de tiempo", 0, 0, 1, 0.025f, new Color32(46, 59, 77, 255));
            var bar = Area(track, "Tiempo restante", 0, 0, 1, 1, DuelController.Blue).GetComponent<Image>();
            // uGUI requires a sprite to generate filled geometry.
            bar.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            bar.type = Image.Type.Filled;
            bar.fillMethod = Image.FillMethod.Horizontal;
            bar.fillOrigin = (int)Image.OriginHorizontal.Left;

            var events = new GameObject("Entrada de interfaz", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var module = events.GetComponent<InputSystemUIInputModule>();
            const string actionsPath = "Assets/InputSystem_Actions.inputactions";
            module.actionsAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(actionsPath);
            var actions = AssetDatabase.LoadAllAssetsAtPath(actionsPath).OfType<InputActionReference>()
                .Where(reference => !reference.hideFlags.HasFlag(HideFlags.HideInHierarchy) && reference.action?.actionMap?.name == "UI")
                .ToDictionary(reference => reference.action.name);
            module.point = actions["Point"];
            module.leftClick = actions["Click"];
            module.rightClick = actions["RightClick"];
            module.middleClick = actions["MiddleClick"];
            module.scrollWheel = actions["ScrollWheel"];
            module.move = actions["Navigate"];
            module.submit = actions["Submit"];
            module.cancel = actions["Cancel"];
            module.trackedDeviceOrientation = actions["TrackedDeviceOrientation"];
            module.trackedDevicePosition = actions["TrackedDevicePosition"];
            canvasObject.AddComponent<DuelController>().Configure(round, clock, target, entry, hint, bar, white, black, button, reactor);
        }

        private static ScoreStar[] Scoreboard(Transform root, bool white)
        {
            Color signal = white ? DuelController.Blue : DuelController.Red;
            var card = Area(root, white ? "Marcador White Hat" : "Marcador Black Hat",
                white ? 0.032f : 0.738f, 0.765f, white ? 0.262f : 0.968f, 0.885f, Panel);
            Area(card, "Franja", 0, 0, 0.015f, 1, signal);
            Label(card, "Nombre", white ? "WHITE HAT" : "BLACK HAT", 0.075f, 0.46f, 0.95f, 0.94f, 25, signal, bold: true);
            var stars = new ScoreStar[DuelMatch.WinningScore];
            for (int i = 0; i < stars.Length; i++)
            {
                float left = 0.075f + i * 0.126f;
                var rect = Frame(card, "Estrella " + (i + 1), left, 0.1f, left + 0.095f, 0.43f);
                stars[i] = rect.gameObject.AddComponent<ScoreStar>();
                stars[i].color = new Color32(78, 91, 111, 255);
                stars[i].raycastTarget = false;
            }
            return stars;
        }

        private static RectTransform Frame(Transform parent, string name, float left, float bottom, float right, float top)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform Area(Transform parent, string name, float left, float bottom, float right, float top, Color color)
        {
            var rect = Frame(parent, name, left, bottom, right, top);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return rect;
        }

        private static Text Label(Transform parent, string name, string value, float left, float bottom,
            float right, float top, int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Frame(parent, name, left, bottom, right, top).gameObject.AddComponent<Text>();
            label.font = hudFont;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = size;
            label.supportRichText = false;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }
    }
}
