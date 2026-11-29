using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace CyberDuel
{
    public sealed class DuelController : MonoBehaviour
    {
        public static readonly Color Blue = new Color32(92, 221, 255, 255);
        public static readonly Color Red = new Color32(255, 103, 119, 255);
        private static readonly Color EmptyStar = new Color32(78, 91, 111, 255);

        [SerializeField] private Text roundLabel, clockLabel, targetLabel, entryLabel, hintLabel;
        [SerializeField] private Image clockBar;
        [SerializeField] private ScoreStar[] whiteStars, blackStars;
        [SerializeField] private Button restart;
        [SerializeField] private Transform core;
        private Keyboard keyboard;
        public DuelMatch Match { get; private set; }

        // Called by the scene generator. Unity persists these references in DuelArena.
        public void Configure(Text round, Text clock, Text target, Text entry, Text hint, Image bar,
            ScoreStar[] white, ScoreStar[] black, Button restartButton, Transform reactor)
        {
            roundLabel = round;
            clockLabel = clock;
            targetLabel = target;
            entryLabel = entry;
            hintLabel = hint;
            clockBar = bar;
            whiteStars = white;
            blackStars = black;
            restart = restartButton;
            core = reactor;
        }

        private void OnEnable()
        {
            Match = new DuelMatch();
            restart.onClick.AddListener(Restart);
            BindKeyboard(Keyboard.current);
            InputSystem.onDeviceChange += DeviceChanged;
            InputSystem.onEvent += OnKeyboardEvent;
            Draw();
        }

        private void OnDisable()
        {
            restart.onClick.RemoveListener(Restart);
            InputSystem.onDeviceChange -= DeviceChanged;
            BindKeyboard(null);
            InputSystem.onEvent -= OnKeyboardEvent;
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (device is Keyboard) BindKeyboard(Keyboard.current);
        }

        private void BindKeyboard(Keyboard next)
        {
            if (keyboard == next) return;
            if (keyboard != null) keyboard.onTextInput -= OnText;
            keyboard = next;
            if (keyboard != null) keyboard.onTextInput += OnText;
        }

        private void OnText(char character) => Match.Type(character);

        private void OnKeyboardEvent(InputEventPtr input, InputDevice device)
        {
            if (!(device is Keyboard source)) return;
            BindKeyboard(source);
            if (!input.IsA<StateEvent>() && !input.IsA<DeltaStateEvent>()) return;
            if (Pressed(source.f2Key, input)) Restart();
            else if (Pressed(source.enterKey, input) || Pressed(source.numpadEnterKey, input)) Match.Submit();
            else if (Pressed(source.backspaceKey, input)) Match.Backspace();
        }

        private static bool Pressed(KeyControl key, InputEventPtr input)
            => !key.isPressed && key.ReadValueFromEvent(input, out float value) && value > 0.5f;

        private void Update()
        {
            BindKeyboard(Keyboard.current);
            core.Rotate(Vector3.up, 18f * Time.deltaTime, Space.World);
            Match.Advance(Time.deltaTime);
            Draw();
        }

        public void Restart()
        {
            Match.Restart();
            Draw();
        }

        private void Draw()
        {
            bool typing = Match.Phase == DuelPhase.Typing;
            bool finished = Match.Phase == DuelPhase.Finished;
            Color accent = typing || Match.WhiteWonRound ? Blue : Red;
            roundLabel.text = finished ? "DUELO FINALIZADO" : $"RONDA   {Match.Round:00}";
            clockLabel.text = typing ? $"{Match.Remaining:0.0} s" : "FIN DE RONDA";
            clockBar.fillAmount = Match.Remaining / Match.Duration;
            clockBar.color = typing && Match.Remaining < 3f ? Red : accent;
            targetLabel.color = accent;
            targetLabel.text = typing ? Match.Target : finished
                ? (Match.WhiteWonRound ? "VICTORIA · WHITE HAT" : "VICTORIA · BLACK HAT")
                : (Match.WhiteWonRound ? "PUNTO · WHITE HAT" : "PUNTO · BLACK HAT");
            entryLabel.text = typing ? Match.Entry + "▏" : $"WHITE HAT   {Match.WhiteStars}     /     {Match.BlackStars}   BLACK HAT";
            entryLabel.color = Match.NeedsCorrection && typing ? Red : Color.white;
            hintLabel.text = finished ? "Pulsa F2 o Reiniciar para jugar otra vez" : !typing ? "Preparando la siguiente ronda…"
                : Match.NeedsCorrection ? "Secuencia incorrecta. Corrige con Retroceso y pulsa Intro."
                : "Copia la secuencia y pulsa Intro antes de que termine el tiempo";
            for (int i = 0; i < DuelMatch.WinningScore; i++)
            {
                whiteStars[i].color = i < Match.WhiteStars ? Blue : EmptyStar;
                blackStars[i].color = i < Match.BlackStars ? Red : EmptyStar;
            }
        }
    }
}
