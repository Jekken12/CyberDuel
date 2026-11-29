using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed partial class OperationView
    {
        private VisualElement dropArea, ghostDrag, trash;
        private VisualElement[] tiles, slots;
        private Label[] slotTitles;
        private Label inspectedName, inspectedMeta, transferLabel;
        private Button sendPackage, addSelected;
        private VisualElement transferProgress;
        private int selectedFile, previousRejected;
        private int dragPointer = -1, draggingFile = -1, draggedSlot = -1;
        private Vector2 dragOrigin;

        private void BuildExplorer(VisualElement body)
        {
            var browser = Panel(body, "op-browser");
            var heading = Panel(browser, "op-pane-head");
            var path = Panel(heading, "op-row");
            Icon(path, "folder-open", "op-nav-icon");
            Text(path, "Bóveda de archivos", "op-subtitle");
            Text(heading, "ghost   /   bóveda   /   entrada", "op-path");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("op-scroll");
            browser.Add(scroll);
            var grid = Panel(scroll.contentContainer, "op-grid");
            tiles = new VisualElement[manifest.Files.Length];
            for (int i = 0; i < tiles.Length; i++)
            {
                int id = i;
                var file = manifest.Files[i];
                var tile = Panel(grid, "op-file");
                tiles[i] = tile;
                tile.name = "op-file-" + i;
                tile.focusable = true;
                tile.tooltip = $"{file.Name}  ·  {file.Channel}  ·  {file.Size} KiB  ·  sello {file.Seal}";
                var row = Panel(tile, "op-file-head");
                var img = new Image { sprite = Resources.Load<Sprite>("Media/Malware/" + file.Sprite.ToString("00")),
                    scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                img.AddToClassList("op-file-icon");
                row.Add(img);
                Text(row, file.Size + " KiB", "op-size");
                Text(tile, file.Name, "op-filename");
                Text(tile, file.Channel + "    /    " + file.Seal, "op-caption");
                AttachDrag(tile, id, -1);
                tile.RegisterCallback<FocusInEvent>(_ => SelectFile(id));
                tile.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.Space) return;
                    Insert(id);
                    evt.StopPropagation();
                });
            }
            var inspector = Panel(browser, "op-inspector");
            var info = Panel(inspector, "op-status");
            inspectedName = Text(info, "", "op-inspect-name");
            inspectedMeta = Text(info, "", "op-caption");
            addSelected = Btn(inspector, "Añadir al paquete", "op-secondary", () => Insert(selectedFile));
            addSelected.name = "op-add";

            dropArea = Panel(body, "op-package");
            dropArea.name = "op-package";
            var packageHead = Panel(dropArea, "op-pane-head");
            Text(packageHead, "CARPETA DE ATAQUE", "op-kicker");
            Text(packageHead, "Manifiesto de envío", "op-subtitle");
            Text(packageHead, "Arrastra cada archivo a esta carpeta. Puedes intercambiar dos posiciones.", "op-caption");
            var manifestScroll = new ScrollView(ScrollViewMode.Vertical);
            manifestScroll.AddToClassList("op-scroll");
            dropArea.Add(manifestScroll);
            slots = new VisualElement[manifest.Order.Length];
            slotTitles = new Label[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                var slot = Panel(manifestScroll.contentContainer, "op-slot");
                slots[i] = slot;
                slot.name = "op-slot-" + i;
                Text(slot, (i + 1).ToString("00"), "op-slot-index");
                var lines = Panel(slot, "op-slot-lines");
                Text(lines, manifest.Clue(i, expert), "op-slot-clue");
                slotTitles[i] = Text(lines, "Esperando archivo", "op-slot-name");
                var remove = Btn(slot, "Quitar", "op-remove", () =>
                {
                    Send(OperationAction.RemoveFile, index);
                    sound("drag");
                });
                remove.name = "op-remove-" + i;
                AttachDrag(slot, -1, index);
            }
            var shipping = Panel(dropArea, "op-shipping");
            trash = Panel(shipping, "op-trash");
            Icon(trash, "trash-2", "op-small-icon");
            Text(trash, "Suelta aquí para quitar un módulo", "op-caption");
            transferLabel = Text(shipping, "", "op-caption");
            transferProgress = Panel(Panel(shipping, "op-track"), "op-progress");
            sendPackage = Btn(shipping, "Validar y enviar paquete", "op-primary", () => Send(OperationAction.SubmitPackage));
            sendPackage.name = "op-send";
            SelectFile(0);
        }

        private void SelectFile(int id)
        {
            if (inspectedName == null) return;
            selectedFile = id;
            var file = manifest.Files[id];
            for (int i = 0; i < tiles.Length; i++) tiles[i].EnableInClassList("op-selected", id == i);
            inspectedName.text = file.Name;
            inspectedMeta.text = $"{file.Channel}   ·   {file.Size} KiB   ·   sello {file.Seal}";
        }

        private void Insert(int id)
        {
            if (State.phase != OperationPhase.Live) return;
            Send(OperationAction.InsertFile, id);
            sound("drag");
        }

        private void AttachDrag(VisualElement source, int file, int slot)
        {
            source.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || State.phase != OperationPhase.Live || dragPointer != -1) return;
                // The slot action has its own click handling.
                if (slot >= 0 && (evt.target as VisualElement)?.GetFirstAncestorOfType<Button>() != null) return;
                if (evt.target is Button) return;
                int id = slot < 0 ? file : State.slots[slot];
                if (id < 0) return;
                if (slot < 0) SelectFile(id);
                dragPointer = evt.pointerId;
                draggedSlot = slot;
                draggingFile = id;
                dragOrigin = evt.position;
                source.CapturePointer(evt.pointerId);
                evt.StopPropagation();
            });
            source.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (evt.pointerId != dragPointer || !source.HasPointerCapture(evt.pointerId)) return;
                Vector2 point = evt.position;
                if (ghostDrag == null && (point - dragOrigin).sqrMagnitude < 36f) return;
                if (ghostDrag == null)
                {
                    ghostDrag = Panel(root, "op-drag");
                    ghostDrag.pickingMode = PickingMode.Ignore;
                    Text(ghostDrag, manifest.Files[draggingFile].Name, "op-filename");
                    dropArea.AddToClassList("op-droppable");
                }
                var local = root.WorldToLocal(point);
                ghostDrag.style.left = local.x + 12;
                ghostDrag.style.top = local.y + 12;
            });
            source.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (evt.pointerId != dragPointer) return;
                if (ghostDrag != null)
                {
                    Vector2 point = evt.position;
                    int destination = Array.FindIndex(slots, s => s.worldBound.Contains(point));
                    if (draggedSlot >= 0 && trash.worldBound.Contains(point))
                        Send(OperationAction.RemoveFile, draggedSlot);
                    else if (draggedSlot >= 0 && destination >= 0)
                        Send(OperationAction.SwapSlots, (draggedSlot << 4) | destination);
                    else if (draggedSlot < 0 && dropArea.worldBound.Contains(point) && !trash.worldBound.Contains(point))
                    {
                        int firstEmpty = Array.IndexOf(State.slots, -1);
                        bool fresh = Array.IndexOf(State.slots, draggingFile) < 0;
                        if (fresh && firstEmpty >= 0)
                        {
                            Send(OperationAction.InsertFile, draggingFile);
                            if (destination >= 0 && destination != firstEmpty)
                                Send(OperationAction.SwapSlots, (firstEmpty << 4) | destination);
                        }
                    }
                    sound("drag");
                }
                EndDrag(source, evt.pointerId);
            });
            source.RegisterCallback<PointerCaptureOutEvent>(evt =>
            {
                if (evt.pointerId == dragPointer) EndDrag(source, evt.pointerId);
            });
        }

        private void EndDrag(VisualElement source, int pointer)
        {
            dragPointer = -1;
            draggedSlot = draggingFile = -1;
            ghostDrag?.RemoveFromHierarchy();
            ghostDrag = null;
            dropArea.RemoveFromClassList("op-droppable");
            if (source.HasPointerCapture(pointer)) source.ReleasePointer(pointer);
        }

        private void PaintExplorer(bool transfer)
        {
            bool full = true;
            int totalKiB = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                int id = State.slots[i];
                full &= id >= 0;
                if (id >= 0) totalKiB += manifest.Files[id].Size;
                slotTitles[i].text = id < 0 ? "Esperando archivo" : manifest.Files[id].Name;
                slots[i].EnableInClassList("op-filled", id >= 0);
                slots[i].Q<Button>().SetEnabled(id >= 0 && !transfer);
            }
            foreach (int id in State.slots) if (id >= 0) tiles[id].AddToClassList("op-packed");
            for (int i = 0; i < tiles.Length; i++)
                if (Array.IndexOf(State.slots, i) < 0) tiles[i].RemoveFromClassList("op-packed");
            addSelected.SetEnabled(!transfer && !full && Array.IndexOf(State.slots, selectedFile) < 0);
            sendPackage.SetEnabled(!transfer && full);
            if (previousRejected != State.rejectedPackages)
            {
                previousRejected = State.rejectedPackages;
                notice.text = "Paquete rechazado. Revisa los metadatos y el orden del manifiesto.";
                sound("error");
            }
            float pct = transfer ? Mathf.Clamp01(1f - (State.arrivalMs - State.nowMs) / (float)MalwareReferee.TransferMs) : 0f;
            transferLabel.text = transfer ? $"Transfiriendo   ·   {totalKiB / 5f:0.0} KiB/s virtuales   ·   {pct * 100:0} %"
                : $"Preparación del paquete   ·   {totalKiB} KiB";
            transferProgress.style.width = Length.Percent(pct * 100);
        }
    }
}
