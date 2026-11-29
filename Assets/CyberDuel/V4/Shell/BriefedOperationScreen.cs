using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed class RoleBriefing
    {
        public string Objective { get; }
        public (string Icon, string Text)[] Steps { get; }

        public RoleBriefing(string objective, params (string Icon, string Text)[] steps)
        {
            Objective = objective;
            Steps = steps;
        }
    }

    public sealed class OperationBriefing
    {
        public RoleBriefing Aegis { get; }
        public RoleBriefing Ghost { get; }

        public OperationBriefing(RoleBriefing aegis, RoleBriefing ghost)
        {
            Aegis = aegis;
            Ghost = ghost;
        }
    }

    internal sealed class BriefedOperationScreen : IOperationScreen
    {
        private readonly VisualElement root, game, overlay;
        private readonly OperationDescriptor descriptor;
        private readonly IOperationSession session;
        private readonly bool ghost, reduced, ownsSession;
        private readonly Texture2D emblem;
        private readonly Action<bool> completed;
        private readonly Action<string> sound;
        private readonly Action abandon;
        private IOperationScreen view;
        private Label status, count;
        private Button ready, help;
        private RoundStage? previous;
        private bool readingHelp, requestedReady;
        private int lastNumber;
        private double pulseAt, hideStartAt;

        public BriefedOperationScreen(VisualElement host, OperationDescriptor descriptor, IOperationSession session,
            bool ghost, bool reduced, bool ownsSession, Texture2D emblem, Action<bool> completed,
            Action<string> sound, Action abandon)
        {
            this.descriptor = descriptor;
            this.session = session;
            this.ghost = ghost;
            this.reduced = reduced;
            this.ownsSession = ownsSession;
            this.emblem = emblem;
            this.completed = completed;
            this.sound = sound;
            this.abandon = abandon;

            root = Add(host, "op-root", ghost ? "op-ghost" : "op-aegis");
            root.styleSheets.Add(Resources.Load<StyleSheet>("Operation"));
            game = Add(root);
            game.style.flexGrow = 1;
            overlay = Add(root, "op-modal");
            overlay.name = "operation-briefing";
        }

        public void Tick()
        {
            if (view == null) session.Tick();
            else view.Tick();
            if (root.panel == null) return;
            var state = session.State;
            switch (state.roundStage)
            {
                case RoundStage.Instructions:
                    if (previous != RoundStage.Instructions) ShowInstructions(false);
                    long remaining = Math.Max(0, state.briefingEndsMs - state.briefingClockMs);
                    bool localReady = ghost ? state.ghostReady : state.aegisReady;
                    status.text = $"{(remaining + 999) / 1000} s · " +
                        (localReady || requestedReady ? "Preparado · esperando el inicio" : "Pulsa Estoy listo para adelantar el inicio");
                    ready.SetEnabled(!requestedReady && !localReady);
                    break;
                case RoundStage.Countdown:
                    if (previous != RoundStage.Countdown) ShowCountdown(true);
                    long time = Math.Max(0, state.briefingEndsMs - state.briefingClockMs);
                    PaintCountdown(Mathf.Clamp((int)((time + 999) / 1000), 1, 3));
                    break;
                case RoundStage.Playing:
                    if (view == null)
                    {
                        view = descriptor.Module.Create(game, ghost, state.expert, completed, sound, reduced, session);
                        root.style.backgroundColor = Color.clear;
                        if (session.IsTraining)
                        {
                            help = Button(root, "operation-help", "Ayuda", OpenHelp, "op-secondary");
                            help.style.position = Position.Absolute;
                            help.style.top = 12;
                            help.style.left = new Length(50, LengthUnit.Percent);
                        }
                        if (previous.HasValue && state.phase != OperationPhase.Finished)
                        {
                            ShowCountdown(false);
                            PaintCountdown(0);
                            overlay.pickingMode = PickingMode.Ignore;
                            overlay.Q("briefing-card").pickingMode = PickingMode.Ignore;
                            hideStartAt = Time.unscaledTimeAsDouble + .5;
                        }
                        else overlay.style.display = DisplayStyle.None;
                    }
                    if (hideStartAt > 0 && Time.unscaledTimeAsDouble >= hideStartAt)
                    {
                        hideStartAt = 0;
                        overlay.style.display = DisplayStyle.None;
                    }
                    if (state.phase == OperationPhase.Finished && readingHelp) CloseHelp();
                    if (help != null && state.phase == OperationPhase.Finished) help.style.display = DisplayStyle.None;
                    break;
            }
            previous = state.roundStage;
        }

        private void OpenHelp()
        {
            readingHelp = true;
            hideStartAt = 0;
            game.SetEnabled(false);
            help.style.display = DisplayStyle.None;
            ShowInstructions(true);
        }

        private void CloseHelp()
        {
            readingHelp = false;
            game.SetEnabled(true);
            overlay.style.display = DisplayStyle.None;
            help.style.display = DisplayStyle.Flex;
        }

        private VisualElement NewCard()
        {
            overlay.Clear();
            overlay.pickingMode = PickingMode.Position;
            overlay.style.display = DisplayStyle.Flex;
            var card = Add(overlay, "op-dialog");
            card.name = "briefing-card";
            card.style.width = new Length(65, LengthUnit.Percent);
            card.style.maxWidth = 900;
            return card;
        }

        private void ShowInstructions(bool helpMode)
        {
            var card = NewCard();
            var header = Add(card, "op-row");
            header.Add(new Image { image = emblem, scaleMode = ScaleMode.ScaleToFit,
                style = { width = 42, height = 42, marginRight = 14 } });
            Text(header, (ghost ? "GHOST" : "AEGIS") + (helpMode ? " / AYUDA" : " / INSTRUCCIONES"), "op-kicker");
            Text(card, descriptor.Title, "op-title");
            var role = ghost ? descriptor.Briefing.Ghost : descriptor.Briefing.Aegis;
            Text(card, role.Objective, "op-intro").style.marginBottom = 10;
            foreach (var step in role.Steps)
            {
                var row = Add(card, "op-row");
                row.Add(new Image { sprite = Resources.Load<Sprite>("Media/Icons/" + step.Icon),
                    scaleMode = ScaleMode.ScaleToFit, style = { width = 24, height = 24, marginRight = 12 } });
                var label = Text(row, step.Text, "op-caption");
                label.style.flexShrink = 1;
            }
            if (helpMode)
            {
                Text(card, "El reloj sigue corriendo mientras consultas la ayuda.", "op-caption");
                Button(card, "briefing-close", "Volver a la operación", CloseHelp, "op-primary").Focus();
                return;
            }
            status = Text(card, "", "op-caption");
            var buttons = Add(card, "op-row");
            Button(buttons, "briefing-abandon", "Salir", abandon, "op-secondary");
            ready = Button(buttons, "briefing-ready", "Estoy listo", () =>
            {
                requestedReady = true;
                session.Send(new OperationIntent(OperationAction.ReadyForRound));
                sound("confirm");
            }, "op-primary");
        }

        private void ShowCountdown(bool canLeave)
        {
            var card = NewCard();
            card.style.alignItems = Align.Center;
            Text(card, descriptor.Title, "op-kicker");
            count = Text(card, "", "op-title");
            count.name = "briefing-countdown";
            var font = Resources.Load<Font>("Media/Fonts/PlexMono");
            if (font) count.style.unityFontDefinition = FontDefinition.FromFont(font);
            if (canLeave) Button(card, "countdown-abandon", "Salir", abandon, "op-secondary");
            lastNumber = -1;
        }

        private void PaintCountdown(int number)
        {
            if (number != lastNumber)
            {
                lastNumber = number;
                count.text = number > 0 ? number.ToString() : "INICIAR";
                sound(number > 0 ? "key" : "boot");
                pulseAt = Time.unscaledTimeAsDouble;
            }
            if (reduced) return;
            float pulse = 1 + .16f * (1 - Mathf.Clamp01((float)(Time.unscaledTimeAsDouble - pulseAt) * 3));
            count.style.scale = new Scale(Vector3.one * pulse);
        }

        private static VisualElement Add(VisualElement parent, params string[] classes)
        {
            var element = new VisualElement();
            foreach (string name in classes) element.AddToClassList(name);
            parent.Add(element);
            return element;
        }

        private static Label Text(VisualElement parent, string text, string css)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList(css);
            parent.Add(label);
            return label;
        }

        private static Button Button(VisualElement parent, string name, string text, Action click, string css)
        {
            var button = new Button(click) { name = name, text = text };
            button.AddToClassList(css);
            parent.Add(button);
            return button;
        }

        public void Dispose()
        {
            view?.Dispose();
            if (ownsSession) session.Dispose();
            root.RemoveFromHierarchy();
        }
    }
}
