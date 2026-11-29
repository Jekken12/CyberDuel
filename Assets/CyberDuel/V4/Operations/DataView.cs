using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed class DataView : IOperationScreen
    {
        private readonly VisualElement root, pool, energyFill, progressFill;
        private readonly Label clock, energy, progress, notice, detail, original, rebuilt, verdict;
        private readonly Button primary, secondary, tertiary, verify;
        private readonly FragmentCard[] cards = new FragmentCard[DataRules.MaxFragments];
        private readonly Button[] slots;
        private readonly Label[] slotNames;
        private readonly IOperationSession session;
        private readonly DataRules rules;
        private readonly Action<bool> complete;
        private readonly Action<string> sound;
        private readonly bool ghost, reduced;
        private OperationState State => session.State;
        private DataState Board => State.data;
        private int selected, pointer = -1, dragged, seenDisruptions, seenAttempts, seenRevision;
        private Vector2 pointerOrigin;
        private Label preview;
        private bool closed, finished;
        private float energyShown, progressShown;

        private sealed class FragmentCard
        {
            public VisualElement box;
            public Image art;
            public Label id, code, hint, status;
            public int fragmentId;
            public string media;
        }

        public DataView(VisualElement host, bool ghost, Action<bool> complete, Action<string> sound,
            bool reduced, IOperationSession session)
        {
            this.session = session;
            this.ghost = ghost;
            this.complete = complete;
            this.sound = sound ?? (_ => { });
            this.reduced = reduced;
            rules = DataRules.For(State.expert);
            energyShown = Board.energy;
            root = Box(host, "op-root", "dc-root", ghost ? "op-ghost" : "op-aegis");
            root.name = "data-corruption";
            root.styleSheets.Add(Resources.Load<StyleSheet>("Operation"));
            root.styleSheets.Add(Resources.Load<StyleSheet>("DataCorruption"));

            var top = Box(root, "op-top");
            var brand = Box(top, "op-row");
            Icon(brand, "Media/Crypto/06", "op-nav-icon");
            Text(brand, ghost ? "GHOST  /  OPS" : "AEGIS  /  SOC", "op-brand");
            Text(brand, "DATA CORRUPTION", "op-breadcrumb");
            var mode = Box(top, "op-row");
            Text(mode, (session.IsTraining ? "ENTRENAMIENTO · RIVAL AUTOMÁTICO" : "DUELO LAN") +
                (State.expert ? "  /  EXPERTA" : "  /  PRINCIPIANTE"), "op-mode");
            ButtonFor(mode, "dc-abandon", "Retirarse", ConfirmExit);

            var main = Box(root, "dc-main");
            var header = Box(main, "dc-header");
            var title = Box(header, "dc-heading");
            Text(title, ghost ? "INTERVENCIÓN DE BLOQUES" : "RESTAURACIÓN DE ARCHIVOS", "op-kicker");
            Text(title, ghost ? "Sabotaje de integridad" : "Reconstrucción de integridad", "op-subtitle");
            (progress, progressFill) = Meter(header, "BLOQUES ENCAJADOS", "dc-progress");
            (energy, energyFill) = Meter(header, ghost ? "ENERGÍA DE GHOST" : "ENERGÍA DEL RIVAL", "dc-energy");
            var timer = Box(header, "dc-timer");
            Text(timer, "TIEMPO", "op-kicker");
            clock = Text(timer, "", "op-clock");

            var body = Box(main, "dc-body");
            var left = Box(body, "dc-surface", "dc-tray");
            var trayHead = Box(left, "dc-panel-head", "op-row");
            Icon(trayHead, "Media/Hardware/07", "dc-panel-icon");
            var trayTitle = Box(trayHead);
            Text(trayTitle, "BANDEJA DE FRAGMENTOS", "op-kicker");
            Text(trayTitle, ghost ? "Selecciona un original para alterarlo." :
                "Compara tramo y clave corta. Arrastra o usa las ranuras.", "op-caption");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("dc-scroll");
            left.Add(scroll);
            pool = Box(scroll, "dc-pool");
            pool.name = "dc-pool";
            for (int i = 0; i < cards.Length; i++) cards[i] = MakeCard();
            detail = Text(left, "", "dc-detail");

            var container = Box(body, "dc-surface", "dc-container");
            var containerHead = Box(container, "dc-panel-head", "op-row");
            Icon(containerHead, "Media/Hardware/05", "dc-panel-icon");
            var containerTitle = Box(containerHead);
            Text(containerTitle, "CONTENEDOR DE RECUPERACIÓN", "op-kicker");
            Text(containerTitle, "Manifiesto de tramos y claves, en orden", "op-caption");
            slots = new Button[Board.slots.Length];
            slotNames = new Label[slots.Length];
            var rack = Box(container, "dc-rack");
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                slots[i] = ButtonFor(rack, "dc-slot-" + i, "", () => ChooseSlot(index), "dc-slot");
                Text(slots[i], $"TRAMO {i + 1:00}   ·   CLAVE {Board.clues[i]:00}", "dc-slot-clue");
                slotNames[i] = Text(slots[i], "", "dc-slot-value");
                if (!ghost)
                    slots[i].RegisterCallback<PointerDownEvent>(evt =>
                    {
                        if (Board.slots[index] != 0) BeginDrag(evt, Board.slots[index], true);
                    });
            }

            var controls = Box(container, "dc-controls");
            if (ghost)
            {
                primary = ButtonFor(controls, "dc-damage", $"Corromper · {DataRules.DamageCost} E", () => Act(OperationAction.DataDamage));
                secondary = ButtonFor(controls, "dc-decoy", $"Señuelo · {DataRules.DecoyCost} E", () => Act(OperationAction.DataDecoy));
                tertiary = ButtonFor(controls, "dc-shuffle", $"Desordenar · {DataRules.ShuffleCost} E", () => Act(OperationAction.DataShuffle));
            }
            else
            {
                primary = ButtonFor(controls, "dc-repair", "Restaurar", () => Act(OperationAction.DataRepair));
                secondary = ButtonFor(controls, "dc-shield", "Proteger", () => Act(OperationAction.DataShield));
                tertiary = ButtonFor(controls, "dc-remove", "Retirar", () => Act(OperationAction.DataRemove));
                verify = ButtonFor(container, "dc-verify", "Comprobar SHA-256",
                    () => session.Send(new OperationIntent(OperationAction.DataVerify)), "op-primary");
                root.RegisterCallback<PointerMoveEvent>(Drag);
                root.RegisterCallback<PointerUpEvent>(Drop);
                root.RegisterCallback<PointerCaptureOutEvent>(evt => { if (evt.pointerId == pointer) ClearDrag(); });
            }

            var lower = Box(main, "dc-lower");
            (original, rebuilt) = HashPanel(lower);
            var feedback = Box(lower, "dc-feedback");
            verdict = Text(feedback, "", "op-kicker");
            notice = Text(feedback, ghost ? "Cada alteración se puede usar una vez por bloque." :
                $"Cada verificación incorrecta resta {rules.Penalty / 1000.0:0.#} s.", "op-caption");
            Paint();
        }

        private FragmentCard MakeCard()
        {
            var card = new FragmentCard { box = Box(pool, "dc-fragment") };
            var header = Box(card.box, "op-row");
            card.art = Icon(header, "Media/Malware/08", "dc-fragment-icon");
            card.id = Text(header, "", "dc-fragment-id");
            card.code = Text(card.box, "", "dc-code");
            card.hint = Text(card.box, "", "dc-card-clue");
            card.status = Text(card.box, "", "dc-status");
            card.box.focusable = true;
            card.box.tabIndex = 0;
            card.box.RegisterCallback<NavigationSubmitEvent>(_ => Select(card.fragmentId));
            card.box.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || card.fragmentId == 0) return;
                if (ghost) Select(card.fragmentId);
                else BeginDrag(evt, card.fragmentId, false);
            });
            return card;
        }

        public void Tick()
        {
            if (finished || closed) return;
            session.Tick();
            if (State.phase == OperationPhase.Finished)
            {
                ShowResult();
                return;
            }
            Paint();
        }

        private void Paint()
        {
            int filled = 0, decoys = 0, visible = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                int id = Board.slots[i];
                bool occupied = Find(id, out var item);
                if (occupied) filled++;
                slots[i].EnableInClassList("dc-selected", id != 0 && id == selected);
                slots[i].EnableInClassList("dc-filled", occupied);
                slots[i].EnableInClassList("dc-guarded", occupied && item.shieldUntil > State.nowMs);
                slotNames[i].text = occupied ? $"#{id:00}   {item.bytes}" +
                    (item.shieldUntil > State.nowMs ? "   ·   PROTEGIDO" : "") : "Vacío";
            }
            foreach (var item in Board.fragments)
            {
                if (item.decoy) decoys++;
                if (Array.IndexOf(Board.slots, item.id) >= 0) continue;
                Bind(cards[visible++], item);
            }
            for (int i = visible; i < cards.Length; i++)
            {
                cards[i].fragmentId = 0;
                cards[i].box.name = "";
                cards[i].box.style.display = DisplayStyle.None;
            }

            clock.text = $"{Math.Max(0, State.deadlineMs - State.nowMs) / 1000.0:0.0} s";
            progress.text = $"{filled} / {slots.Length}";
            energy.text = $"{Mathf.FloorToInt(Board.energy)} / {DataRules.MaxEnergy}";
            float blend = reduced ? 1 : Mathf.Clamp01(Time.unscaledDeltaTime * 10);
            energyShown = Mathf.Lerp(energyShown, Board.energy, blend);
            progressShown = Mathf.Lerp(progressShown, filled, blend);
            energyFill.style.width = Length.Percent(energyShown * 100 / DataRules.MaxEnergy);
            progressFill.style.width = Length.Percent(progressShown * 100 / slots.Length);
            original.text = FormatHash(Board.originalHash);
            rebuilt.text = FormatHash(Board.rebuiltHash);
            verdict.text = Board.attempts == 0 ? "VERIFICACIÓN PENDIENTE" :
                Board.verifiedCurrent ? "SHA-256 NO COINCIDE" : "ÚLTIMO INTENTO · TABLERO MODIFICADO";
            PaintActions(filled, decoys);
            PaintFeedback();
        }

        private void Bind(FragmentCard card, DataFragment item)
        {
            card.fragmentId = item.id;
            card.box.name = "dc-fragment-" + item.id;
            card.box.style.display = DisplayStyle.Flex;
            card.box.EnableInClassList("dc-selected", item.id == selected);
            card.box.EnableInClassList("dc-damaged", item.damaged);
            card.box.EnableInClassList("dc-guarded", item.shieldUntil > State.nowMs);
            string sprite = item.damaged ? "Media/Malware/13" : ghost && item.decoy ? "Media/Malware/34" : "Media/Malware/08";
            if (card.media != sprite)
            {
                card.media = sprite;
                card.art.sprite = Resources.Load<Sprite>(sprite);
            }
            card.id.text = $"BLOQUE #{item.id:00}";
            card.code.text = item.bytes;
            card.hint.text = $"TRAMO {item.trace + 1:00} · CLAVE {DataReferee.Clue(item.bytes):00}";
            card.status.text = Status(item);
        }

        private string Status(DataFragment item) => item.repairAt > State.nowMs ? "RESTAURANDO…" :
            item.damaged ? "DAÑADO" : ghost && item.decoy ? "SEÑUELO" :
            item.shieldUntil > State.nowMs ? "PROTEGIDO" : "DISPONIBLE";

        private void PaintActions(int filled, int decoys)
        {
            bool has = Find(selected, out var current);
            bool placed = has && Array.IndexOf(Board.slots, selected) >= 0;
            if (ghost)
            {
                bool ready = has && !current.decoy && !current.damaged &&
                    current.shieldUntil <= State.nowMs && Board.actionAt <= State.nowMs;
                primary.SetEnabled(ready && !current.damagedOnce && Board.energy >= DataRules.DamageCost);
                secondary.SetEnabled(ready && !current.copiedOnce && decoys < rules.Decoys && Board.energy >= DataRules.DecoyCost);
                tertiary.SetEnabled(ready && !current.movedOnce && Board.energy >= DataRules.ShuffleCost);
                detail.text = has ? $"Bloque #{selected:00} · {Status(current)} · " +
                    (current.shieldUntil > State.nowMs ? $"Escudo {(current.shieldUntil - State.nowMs) / 1000.0:0.0} s" :
                    Board.actionAt > State.nowMs ? "Recargando herramientas" : "Consulta el estado de cada herramienta") :
                    "Los fragmentos protegidos o dañados se deben dejar pasar. Elige otro objetivo.";
            }
            else
            {
                primary.SetEnabled(has && current.damaged && current.repairAt == 0);
                secondary.SetEnabled(placed && !current.shieldUsed && current.shieldUntil <= State.nowMs);
                tertiary.SetEnabled(placed);
                verify.SetEnabled(filled == slots.Length && !Board.verifiedCurrent);
                detail.text = has ? $"Bloque #{selected:00} · Tramo {current.trace + 1:00} · Clave {DataReferee.Clue(current.bytes):00} · " +
                    (current.repairAt > State.nowMs ? $"Restaurando {(current.repairAt - State.nowMs) / 1000.0:0.0} s" :
                    current.shieldUntil > State.nowMs ? $"Protegido {(current.shieldUntil - State.nowMs) / 1000.0:0.0} s" : Status(current)) :
                    "La clave corta es una pista. SHA-256 decide si el archivo recuperado coincide.";
            }
        }

        private void PaintFeedback()
        {
            if (Board.attempts != seenAttempts)
                Signal($"No coincide · −{rules.Penalty / 1000.0:0.#} s. Revisa las claves y el orden.", "error");
            else if (Board.disruptions != seenDisruptions)
                Signal(ghost ? "Alteración aplicada al tablero de AEGIS." : "Alerta · cambiaron los fragmentos de recuperación.", "alert");
            else if (Board.revision != seenRevision)
                Signal("Contenedor actualizado.", "confirm");
            seenAttempts = Board.attempts;
            seenDisruptions = Board.disruptions;
            seenRevision = Board.revision;
        }

        private void Signal(string text, string clip)
        {
            notice.text = text;
            sound(clip);
            if (reduced) return;
            notice.style.opacity = .3f;
            notice.schedule.Execute(() => notice.style.opacity = 1).StartingIn(45);
        }

        private bool Find(int id, out DataFragment item)
        {
            foreach (var fragment in Board.fragments)
                if (fragment.id == id) { item = fragment; return true; }
            item = default;
            return false;
        }

        private void Select(int id)
        {
            selected = id;
            sound("click");
        }

        private void Act(OperationAction action)
        {
            if (selected == 0) return;
            session.Send(new OperationIntent(action, selected));
            if (action == OperationAction.DataRepair || action == OperationAction.DataShield) sound("key");
        }

        private void ChooseSlot(int index)
        {
            int id = Board.slots[index];
            if (!ghost && selected != 0 && selected != id)
                Place(selected, index);
            else if (id != 0) Select(id);
        }

        private void Place(int id, int index)
        {
            if (!Find(id, out var item) || item.damaged)
            {
                Signal("Restaura el fragmento dañado antes de colocarlo.", "error");
                return;
            }
            session.Send(new OperationIntent(OperationAction.DataPlace, id, index));
            selected = 0;
        }

        private void BeginDrag(PointerDownEvent evt, int id, bool fromSlot)
        {
            if (evt.button != 0 || pointer >= 0) return;
            if (!fromSlot || selected == 0 || selected == id) Select(id);
            dragged = id;
            pointerOrigin = evt.position;
            pointer = evt.pointerId;
            root.CapturePointer(pointer);
            evt.StopImmediatePropagation();
        }

        private void Drag(PointerMoveEvent evt)
        {
            if (pointer < 0 || evt.pointerId != pointer) return;
            Vector2 position = evt.position;
            if (preview == null)
            {
                if ((position - pointerOrigin).sqrMagnitude < 64) return;
                preview = Text(root, $"Bloque #{dragged:00}", "op-drag");
            }
            Vector2 local = root.WorldToLocal(position);
            preview.style.left = local.x + 12;
            preview.style.top = local.y + 12;
            foreach (var slot in slots) slot.EnableInClassList("op-droppable", slot.worldBound.Contains(position));
        }

        private void Drop(PointerUpEvent evt)
        {
            if (pointer < 0 || evt.pointerId != pointer) return;
            int slot = Array.FindIndex(slots, element => element.worldBound.Contains(evt.position));
            if (preview != null)
            {
                if (slot >= 0) Place(dragged, slot);
                else if (pool.worldBound.Contains(evt.position))
                    session.Send(new OperationIntent(OperationAction.DataRemove, dragged));
            }
            else if (slot >= 0) ChooseSlot(slot);
            ClearDrag();
        }

        private void ClearDrag()
        {
            int captured = pointer;
            pointer = -1;
            if (captured >= 0 && root.HasPointerCapture(captured)) root.ReleasePointer(captured);
            preview?.RemoveFromHierarchy();
            preview = null;
            foreach (var slot in slots) slot.RemoveFromClassList("op-droppable");
        }

        private void ConfirmExit()
        {
            if (root.Q("dc-exit") != null) return;
            var modal = Box(root, "op-modal");
            modal.name = "dc-exit";
            var card = Box(modal, "op-dialog");
            Text(card, "Retirarse de la ronda", "op-subtitle");
            Text(card, "La facción rival recibirá la estrella.", "op-intro");
            var row = Box(card, "op-row");
            ButtonFor(row, "", "Continuar", modal.RemoveFromHierarchy);
            ButtonFor(row, "", "Retirarme", () =>
            {
                modal.RemoveFromHierarchy();
                session.Send(new OperationIntent(OperationAction.Concede));
            }, "op-primary");
        }

        private void ShowResult()
        {
            finished = true;
            ClearDrag();
            root.Clear();
            bool won = State.ghostWon == ghost;
            sound(won ? "victory" : "defeat");
            string reason = State.outcome switch
            {
                OperationOutcome.IntegrityRestored => "Los dos hashes coinciden. El archivo recuperó su integridad.",
                OperationOutcome.IntegrityTimedOut => "Se agotó el tiempo sin verificar el archivo.",
                OperationOutcome.Disconnected => "Se perdió la conexión con el rival.",
                _ => "Una estación se retiró."
            };
            var card = OperationView.ResultCard(root, session, won, "Data Corruption · " + reason);
            var (expected, actual) = HashPanel(card);
            expected.text = FormatHash(Board.originalHash);
            actual.text = FormatHash(Board.rebuiltHash);
            var stats = Box(card, "op-score-row");
            OperationView.Stat(stats, "Intentos", Board.attempts.ToString());
            OperationView.Stat(stats, "Incorrectos", Board.mistakes.ToString());
            OperationView.Stat(stats, "Alteraciones", Board.disruptions.ToString());
            Text(card, "LECCIÓN DE LA OPERACIÓN", "op-kicker");
            Text(card, "Un archivo íntegro conserva todos sus bytes en el orden original. La corrupción puede cambiar un solo byte. " +
                "SHA-256 calcula una huella del contenido para detectar ese cambio.", "op-lesson");
            OperationView.ResultReturn(card, () => { if (!closed) complete?.Invoke(won); });
        }

        private static string FormatHash(string hash) =>
            string.IsNullOrEmpty(hash) ? "Sin comprobar" : hash.Insert(32, "\n");

        private static (Label, Label) HashPanel(VisualElement parent)
        {
            var row = Box(parent, "dc-hashes");
            var left = Box(row, "dc-hash");
            var right = Box(row, "dc-hash");
            Text(left, "SHA-256 ORIGINAL", "op-kicker");
            Text(right, "SHA-256 RECONSTRUIDO", "op-kicker");
            return (Text(left, "", "dc-hash-code"), Text(right, "", "dc-hash-code"));
        }

        private static (Label, VisualElement) Meter(VisualElement parent, string title, string css)
        {
            var item = Box(parent, "dc-meter", css);
            Text(item, title, "op-kicker");
            var value = Text(item, "", "dc-meter-value");
            return (value, Box(Box(item, "dc-track"), "dc-fill"));
        }

        private static VisualElement Box(VisualElement parent, params string[] classes)
        {
            var box = new VisualElement();
            foreach (var css in classes) box.AddToClassList(css);
            parent.Add(box);
            return box;
        }

        private static Label Text(VisualElement parent, string value, string css)
        {
            var label = new Label(value) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList(css);
            if (css == "dc-code" || css == "dc-hash-code")
            {
                var mono = Resources.Load<Font>("Media/Fonts/PlexMono");
                if (mono) label.style.unityFontDefinition = FontDefinition.FromFont(mono);
            }
            parent.Add(label);
            return label;
        }

        private static Image Icon(VisualElement parent, string resource, string css)
        {
            var image = new Image { sprite = Resources.Load<Sprite>(resource), scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore };
            image.AddToClassList(css);
            parent.Add(image);
            return image;
        }

        private static Button ButtonFor(VisualElement parent, string name, string value, Action action, string css = null)
        {
            var button = new Button(action) { name = name, text = value };
            if (css != null) button.AddToClassList(css);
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
