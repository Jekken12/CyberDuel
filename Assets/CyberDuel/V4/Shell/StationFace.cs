using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed partial class StationShell
    {
        private VisualElement faceModal;

        private VisualElement OpenFaceModal(string title)
        {
            var card = Modal(title);
            faceModal = card;
            card.AddToClassList("face-modal");
            card.RegisterCallback<DetachFromPanelEvent>(_ => { if (faceModal == card) faceModal = null; });
            return card;
        }

        private void CloseFaceModal()
        {
            if (faceModal != null) CloseModal();
        }

        private void OnDisable() => CloseFaceModal();

        private void OnApplicationPause(bool paused)
        {
            if (paused) CloseFaceModal();
        }

        private void FaceConsent(VisualElement profile, bool enroll, IdentitySession access = null)
        {
            var session = access ?? account;
            if (session?.IsActive != true) return;
            var card = OpenFaceModal(enroll ? "Registrar rostro" : "Verificar identidad facial");
            Text(card, enroll
                ? "Tomaremos una imagen de tu rostro para calcular una representación facial y mostrar una foto en tu credencial. La representación y el retrato se cifran en PostgreSQL en este equipo."
                : "Compararemos una nueva captura con el rostro de tu cuenta para esta sesión. La captura se procesa en memoria en este equipo y se descarta después de comparar.",
                "paragraph");
            Text(card, "Participar es voluntario y solo para personas adultas. Puedes seguir jugando sin cámara y borrar tu retrato y tu registro desde Perfil o Identidad.", "paragraph");
            var consent = new Toggle
            {
                name = "face-consent",
                text = enroll ? "Tengo 18 años o más y autorizo la captura, el registro facial y la foto en mi credencial."
                    : "Tengo 18 años o más y autorizo la captura para verificar mi identidad en esta sesión."
            };
            consent.AddToClassList("face-consent");
            card.Add(consent);
            var status = Text(card, "", "form-warning");
            Button authorize = null;
            authorize = ActionButton(card, "face-authorize", "Autorizar cámara", "webcam", Authorize, "primary");
            authorize.SetEnabled(false);
            consent.RegisterValueChangedCallback(e => authorize.SetEnabled(e.newValue));
            ActionButton(card, "face-skip", access == null ? "Omitir" : "Volver", "arrow-right", CloseModal, "quiet");

            async void Authorize()
            {
                if (!consent.value || !session.IsActive) return;
                consent.SetEnabled(false); authorize.SetEnabled(false);
                status.text = "Comprobando el servicio facial…";
                using var flow = new CancellationTokenSource();
                EventCallback<DetachFromPanelEvent> detach = _ => flow.Cancel();
                card.RegisterCallback(detach);
                try
                {
                    var result = await identity.RequestFace(session, HttpMethod.Get, "", flow.Token);
                    if (!this || flow.IsCancellationRequested || !CurrentFaceSession(session, access != null)) return;
                    if (enroll != (result.face_status == "not_enrolled"))
                    {
                        if (profile != null) ApplyFaceStatus(profile, session, result, result.face_status != "not_enrolled");
                        status.text = "El estado facial cambió. Usa Perfil o Identidad desde el acceso tradicional.";
                    }
                    else if (result.configured) FaceCapture(profile, session, enroll, access != null);
                    else status.text = "DeepFace aún no está preparado en el servicio local.";
                }
                catch (Exception error)
                {
                    if (card.panel != null) status.text = FaceRequestError(error);
                }
                finally
                {
                    card.UnregisterCallback(detach);
                    consent.SetEnabled(true); authorize.SetEnabled(consent.value);
                }
            }
        }

        private bool CurrentFaceSession(IdentitySession session, bool access) =>
            session.IsActive && (access ? pendingAccount : account) == session;

        private void FaceCapture(VisualElement profile, IdentitySession session, bool enroll, bool access)
        {
            CloseFaceModal();
            if (!CurrentFaceSession(session, access)) return;
            var card = OpenFaceModal(enroll ? "Captura de registro" : "Captura de verificación");
            var cameraHost = Box(card, "face-camera-host");
            var frame = Box(card, "face-preview");
            var preview = new Image { name = "face-preview", scaleMode = ScaleMode.ScaleToFit };
            preview.AddToClassList("face-preview-image");
            frame.Add(preview);
            var guide = Box(frame, "face-guide");
            guide.pickingMode = PickingMode.Ignore;
            var status = Text(card, "Solicitando acceso a la cámara…", "face-message");
            var checks = Text(card, "", "face-checks");
            var commands = Box(card, "face-commands");
            var close = card.Q<Button>("close-modal");
            var skip = ActionButton(commands, "face-skip", access ? "Volver" : "Omitir", "x", CloseModal, "quiet");
            var progress = Box(card, "face-progress");
            var sweep = Box(progress, "face-progress-bar");
            progress.style.visibility = Visibility.Hidden;

            WebCamTexture camera = null;
            Texture2D upright = null;
            Color32[] source = null, pixels = null;
            byte[] capture = null;
            CancellationTokenSource request = null;
            int selected = 0;
            var cameras = new List<string>();
            float started = 0, nextFrame = 0;
            Button take = null, repeat = null, send = null;
            take = ActionButton(commands, "face-capture", "Capturar", "webcam", Take);
            repeat = ActionButton(commands, "face-repeat", "Repetir captura", "arrow-left", StartCamera);
            send = ActionButton(commands, "face-submit", enroll ? "Confirmar registro" : "Verificar identidad", "check", Submit, "primary");
            take.SetEnabled(false); repeat.SetEnabled(false); send.SetEnabled(false);

            void StopCamera()
            {
                if (camera)
                {
                    camera.Stop();
                    Destroy(camera);
                    camera = null;
                }
                source = null;
            }

            void ClearFrame()
            {
                preview.image = null;
                if (upright) Destroy(upright);
                upright = null;
                pixels = null;
                if (capture != null) Array.Clear(capture, 0, capture.Length);
                capture = null;
            }

            void Feedback(string message, bool error = false, bool success = false)
            {
                status.text = message;
                status.EnableInClassList("face-error", error);
                status.EnableInClassList("face-success", success);
            }

            void StartCamera()
            {
                if (card.panel == null || !session.IsActive || cameras.Count == 0) return;
                StopCamera();
                ClearFrame();
                checks.text = "";
                take.SetEnabled(false); repeat.SetEnabled(false); send.SetEnabled(false);
                try
                {
                    camera = new WebCamTexture(cameras[selected], 640, 480, 24);
                    camera.Play();
                    started = Time.realtimeSinceStartup;
                    nextFrame = started;
                    Feedback("Esperando señal de la cámara…");
                }
                catch (Exception)
                {
                    StopCamera();
                    repeat.SetEnabled(true);
                    Feedback("No se pudo abrir esta cámara.", true);
                }
            }

            void Take()
            {
                if (!upright || !camera || !session.IsActive) return;
                capture = upright.EncodeToJPG(90);
                StopCamera();
                pixels = null;
                take.SetEnabled(false); repeat.SetEnabled(true); send.SetEnabled(true);
                Feedback("Captura realizada. Revisa la imagen antes de enviarla.");
                Sound("key");
            }

            async void Submit()
            {
                if (capture == null || request != null || !session.IsActive) return;
                using var flow = new CancellationTokenSource();
                request = flow;
                close.SetEnabled(false); skip.SetEnabled(false);
                repeat.SetEnabled(false); send.SetEnabled(false); cameraHost.SetEnabled(false);
                progress.style.visibility = Visibility.Visible;
                Feedback("Procesando la captura con DeepFace…");
                checks.text = "Detección facial · Comprobación de calidad · Antisuplantación";
                try
                {
                    var result = await SubmitFaceSample(session, enroll, access, capture, flow.Token);
                    if (!this || !CurrentFaceSession(session, access) || flow.IsCancellationRequested) return;
                    if (profile != null) ApplyFaceStatus(profile, session, result, enroll);
                    bool success = enroll ? result.face_status == "enrolled" :
                        result.matched && result.face_status == "verified" && (!access || result.access_authorized);
                    checks.text = "Rostro detectado · Calidad aceptada · Comprobación pasiva completada";
                    if (success && access && enroll)
                    {
                        Sound("confirm");
                        CompletePendingFace(session, enroll, result);
                        return;
                    }
                    Feedback(success ? (enroll ? "Rostro registrado. Tu fotografía aparecerá en la credencial." :
                        access ? "Identidad verificada. Acceso autorizado." : "Identidad facial verificada en esta sesión.") :
                        access ? "Acceso denegado. Los rostros no coinciden." : "Los rostros no coinciden. Puedes repetir la captura.",
                        !success, success);
                    if (success && access)
                        ActionButton(commands, "continue-face-access", "Elegir facción", "arrow-right",
                            () => CompletePendingFace(session, enroll, result), "primary");
                    Sound(success ? "confirm" : "error");
                    repeat.SetEnabled(!success);
                    cameraHost.SetEnabled(!success);
                }
                catch (Exception error)
                {
                    if (card.panel == null) return;
                    checks.text = "";
                    Feedback((access && !enroll ? "Acceso denegado. " : "") + FaceRequestError(error), true);
                    Sound("error");
                    repeat.SetEnabled(true);
                    cameraHost.SetEnabled(true);
                }
                finally
                {
                    request = null;
                    progress.style.visibility = Visibility.Hidden;
                    close.SetEnabled(true); skip.SetEnabled(true);
                    ClearFrame();
                }
            }

            void OpenCamera()
            {
                if (card.panel == null || !CurrentFaceSession(session, access)) return;
                try
                {
                    foreach (var device in WebCamTexture.devices) cameras.Add(device.name);
                }
                catch (Exception)
                {
                    Feedback("No se pudo consultar la cámara. Revisa los permisos de Windows.", true);
                    return;
                }
                if (cameras.Count == 0)
                {
                    Feedback("No se encontró una cámara disponible. Revisa los permisos de Windows.", true);
                    return;
                }
                if (cameras.Count > 1)
                {
                    var names = new List<string>();
                    for (int i = 0; i < cameras.Count; i++) names.Add($"{i + 1}. {cameras[i]}");
                    var chooser = new PopupField<string>("Cámara", names, 0) { name = "face-camera-select" };
                    chooser.RegisterValueChangedCallback(_ => { selected = chooser.index; StartCamera(); });
                    cameraHost.Add(chooser);
                }
                StartCamera();
            }

            card.schedule.Execute(() =>
            {
                if (request != null && !reduced)
                    sweep.style.left = Length.Percent(Mathf.PingPong(Time.unscaledTime * 70, 72));
                if (!camera) return;
                float now = Time.realtimeSinceStartup;
                if (now >= nextFrame && camera.didUpdateThisFrame && camera.width >= 160 && camera.height >= 160)
                {
                    nextFrame = now + .08f;
                    bool first = !upright;
                    RefreshCameraFrame(camera, ref upright, ref source, ref pixels);
                    preview.image = upright;
                    if (first)
                    {
                        take.SetEnabled(true);
                        Feedback("Cámara autorizada. Centra un solo rostro y mira hacia la cámara.");
                    }
                }
                else if (!upright && now - started > 12)
                {
                    StopCamera();
                    repeat.SetEnabled(true);
                    Feedback("La cámara no envió imagen. Revisa los permisos de Windows o selecciona otra.", true);
                }
            }).Every(16);
            card.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                request?.Cancel();
                StopCamera();
                ClearFrame();
            });
            OpenCamera();
        }

        private System.Threading.Tasks.Task<FaceStatus> SubmitFaceSample(IdentitySession session, bool enroll,
            bool access, byte[] image, CancellationToken cancel) => access && !enroll
                ? identity.VerifyAccess(session, image, cancel)
                : identity.RequestFace(session, HttpMethod.Post, enroll ? "/enroll" : "/verify", cancel, image);

        private static void RefreshCameraFrame(WebCamTexture camera, ref Texture2D output,
            ref Color32[] source, ref Color32[] pixels)
        {
            int width = camera.width, height = camera.height, angle = camera.videoRotationAngle;
            int step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(width, height) / 960f));
            int w = width / step, h = height / step;
            bool sideways = angle == 90 || angle == 270;
            int dw = sideways ? h : w, dh = sideways ? w : h;
            if (!output || output.width != dw || output.height != dh)
            {
                if (output) Destroy(output);
                output = new Texture2D(dw, dh, TextureFormat.RGB24, false);
                pixels = new Color32[dw * dh];
            }
            if (source == null || source.Length != width * height) source = new Color32[width * height];
            source = camera.GetPixels32(source);
            bool mirrored = camera.videoVerticallyMirrored;
            for (int y = 0; y < dh; y++)
            for (int x = 0; x < dw; x++)
            {
                int sx = angle switch { 90 => w - 1 - y, 180 => w - 1 - x, 270 => y, _ => x };
                int sy = angle switch { 90 => x, 180 => h - 1 - y, 270 => h - 1 - x, _ => y };
                int row = mirrored ? height - 1 - sy * step : sy * step;
                pixels[y * dw + x] = source[row * width + sx * step];
            }
            output.SetPixels32(pixels);
            output.Apply(false);
        }

        private void ConfirmFaceDeletion(VisualElement profile)
        {
            var card = OpenFaceModal("Eliminar datos faciales");
            Text(card, "Se eliminarán el retrato y la representación facial de tu cuenta. La credencial volverá al avatar predeterminado.", "paragraph");
            var status = Text(card, "", "face-message");
            Button button = null;
            button = ActionButton(card, "face-confirm-delete", "Eliminar datos", "trash-2", Remove, "primary");
            async void Remove()
            {
                var session = account;
                if (session?.IsActive != true) return;
                button.SetEnabled(false);
                var close = card.Q<Button>("close-modal");
                close.SetEnabled(false);
                status.text = "Eliminando los datos del perfil…";
                using var flow = new CancellationTokenSource();
                EventCallback<DetachFromPanelEvent> detach = _ => flow.Cancel();
                card.RegisterCallback(detach);
                try
                {
                    var result = await identity.RequestFace(session, HttpMethod.Delete, "", flow.Token);
                    if (!this || account != session || flow.IsCancellationRequested) return;
                    ApplyFaceStatus(profile, session, result);
                    status.text = "Datos faciales eliminados.";
                    status.AddToClassList("face-success");
                    Sound("confirm");
                }
                catch (Exception error)
                {
                    if (card.panel == null) return;
                    status.text = FaceRequestError(error);
                    status.AddToClassList("face-error");
                    button.SetEnabled(true);
                    Sound("error");
                }
                finally
                {
                    card.UnregisterCallback(detach);
                    close.SetEnabled(true);
                }
            }
        }

        private void ApplyFaceStatus(VisualElement profile, IdentitySession session, FaceStatus result, bool newPhoto = false)
        {
            session.Profile.face_status = result.face_status;
            if (result.face_status == "not_enrolled") ClearFacePhoto();
            else if (newPhoto) LoadFacePhoto(session);
            RefreshCredential();
            if (profile.panel != null) ShowIdentityProfile(profile);
        }

        private static string FaceRequestError(Exception error) => error is IdentityException
            ? error.Message : "El servicio facial no respondió. Comprueba FastAPI y vuelve a intentarlo.";
    }
}
