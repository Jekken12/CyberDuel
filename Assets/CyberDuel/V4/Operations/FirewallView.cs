using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed class FirewallView : IOperationScreen
    {
        private static readonly string[] Routes = { "IDENTIDAD", "DATOS", "SERVICIOS" };
        private static readonly string[] PayloadNames = { "Amenaza básica", "Corrupción", "Señuelo", "Legítimo", "Alta intensidad" };
        private static readonly string[] PayloadSprites = { "28", "36", "34", "08", "37" };
        private static readonly Color AegisIcon = new(.22f, .35f, .4f);
        private static readonly OperationAction[] Decisions = { OperationAction.FirewallAllow,
            OperationAction.FirewallInspect, OperationAction.FirewallBlock };
        private readonly VisualElement root, feed, integrityBar, energyBar;
        private readonly Label clock, integrity, energy, detail, hint, routeStatus;
        private readonly VisualElement[] lanes = new VisualElement[FirewallRules.Channels];
        private readonly Button[] channels = new Button[FirewallRules.Channels];
        private readonly Button[] decisions = new Button[3];
        private readonly Dictionary<int, VisualElement> markers = new();
        private readonly List<int> removed = new();
        private readonly int[] rows = new int[FirewallRules.Channels];
        private readonly List<Button> palette = new();
        private readonly Button send;
        private readonly IOperationSession session;
        private readonly FirewallRules rules;
        private readonly Action<bool> completed;
        private readonly Action<string> sound;
        private readonly bool ghost, reduced;
        private OperationState State => session.State;
        private FirewallState Data => State.firewall;
        private int selected, channel, pointer = -1, dragPacket, seenSent, seenBlocked, seenPassed, seenAllowed, seenPenalty;
        private long observedTime = -1;
        private double observedAt;
        private Vector2 pointerOrigin;
        private VisualElement preview;
        private bool finished, closed;
        private float displayedIntegrity, displayedEnergy;

        public FirewallView(VisualElement host, bool ghost, Action<bool> completed, Action<string> sound,
            bool reduced, IOperationSession session)
        {
            this.session = session;
            this.ghost = ghost;
            this.completed = completed;
            this.sound = sound ?? (_ => { });
            this.reduced = reduced;
            rules = FirewallRules.For(State.expert);
            displayedIntegrity = Data.integrity;
            displayedEnergy = Data.energy;

            root = Box(host, "op-root", "fw-root", ghost ? "op-ghost" : "op-aegis");
            root.name = "firewall";
            root.styleSheets.Add(Resources.Load<StyleSheet>("Operation"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("Firewall"));

            var top = Box(root, "op-top");
            var identity = Box(top, "op-row");
            Picture(identity, "Media/Icons/" + (ghost ? "activity" : "shield"), "op-nav-icon", ghost ? Color.white : AegisIcon);
            Text(identity, ghost ? "GHOST  /  OPS" : "AEGIS  /  SOC", "op-brand");
            Text(identity, "FIREWALL SIEGE", "op-breadcrumb");
            var mode = Box(top, "op-row");
            Text(mode, (session.IsTraining ? "ENTRENAMIENTO · RIVAL AUTOMÁTICO" : "DUELO LAN")
                + (State.expert ? "  /  EXPERTA" : "  /  PRINCIPIANTE"), "op-mode");
            Button(mode, "fw-abandon", "Retirarse", ConfirmExit);

            var main = Box(root, "fw-main");
            var overview = Box(main, "fw-overview");
            var title = Box(overview, "fw-title");
            Text(title, ghost ? "CONTROL DE TRÁFICO" : "PERÍMETRO DEL SERVIDOR", "op-kicker");
            Text(title, ghost ? "Asedio de red" : "Filtrado en tiempo real", "op-subtitle");
            (integrity, integrityBar) = Meter(overview, "INTEGRIDAD DEL SERVIDOR", "fw-integrity");
            (energy, energyBar) = Meter(overview, ghost ? "ENERGÍA DE ENVÍO" : "ENERGÍA DEL RIVAL", "fw-energy");
            var timer = Box(overview, "fw-timer");
            Text(timer, "TIEMPO", "op-kicker");
            clock = Text(timer, "", "op-clock");

            var body = Box(main, "fw-body");
            var board = Box(body, "fw-board");
            var boardHead = Box(board, "fw-board-head");
            Picture(boardHead, "Media/Hardware/02", "fw-router");
            Text(boardHead, "ORIGEN   /   ENLACES SIMULADOS", "op-kicker");
            routeStatus = Text(boardHead, "", "op-caption");
            var network = Box(board, "fw-network");
            var routes = Box(network, "fw-routes");
            for (int i = 0; i < lanes.Length; i++)
            {
                var row = Box(routes, "fw-lane", "fw-lane-" + i);
                Text(row, $"{i + 1:00}  /  {Routes[i]}", "fw-lane-label");
                lanes[i] = Box(row, "fw-track");
                lanes[i].name = "fw-lane-" + i;
                Box(lanes[i], "fw-line").pickingMode = PickingMode.Ignore;
                Box(lanes[i], "fw-line", "fw-line-secondary").pickingMode = PickingMode.Ignore;
            }
            var server = Box(network, "fw-server");
            Picture(server, "Media/Hardware/00", "fw-server-icon");
            Text(server, "SERVIDOR", "op-kicker");
            Text(server, "PROTEGIDO", "op-caption");

            if (!ghost)
            {
                var drop = Box(board, "fw-drops");
                for (int i = 0; i < decisions.Length; i++)
                {
                    int action = i;
                    string[] names = { "Permitir", "Inspeccionar", "Bloquear" };
                    string[] icons = { "check", "eye", "shield" };
                    decisions[i] = Button(drop, "fw-drop-" + i, names[i], () => Decide(action, selected), "fw-drop", icons[i]);
                }
                root.RegisterCallback<PointerMoveEvent>(Drag);
                root.RegisterCallback<PointerUpEvent>(Drop);
                root.RegisterCallback<PointerCaptureOutEvent>(evt => { if (evt.pointerId == pointer) ClearDrag(); });
            }

            var panel = Box(body, "fw-sidebar");
            Text(panel, ghost ? "CATÁLOGO DE ENVÍO" : "POLÍTICA DE SEGURIDAD", "op-kicker");
            if (ghost)
            {
                for (int i = 0; i < PayloadNames.Length; i++)
                {
                    var payload = (FirewallPayload)i;
                    if (!rules.Available(payload)) continue;
                    int captured = i;
                    var button = Button(panel, "fw-payload-" + i, $"{PayloadNames[i]}   ·   {rules.Cost(payload)} E",
                        () => { selected = captured; sound("click"); }, "fw-payload", "Media/Malware/" + PayloadSprites[i]);
                    palette.Add(button);
                }
                var routeSelect = Box(panel, "fw-channels");
                for (int i = 0; i < channels.Length; i++)
                {
                    int route = i;
                    channels[i] = Button(routeSelect, "fw-channel-" + i, $"0{i + 1}", () => { channel = route; sound("click"); });
                }
                send = Button(panel, "fw-send", "Enviar paquete", SendPacket, "op-primary", "send");
                detail = Text(panel, "", "op-caption");
            }
            else
            {
                Text(panel, "Firmado · deja pasar", "fw-policy");
                Text(panel, State.expert ? "Abierto · amenaza oculta o tráfico válido" : "Abierto · posible señuelo", "fw-policy");
                Text(panel, State.expert ? "Alterado · confirma el sello si hay tiempo" : "Alterado · suele indicar amenaza", "fw-policy");
                Text(panel, $"Bloquear tráfico legítimo resta {rules.FalsePositive} de integridad.", "op-caption");
                Text(panel, "INSPECTOR DE PAQUETES", "op-kicker").AddToClassList("fw-inspector-title");
                detail = Text(panel, "", "fw-detail");
            }

            var activity = Box(main, "fw-activity");
            hint = Text(activity, ghost ? "Combina rutas y guarda energía para la siguiente oleada."
                : "Arrastra un paquete a una zona, o selecciónalo y pulsa la acción.", "op-caption");
            feed = Box(activity, "fw-feed");
            Paint();
        }

        public void Tick()
        {
            if (closed || finished) return;
            session.Tick();
            if (State.phase == OperationPhase.Finished)
            {
                ShowResults();
                return;
            }
            Paint();
        }

        private void Paint()
        {
            if (State.nowMs != observedTime)
            {
                observedTime = State.nowMs;
                observedAt = Time.unscaledTimeAsDouble;
            }
            visualTime = State.nowMs + (session.IsTraining ? 0 : Math.Min(100, (Time.unscaledTimeAsDouble - observedAt) * 1000));
            clock.text = $"{Math.Max(0, State.deadlineMs - State.nowMs) / 1000.0:0.0} s";
            integrity.text = $"{Data.integrity * 100 / Data.maxIntegrity} %";
            energy.text = $"{Mathf.FloorToInt(Data.energy)} / {Data.maxEnergy}";
            float blend = reduced ? 1 : Mathf.Clamp01(Time.unscaledDeltaTime * 9);
            displayedIntegrity = Mathf.Lerp(displayedIntegrity, Data.integrity, blend);
            displayedEnergy = Mathf.Lerp(displayedEnergy, Data.energy, blend);
            integrityBar.style.width = Length.Percent(displayedIntegrity * 100 / Data.maxIntegrity);
            energyBar.style.width = Length.Percent(displayedEnergy * 100 / Data.maxEnergy);
            routeStatus.text = $"{Data.traffic.Length} en tránsito   ·   {Data.sent} enviados";
            PaintTraffic();
            PaintFeedback();
            if (ghost) PaintControls();
            else PaintInspector();
        }

        private double visualTime;
        private void PaintTraffic()
        {
            removed.Clear();
            foreach (var id in markers.Keys)
                if (!FindPacket(id, out _)) removed.Add(id);
            foreach (int id in removed)
            {
                markers[id].RemoveFromHierarchy();
                markers.Remove(id);
            }
            Array.Clear(rows, 0, rows.Length);
            foreach (var packet in Data.traffic)
            {
                if (!markers.TryGetValue(packet.id, out var marker))
                {
                    marker = Box(lanes[packet.channel], "fw-packet", "fw-clue-" + (int)packet.clue);
                    marker.name = $"fw-packet-{packet.id}";
                    marker.tooltip = ghost ? PayloadNames[packet.payload] : Clue(packet.clue);
                    Picture(marker, ghost ? "Media/Malware/" + PayloadSprites[packet.payload] : "Media/Icons/file-text",
                        "fw-packet-icon", ghost ? Color.white : AegisIcon);
                    Text(marker, ghost ? $"#{packet.id:00}" : $"#{packet.id:00} {Clue(packet.clue)[..3].ToUpperInvariant()}", "fw-packet-id");
                    if (!ghost)
                    {
                        int id = packet.id;
                        marker.focusable = true;
                        marker.tabIndex = 0;
                        marker.RegisterCallback<PointerDownEvent>(e => BeginDrag(e, id));
                        marker.RegisterCallback<NavigationSubmitEvent>(_ => selected = id);
                    }
                    markers.Add(packet.id, marker);
                }
                float progress = Mathf.Clamp01((float)((visualTime - packet.sent) / (packet.arrival - packet.sent)));
                float width = lanes[packet.channel].resolvedStyle.width;
                if (float.IsFinite(width)) marker.style.left = progress * Mathf.Max(0, width - 88);
                marker.style.top = Length.Percent(rows[packet.channel]++ == 0 ? 3 : 51);
                marker.EnableInClassList("fw-chosen", !ghost && selected == packet.id);
                marker.EnableInClassList("fw-inspecting", packet.inspectEnd > State.nowMs);
            }
        }

        private void PaintControls()
        {
            var payload = (FirewallPayload)selected;
            for (int i = 0; i < palette.Count; i++) palette[i].EnableInClassList("fw-chosen", i == selected);
            for (int i = 0; i < channels.Length; i++) channels[i].EnableInClassList("fw-chosen", i == channel);
            int occupancy = 0;
            foreach (var packet in Data.traffic) if (packet.channel == channel) occupancy++;
            string status = Data.energy < rules.Cost(payload) ? "Recargando energía" :
                occupancy >= FirewallRules.PerChannel ? "Ruta ocupada" :
                State.nowMs < Data.sendAfter ? "Preparando transmisión" : "Listo para enviar";
            send.SetEnabled(status == "Listo para enviar");
            detail.text = $"{Routes[channel]}  ·  {rules.Travel(payload) / 1000f:0.0} s  ·  " +
                (rules.Damage(payload) == 0 ? "Sin daño directo" : $"{rules.Damage(payload)} de daño") + "\n" + status;
        }

        private void PaintInspector()
        {
            bool has = FindPacket(selected, out var packet);
            bool busy = has && packet.inspectEnd > State.nowMs;
            for (int i = 0; i < decisions.Length; i++)
                decisions[i].SetEnabled(has && !busy && (i != 1 || (packet.inspectEnd == 0 && State.nowMs + rules.Inspection < packet.arrival)));
            detail.text = !has ? "Selecciona un paquete en tránsito para ver su ruta, señal y tiempo restante."
                : $"Paquete #{packet.id:00} · {Routes[packet.channel]}\nSeñal: {Clue(packet.clue)}\n" +
                $"Llegada en {Math.Max(0, packet.arrival - State.nowMs) / 1000.0:0.0} s\n" +
                (busy ? "Validación de sello en curso…" : packet.seal switch
                {
                    1 => "Sello verificado · tráfico legítimo",
                    2 => "Sello vacío · señuelo inofensivo",
                    3 => "Sello falsificado · amenaza confirmada",
                    _ => "Sello pendiente de inspección"
                });
        }

        private void PaintFeedback()
        {
            if (Data.falsePositives != seenPenalty)
            {
                TextNotice($"Falso positivo · −{rules.FalsePositive} de integridad"); sound("error");
            }
            else if (Data.threatsThrough != seenPassed)
            {
                TextNotice("Amenaza recibida · integridad reducida"); sound("attack");
            }
            else if (Data.blocked != seenBlocked)
            {
                TextNotice("Paquete bloqueado antes de llegar al servidor"); sound("confirm");
            }
            else if (Data.allowed != seenAllowed)
            {
                TextNotice("Tráfico legítimo recibido"); sound("notify");
            }
            else if (Data.sent != seenSent)
            {
                TextNotice(ghost ? "Paquete en tránsito" : "Alerta · paquete entrante"); sound(ghost ? "transfer" : "alert");
            }
            if (Data.blocked != seenBlocked || Data.threatsThrough != seenPassed || Data.allowed != seenAllowed ||
                (Data.recent.Length > 0 && feed.childCount == 0) ||
                (Data.recent.Length > 0 && feed[0].userData is int head && head != Data.recent[0].id))
            {
                feed.Clear();
                foreach (var packet in Data.recent)
                {
                    var badge = Text(feed, $"#{packet.id:00}  {Verdict(packet.verdict)}", "fw-verdict", "fw-verdict-" + (int)packet.verdict);
                    badge.userData = packet.id;
                    if (!reduced)
                    {
                        badge.style.opacity = .35f;
                        badge.schedule.Execute(() => badge.style.opacity = 1).StartingIn(45);
                    }
                }
            }
            seenSent = Data.sent; seenBlocked = Data.blocked; seenPassed = Data.threatsThrough;
            seenAllowed = Data.allowed; seenPenalty = Data.falsePositives;
        }

        private void TextNotice(string value) => hint.text = value;
        private static string Clue(FirewallClue clue) => clue == FirewallClue.Signed ? "Firmado" :
            clue == FirewallClue.Open ? "Abierto" : "Alterado";
        private static string Verdict(FirewallVerdict verdict) => verdict switch
        {
            FirewallVerdict.Blocked => "BLOQUEADO", FirewallVerdict.Damage => "DAÑO AL SERVIDOR",
            FirewallVerdict.Legitimate => "RECIBIDO  /  LEGÍTIMO", _ => "RECIBIDO  /  SEÑUELO"
        };

        private void SendPacket()
        {
            session.Send(new OperationIntent(OperationAction.FirewallSend, selected, channel));
            Paint();
        }

        private bool FindPacket(int id, out FirewallPacket packet)
        {
            foreach (var item in Data.traffic)
                if (item.id == id) { packet = item; return true; }
            packet = default;
            return false;
        }

        private void Decide(int action, int id)
        {
            if (!FindPacket(id, out var packet) || packet.inspectEnd > State.nowMs)
            {
                TextNotice("El paquete ya salió de la ruta o está en inspección.");
                return;
            }
            if (action == 1 && (packet.inspectEnd != 0 || State.nowMs + rules.Inspection >= packet.arrival))
            {
                TextNotice("El sello ya está disponible o falta tiempo para inspeccionar.");
                return;
            }
            session.Send(new OperationIntent(Decisions[action], id));
            if (action == 1) sound("key");
        }

        private void BeginDrag(PointerDownEvent evt, int id)
        {
            if (evt.button != 0 || pointer >= 0) return;
            selected = dragPacket = id;
            pointerOrigin = evt.position;
            pointer = evt.pointerId;
            root.CapturePointer(pointer);
            evt.StopPropagation();
            PaintInspector();
        }

        private void Drag(PointerMoveEvent evt)
        {
            if (evt.pointerId != pointer || pointer < 0) return;
            var position = (Vector2)evt.position;
            if (preview == null)
            {
                if ((position - pointerOrigin).sqrMagnitude < 64) return;
                preview = Text(root, $"Paquete #{dragPacket:00}", "op-drag");
            }
            Vector2 local = root.WorldToLocal(position);
            preview.style.left = local.x + 12;
            preview.style.top = local.y + 12;
            foreach (var zone in decisions)
                zone.EnableInClassList("op-droppable", zone.worldBound.Contains(position));
        }

        private void Drop(PointerUpEvent evt)
        {
            if (evt.pointerId != pointer || pointer < 0) return;
            if (preview != null)
                for (int i = 0; i < decisions.Length; i++)
                    if (decisions[i].worldBound.Contains(evt.position)) { Decide(i, dragPacket); break; }
            ClearDrag();
        }

        private void ClearDrag()
        {
            int captured = pointer;
            pointer = -1;
            if (captured >= 0 && root.HasPointerCapture(captured)) root.ReleasePointer(captured);
            preview?.RemoveFromHierarchy();
            preview = null;
            foreach (var zone in decisions) zone?.RemoveFromClassList("op-droppable");
        }

        private void ConfirmExit()
        {
            if (root.Q("fw-exit") != null) return;
            var modal = Box(root, "op-modal");
            modal.name = "fw-exit";
            var card = Box(modal, "op-dialog");
            Text(card, "Retirarse de la ronda", "op-subtitle");
            Text(card, "La facción rival recibirá la estrella.", "op-intro");
            var actions = Box(card, "op-row");
            Button(actions, "", "Continuar", modal.RemoveFromHierarchy);
            Button(actions, "", "Retirarme", () =>
            {
                modal.RemoveFromHierarchy();
                session.Send(new OperationIntent(OperationAction.Concede));
            }, "op-primary");
        }

        private void ShowResults()
        {
            finished = true;
            ClearDrag();
            root.Clear();
            bool won = State.ghostWon == ghost;
            sound(won ? "victory" : "defeat");
            string reason = State.outcome switch
            {
                OperationOutcome.Disconnected => "Se perdió la conexión con el rival.",
                OperationOutcome.Conceded => "Una estación se retiró.",
                OperationOutcome.ServerDown => "El servidor perdió toda su integridad.",
                _ => "El servidor siguió disponible al terminar el tiempo."
            };
            var card = OperationView.ResultCard(root, session, won, "Firewall Siege · " + reason);
            var metrics = Box(card, "op-score-row", "fw-result-metrics");
            OperationView.Stat(metrics, "Integridad final", $"{Data.integrity * 100 / Data.maxIntegrity} %");
            OperationView.Stat(metrics, "Enviados", Data.sent.ToString());
            OperationView.Stat(metrics, "Bloqueados", Data.blocked.ToString());
            OperationView.Stat(metrics, "Amenazas recibidas", Data.threatsThrough.ToString());
            OperationView.Stat(metrics, "Legítimos permitidos", Data.allowed.ToString());
            OperationView.Stat(metrics, "Falsos positivos", Data.falsePositives.ToString());
            OperationView.Stat(metrics, "Tiempo", $"{State.nowMs / 1000.0:0.0} s");
            Text(card, "LECCIÓN DE LA OPERACIÓN", "op-kicker");
            Text(card, "Un firewall deja pasar o bloquea tráfico según una política. Inspeccionar ayuda a distinguir amenazas. " +
                "Un falso positivo bloquea tráfico legítimo y puede impedir que otras personas usen el servicio.", "op-lesson");
            OperationView.ResultReturn(card, () => { if (!closed) completed?.Invoke(won); });
        }

        private static (Label, VisualElement) Meter(VisualElement parent, string title, string css)
        {
            var meter = Box(parent, "fw-meter", css);
            Text(meter, title, "op-kicker");
            var label = Text(meter, "", "fw-meter-value");
            var fill = Box(Box(meter, "fw-meter-track"), "fw-meter-fill");
            return (label, fill);
        }

        private static VisualElement Box(VisualElement parent, params string[] classes)
        {
            var element = new VisualElement();
            foreach (string name in classes) element.AddToClassList(name);
            parent.Add(element);
            return element;
        }

        private static Label Text(VisualElement parent, string value, params string[] classes)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore, enableRichText = false };
            foreach (string css in classes) label.AddToClassList(css);
            parent.Add(label);
            return label;
        }

        private static void Picture(VisualElement parent, string sprite, string css, Color? tint = null)
        {
            var image = new Image { sprite = Resources.Load<Sprite>(sprite), scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore };
            image.tintColor = tint ?? Color.white;
            image.AddToClassList(css);
            parent.Add(image);
        }

        private static Button Button(VisualElement parent, string name, string title, Action click,
            string css = null, string icon = null)
        {
            var button = new Button(click) { name = name };
            if (css != null) button.AddToClassList(css);
            if (icon == null) button.text = title;
            else
            {
                button.AddToClassList("fw-icon-button");
                Picture(button, icon.StartsWith("Media/", StringComparison.Ordinal) ? icon : "Media/Icons/" + icon,
                    "fw-button-icon", css == "fw-drop" ? AegisIcon : Color.white);
                Text(button, title, "fw-button-label");
            }
            parent.Add(button);
            return button;
        }

        public void Dispose()
        {
            closed = true;
            ClearDrag();
            root.RemoveFromHierarchy();
        }
    }
}
