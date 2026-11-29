using System;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed partial class OperationView
    {
        private TextField terminal;
        private Label target, history, accuracy, points, commandTitle, commandHint;
        private Label[] layers;
        private int lastCommand = -1, lastRejectedCommand, lastErrors;
        private bool submitPending;
        private double submittedAt;

        private void BuildTerminal(VisualElement body)
        {
            var console = Panel(body, "op-console");
            console.name = "op-terminal";
            var bar = Panel(console, "op-console-head");
            var id = Panel(bar, "op-row");
            Icon(id, "terminal", "op-nav-icon");
            Text(id, "Terminal", "op-console-title");
            Text(bar, session.IsTraining ? "aegis@relay   /   sesión local" : "aegis@relay   /   duelo LAN", "op-path");
            var transcript = Panel(console, "op-transcript");
            Text(transcript, "REGISTRO DE CONTENCIÓN", "op-console-kicker");
            history = Text(transcript, "", "op-history");
            var entryArea = Panel(console, "op-entry");
            commandTitle = Text(entryArea, "", "op-console-kicker");
            target = Text(entryArea, "", "op-target");
            target.name = "op-target";
            target.enableRichText = true;
            var prompt = Panel(entryArea, "op-prompt");
            Text(prompt, "›", "op-caret");
            terminal = new TextField { name = "op-input", maxLength = 48, multiline = false, isDelayed = false };
            terminal.AddToClassList("op-input");
            terminal.tooltip = "Escribe aquí el comando y pulsa Intro.";
            prompt.Add(terminal);
            terminal.RegisterValueChangedCallback(OnTyped);
            terminal.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
                Submit();
                evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            var commandFoot = Panel(entryArea, "op-command-foot");
            commandHint = Text(commandFoot, "Intro confirma    ·    Retroceso corrige", "op-console-note");
            Btn(commandFoot, "Ejecutar", "op-console-button", Submit).name = "op-submit";

            var monitor = Panel(body, "op-monitor");
            var heading = Panel(monitor, "op-pane-head");
            Text(heading, "CENTRO DE SEGURIDAD", "op-kicker");
            Text(heading, "Capas de defensa", "op-subtitle");
            string[] names = { "Escudo perimetral", "Inspección de entrada", "Cuarentena", "Cierre del cortafuegos" };
            layers = new Label[names.Length];
            var checks = Panel(monitor, "op-checks");
            for (int i = 0; i < names.Length; i++)
            {
                var row = Panel(checks, "op-check");
                Text(row, (i + 1).ToString("00"), "op-check-index");
                Text(row, names[i], "op-check-name");
                layers[i] = Text(row, "Pendiente", "op-check-state");
            }
            var stats = Panel(monitor, "op-metrics");
            var p = Panel(stats, "op-metric");
            points = Text(p, "100", "op-stat-value");
            points.name = "op-points";
            Text(p, "Puntos", "op-caption");
            var a = Panel(stats, "op-metric");
            accuracy = Text(a, "100 %", "op-stat-value");
            Text(a, "Precisión", "op-caption");
            Text(monitor, "Cada carácter incorrecto resta 5 puntos. Puedes corregirlo con Retroceso.", "op-penalty");

            // Both source fonts are assigned by the media importer. Fall back to the shell font if unavailable.
            var mono = Resources.Load<Font>("Media/Fonts/PlexMono");
            if (mono != null)
            {
                console.style.unityFontDefinition = FontDefinition.FromFont(mono);
                clock.style.unityFontDefinition = FontDefinition.FromFont(mono);
            }
            terminal.schedule.Execute(() => { if (!closed && !resultShown) terminal.Focus(); });
        }

        private void OnTyped(ChangeEvent<string> change)
        {
            if (closed || !built || submitPending || State.phase == OperationPhase.Finished)
            {
                terminal.SetValueWithoutNotify(change.previousValue);
                return;
            }
            string prev = change.previousValue ?? "";
            string next = change.newValue ?? "";
            // Native field handles keyboard layouts. Only one new printable character per edit is accepted.
            if (next.Length == prev.Length + 1 && next.StartsWith(prev, StringComparison.Ordinal)
                && next[next.Length - 1] >= 32 && next[next.Length - 1] <= 126)
            {
                Send(OperationAction.Type, next[next.Length - 1]);
                sound("key");
            }
            else if (next.Length < prev.Length && prev.StartsWith(next, StringComparison.Ordinal))
            {
                for (int i = next.Length; i < prev.Length; i++) Send(OperationAction.Backspace);
                sound("key");
            }
            else
            {
                terminal.SetValueWithoutNotify(prev);
                commandHint.text = "Escribe de izquierda a derecha. Retroceso borra el último carácter.";
            }
            terminal.cursorIndex = terminal.value.Length;
            terminal.selectIndex = terminal.value.Length;
            PaintPrompt();
        }

        private void Submit()
        {
            if (closed || State.phase == OperationPhase.Finished || submitPending) return;
            submitPending = true;
            submittedAt = Time.unscaledTimeAsDouble;
            Send(OperationAction.SubmitDefense);
            if (!resultShown) terminal.Focus();
        }

        private void PaintTerminal()
        {
            var current = State.commandsDone;
            if (current != lastCommand)
            {
                if (lastCommand >= 0) sound("confirm");
                lastCommand = current;
                submitPending = false;
                terminal.SetValueWithoutNotify(State.entry);
                var transcript = new StringBuilder("relay  ›  Estación preparada. Canal de defensa abierto.\n");
                for (int i = 0; i < current; i++) transcript.Append("\n  OK   ").Append(manifest.Commands[i]);
                history.text = transcript.ToString();
                commandTitle.text = $"CAPA {current + 1:00}   /   COMANDO REQUERIDO";
                commandHint.text = "Intro confirma    ·    Retroceso corrige";
                for (int i = 0; i < layers.Length; i++)
                {
                    layers[i].text = i < current ? "Activa" : i == current ? "En curso" : "Pendiente";
                    layers[i].parent.EnableInClassList("op-current-check", i == current);
                }
            }
            if (State.rejectedCommands != lastRejectedCommand)
            {
                lastRejectedCommand = State.rejectedCommands;
                submitPending = false;
                terminal.SetValueWithoutNotify(State.entry);
                commandHint.text = "Comando incompleto o incorrecto. Revisa la secuencia.";
                sound("error");
            }
            // An intent refused by a congested LAN must not lock the user's terminal.
            if (submitPending && Time.unscaledTimeAsDouble - submittedAt > 1.5)
            {
                submitPending = false;
                terminal.SetValueWithoutNotify(State.entry);
            }
            if (State.errors != lastErrors)
            {
                if (State.phase != OperationPhase.Transfer)
                    notice.text = $"Carácter incorrecto. Penalización acumulada: −{State.errors * 5} puntos.";
                lastErrors = State.errors;
            }
            points.text = State.Points.ToString();
            accuracy.text = State.Accuracy + " %";
            PaintPrompt();
        }

        private void PaintPrompt()
        {
            if (State.commandsDone >= manifest.Commands.Length) return;
            string command = manifest.Commands[State.commandsDone];
            string input = terminal.value ?? "";
            var line = new StringBuilder();
            for (int i = 0; i < command.Length; i++)
            {
                if (i < input.Length)
                {
                    string tint = input[i] == command[i] ? "#86EABF" : "#FF8E96";
                    line.Append("<color=").Append(tint).Append(">").Append(command[i]).Append("</color>");
                }
                else line.Append(command[i]);
            }
            target.text = line.ToString();
        }
    }
}
