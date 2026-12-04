using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed partial class OperationView : IOperationScreen
    {
        private readonly bool ghost, expert, reducedEffects, ownsSession;
        private readonly Action<bool> completed;
        private readonly Action<string> sound;
        private readonly VisualElement root;
        private readonly IOperationSession session;
        private DeliveryManifest manifest;
        private OperationState State => session.State;
        private OperationPhase previousPhase;
        private static bool? previousTrainingWinner;
        private bool built, closed, resultShown;
        private long lastNoise;
        private double nextPaint;
        private Label clock, phaseText, rival, notice, jamTime;
        private Button charge;
        private VisualElement main, noise, timeBar, jamRow;
        private Sprite interferenceSprite;

        public OperationView(VisualElement host, bool ghost, bool expert, Action<bool> completed,
            Action<string> sound, bool reducedEffects)
            : this(host, ghost, expert, completed, sound, reducedEffects, null) { }

        public OperationView(VisualElement host, bool ghost, bool expert, Action<bool> completed,
            Action<string> sound, bool reducedEffects, IOperationSession session)
        {
            this.ghost = ghost;
            this.expert = expert;
            this.reducedEffects = reducedEffects;
            this.completed = completed;
            this.sound = sound ?? (_ => { });
            ownsSession = session == null;
            this.session = session ?? CreateTraining(ghost, expert);
            root = Panel(host, "op-root");
            root.name = "operation";
            root.AddToClassList(ghost ? "op-ghost" : "op-aegis");
            var styles = Resources.Load<StyleSheet>("Operation");
            if (styles != null) root.styleSheets.Add(styles);
            Tick();
        }

        public static TrainingOperationSession CreateTraining(bool ghost, bool expert, bool briefing = false) =>
            new TrainingOperationSession(ghost, expert, previousTrainingWinner == true,
                previousTrainingWinner == false, briefing: briefing);

        public void Tick()
        {
            if (closed) return;
            session.Tick();
            if (State == null) return;
            if (!built)
            {
                manifest = new DeliveryManifest(State.seed, State.expert);
                Build();
                built = true;
            }
            if (Time.unscaledTimeAsDouble < nextPaint && State.phase == previousPhase) return;
            nextPaint = Time.unscaledTimeAsDouble + 0.05;
            Paint();
        }

        private void Build()
        {
            var top = Panel(root, "op-top");
            var brand = Panel(top, "op-row");
            Icon(brand, ghost ? "terminal" : "shield", "op-nav-icon");
            Text(brand, ghost ? "GHOST   /   OPS" : "AEGIS   /   SOC", "op-brand");
            Text(brand, "MALWARE DELIVERY", "op-breadcrumb");
            var system = Panel(top, "op-row");
            Text(system, session.IsTraining ? "ENTRENAMIENTO LOCAL" : "DUELO LAN", "op-mode");
            Text(system, expert ? "EXPERTO" : "PRINCIPIANTE", "op-mode");
            Btn(system, "Retirarse", "op-quiet", ConfirmConcede).name = "op-abandon";
            main = Panel(root, "op-main");
            var head = Panel(main, "op-head");
            var title = Panel(head, "op-head-title");
            Text(title, ghost ? "EXPLORADOR DE ARCHIVOS" : "TERMINAL DE CONTENCIÓN", "op-kicker");
            Text(title, ghost ? "Ensamblaje de paquete" : "Protocolo de defensa", "op-title");
            Text(title, ghost ? "Identifica los módulos del manifiesto y envíalos en el orden solicitado."
                : "Activa las cuatro capas antes de que el paquete llegue al terminal.", "op-intro");
            var timer = Panel(head, "op-timer");
            phaseText = Text(timer, "LÍMITE DE RONDA", "op-kicker");
            clock = Text(timer, "", "op-clock");
            clock.name = "op-clock";
            timeBar = Panel(Panel(timer, "op-track"), "op-progress");
            var body = Panel(main, "op-body");
            if (ghost) BuildExplorer(body); else BuildTerminal(body);
            var foot = Panel(main, "op-foot");
            var report = Panel(foot, "op-status");
            notice = Text(report, session.IsTraining ? "Rival de práctica activo en este equipo." : "Árbitro de la sala conectado.", "op-status-text");
            rival = Text(report, "", "op-caption");
            charge = Btn(foot, "Aplicar interferencia", "op-secondary", () => Send(OperationAction.Jam));
            charge.name = "op-jam";
            jamRow = Panel(root, "op-interrupt");
            jamTime = Text(jamRow, "", "op-status-text");
            Btn(jamRow, "Filtrar ruido", "op-secondary", () => Send(OperationAction.Counter)).name = "op-counter";
            noise = Panel(root, "op-noise");
            noise.pickingMode = PickingMode.Ignore;
            if (interferenceSprite != null) noise.style.backgroundImage = new StyleBackground(interferenceSprite);
        }

        public void SetInterferenceSprite(Sprite sprite)
        {
            interferenceSprite = sprite;
            if (noise != null && sprite != null) noise.style.backgroundImage = new StyleBackground(sprite);
        }

        private void ConfirmConcede()
        {
            if (State.phase == OperationPhase.Finished || root.Q("op-confirm") != null) return;
            var dialog = Panel(root, "op-modal");
            dialog.name = "op-confirm";
            var card = Panel(dialog, "op-dialog");
            Text(card, "Retirarse de la ronda", "op-subtitle");
            Text(card, "El adversario recibirá la estrella de esta operación.", "op-intro");
            var buttons = Panel(card, "op-row");
            Btn(buttons, "Continuar jugando", "op-secondary", () => dialog.RemoveFromHierarchy());
            Btn(buttons, "Retirarme", "op-primary", () => { dialog.RemoveFromHierarchy(); Send(OperationAction.Concede); });
        }

        private void Paint()
        {
            if (State.phase == OperationPhase.Finished)
            {
                if (!resultShown) Results();
                previousPhase = State.phase;
                return;
            }
            bool transfer = State.phase == OperationPhase.Transfer;
            long remaining = Math.Max(0, (transfer ? State.arrivalMs : State.deadlineMs) - State.nowMs);
            phaseText.text = transfer ? "LLEGADA DEL PAQUETE" : "LÍMITE DE RONDA";
            clock.text = transfer ? (remaining / 1000.0).ToString("0.0") + " s" :
                TimeSpan.FromMilliseconds(remaining + 999).ToString(@"mm\:ss");
            timeBar.style.width = Length.Percent(100f * remaining / (transfer ? MalwareReferee.TransferMs : State.deadlineMs));
            int packed = 0;
            foreach (var slot in State.slots) if (slot >= 0) packed++;
            rival.text = ghost ? $"AEGIS  /  {State.commandsDone} de {manifest.Commands.Length} capas activas"
                : $"GHOST  /  {packed} de {State.slots.Length} módulos preparados";
            if (transfer && previousPhase != State.phase)
            {
                notice.text = ghost ? "Paquete validado. Transferencia en curso." : "Alerta de entrada. Completa la defensa antes de la recepción.";
                sound(ghost ? "transfer" : "alert");
            }
            if (ghost) PaintExplorer(transfer); else PaintTerminal();
            bool hasCharge = ghost ? State.ghostCharge : State.aegisCharge;
            charge.text = hasCharge ? "Interferencia   ·   1 carga" : "Interferencia   ·   0 cargas";
            charge.SetEnabled(hasCharge);
            long noiseUntil = ghost ? State.ghostNoiseUntil : State.aegisNoiseUntil;
            bool jammed = noiseUntil > State.nowMs;
            jamRow.style.display = jammed ? DisplayStyle.Flex : DisplayStyle.None;
            noise.style.display = jammed && !reducedEffects ? DisplayStyle.Flex : DisplayStyle.None;
            if (jammed)
            {
                if (noiseUntil != lastNoise) sound("interference");
                jamTime.text = $"Interferencia de señal   ·   {(noiseUntil - State.nowMs) / 1000.0:0.0} s";
            }
            lastNoise = noiseUntil;
            previousPhase = State.phase;
        }

        private void Results()
        {
            resultShown = true;
            root.Clear();
            if (session.IsTraining) previousTrainingWinner = State.ghostWon;
            bool won = State.ghostWon == ghost;
            sound(won ? "victory" : "defeat");
            string detail = State.outcome switch
            {
                OperationOutcome.PackageArrived => "El paquete llegó antes de que AEGIS completara la contención.",
                OperationOutcome.DefenseReady => "AEGIS activó las cuatro capas a tiempo y protegió la estación.",
                OperationOutcome.AttackTimedOut => "El plazo terminó antes de que GHOST enviara un paquete válido.",
                OperationOutcome.Disconnected => "La desconexión del adversario resolvió el encuentro.",
                _ => "Una estación se retiró de la operación."
            };
            var card = ResultCard(root, session, won, detail);
            var stats = Panel(card, "op-score-row");
            Stat(stats, "Precisión AEGIS", State.Accuracy + " %");
            Stat(stats, "Puntos AEGIS", State.Points.ToString());
            Stat(stats, "Paquetes rechazados", State.rejectedPackages.ToString());
            Text(card, "LECCIÓN DE LA OPERACIÓN", "op-kicker");
            Text(card, "Inspeccionar los metadatos ayuda a detectar un paquete inesperado. Un cortafuegos limita conexiones y la cuarentena aísla archivos para analizarlos.", "op-lesson");
            if (session.IsTraining)
                Text(card, "La facción ganadora obtiene una carga de interferencia para la próxima ronda.", "op-caption");
            ResultReturn(card, () => { if (!closed) completed?.Invoke(won); });
        }

        internal static VisualElement ResultCard(VisualElement root, IOperationSession session, bool won, string detail)
        {
            var card = Panel(root, "op-result");
            card.name = "op-results";
            Text(card, session.IsTraining ? "ENTRENAMIENTO   /   RESULTADO" : "DUELO LAN   /   RESULTADO", "op-kicker");
            var award = Panel(card, "op-award");
            Icon(award, "star", "op-medal");
            Text(award, "+1 ESTRELLA   /   " + (session.State.ghostWon ? "GHOST" : "AEGIS"), "op-award-name");
            Text(card, won ? "Operación ganada" : "Operación perdida", "op-title");
            Text(card, detail, "op-intro");
            return card;
        }

        internal static void ResultReturn(VisualElement card, Action action) =>
            Btn(card, "Volver al escritorio", "op-primary", action).name = "op-return";

        private void Send(OperationAction action, int value = 0)
        {
            if (closed || State.phase == OperationPhase.Finished) return;
            session.Send(new OperationIntent(action, value));
            nextPaint = 0;
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            if (ownsSession) session.Dispose();
            root.RemoveFromHierarchy();
        }

        private static VisualElement Panel(VisualElement parent, string cls)
        {
            var element = new VisualElement();
            element.AddToClassList(cls);
            parent.Add(element);
            return element;
        }

        private static Label Text(VisualElement parent, string value, string cls)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList(cls);
            parent.Add(label);
            return label;
        }

        private static Button Btn(VisualElement parent, string title, string cls, Action action)
        {
            var button = new Button(action) { text = title };
            button.AddToClassList(cls);
            parent.Add(button);
            return button;
        }

        internal static void Stat(VisualElement parent, string title, string value)
        {
            var item = Panel(parent, "op-stat");
            Text(item, value, "op-stat-value");
            Text(item, title, "op-caption");
        }

        private static Image Icon(VisualElement parent, string key, string cls)
        {
            var img = new Image { sprite = Resources.Load<Sprite>("Media/Icons/" + key), scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore };
            img.AddToClassList(cls);
            parent.Add(img);
            return img;
        }
    }
}
