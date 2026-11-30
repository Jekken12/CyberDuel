using System;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace CyberDuel.V4
{
    public sealed partial class StationShell
    {
        private readonly IdentityClient identity = new();
        private Action<string> accountBrowser = Application.OpenURL;
        private IdentitySession account;
        private CancellationTokenSource identityFlow;
        private Texture2D facePhoto;
        private CancellationTokenSource photoFlow;
        private Label identityCaption;
        private Label faceCaption;
        private Image credentialPhoto;
        private VisualElement credentialIcon;
        private string IdentityCaption => account == null ? "Visitante · sin verificar" :
            !account.IsActive ? "Sesión expirada" :
            account.Profile.otp_verified ? "Autenticada · TOTP comprobado" : "Cuenta autenticada";
        private string FaceCaption => account?.IsActive != true ? "" : account.Profile.face_status switch
        {
            "verified" => "Identidad facial verificada en esta sesión",
            "enrolled" => "Rostro registrado",
            _ => "Sin registro facial"
        };
        private string DesktopConnection => (account == null ? "Sesión local" :
            account.IsActive ? "Sesión autenticada" : "Sesión expirada") + (room.Connected ? " · Sala LAN" : "");
        private string AccountAvatar => account?.Profile.avatar switch
        {
            "shield" => "shield",
            "fingerprint" => "fingerprint",
            _ => "user-round"
        };

        private void BuildIdentityActions(VisualElement body, Label status)
        {
            var buttons = Box(body, "identity-actions");
            ActionButton(buttons, "login", "Iniciar sesión", "lock-keyhole", () => BeginAccount(IdentityMode.Login, status));
            ActionButton(buttons, "register", "Crear cuenta", "user-round", () => BeginAccount(IdentityMode.Register, status));
            ActionButton(buttons, "google", "Continuar con Google", "", () => BeginAccount(IdentityMode.Google, status));
            Text(body, "Las cuentas se gestionan en el navegador. Google requiere configuración local.", "small");
        }

        private async void BeginAccount(IdentityMode mode, Label status)
        {
            if (identityFlow != null)
            {
                status.text = "Hay una acción de cuenta pendiente en el navegador.";
                return;
            }
            var flow = new CancellationTokenSource();
            identityFlow = flow;
            status.text = "Comprobando el servicio local de identidad…";
            try
            {
                var session = await identity.SignIn(mode, url =>
                {
                    status.text = "Completa el acceso en el navegador.";
                    accountBrowser(url);
                }, flow.Token);
                if (flow.IsCancellationRequested || !this || Screen != ScreenId.Access) return;
                ClearFacePhoto();
                account = session;
                Alias = session.Profile.alias;
                Wins = 0;
                sessionNumber = 0;
                activity.Clear();
                PickFaction();
                if (session.Profile.face_status is "enrolled" or "verified") LoadFacePhoto(session);
            }
            catch (OperationCanceledException) when (flow.IsCancellationRequested) { }
            catch (IdentityException error) { if (status.panel != null) status.text = error.Message; }
            catch (Exception)
            {
                if (status.panel != null) status.text = "El acceso no está disponible. Comprueba los servicios o continúa como visitante.";
            }
            finally { EndFlow(flow); }
        }

        private void CancelIdentityFlow()
        {
            var flow = identityFlow;
            identityFlow = null;
            flow?.Cancel();
        }

        private void EndFlow(CancellationTokenSource flow)
        {
            if (identityFlow == flow) identityFlow = null;
            flow.Dispose();
        }

        private async void RememberFaction(string faction)
        {
            var current = account;
            if (current?.IsActive != true) return;
            try
            {
                var updated = await identity.SaveFaction(current, faction, CancellationToken.None);
                if (this && account == current) current.Profile.faction = updated.faction;
            }
            catch (Exception)
            {
                if (this && account == current) Record("La facción se eligió para esta sesión, pero no se pudo guardar la preferencia.");
            }
        }

        private void ShowIdentityProfile(VisualElement content)
        {
            content.Clear();
            Text(content, account == null ? "Perfil de visitante" : "Perfil de operador", "h2");
            Text(content, Alias+"  /  "+OperatorId, "subhead");
            Text(content, "Facción "+Faction+" · "+Wins+" victorias en esta sesión.", "paragraph");
            if (account == null)
            {
                Text(content, "Avatar genérico. Acceso de visitante.", "small");
                return;
            }
            var profile = account.Profile;
            Text(content, $"{IdentityCaption} · Rango {profile.rank} · {profile.wins} victorias registradas", "paragraph");
            if (FaceCaption.Length > 0) Text(content, FaceCaption, "small");
            Text(content, "Puedes gestionar tu cuenta y configurar TOTP en Keycloak.", "small");
            ActionButton(content, "manage-account", "Gestión de cuenta", "settings", () => accountBrowser(IdentityClient.AccountUrl));
            if (!account.IsActive) return;
            if (profile.face_status is "enrolled" or "verified")
            {
                ActionButton(content, "face-verify", "Verificar identidad facial", "scan-line", () => FaceConsent(content, false));
                ActionButton(content, "face-delete", "Eliminar datos biométricos", "trash-2", () => ConfirmFaceDeletion(content));
            }
            else
                ActionButton(content, "face-enroll", "Registrar rostro", "webcam", () => FaceConsent(content, true));
            ActionButton(content, "face-switch-faction", "Cambiar facción", "arrow-right", () =>
            {
                trainingShortcut = false;
                if (room.Active) room.Cancel();
                PickFaction();
            }).SetEnabled(!room.Active);
        }

        private void RefreshCredential()
        {
            if (identityCaption != null) identityCaption.text = IdentityCaption;
            if (faceCaption != null)
            {
                faceCaption.text = FaceCaption;
                faceCaption.EnableInClassList("face-verified", account?.IsActive == true && account.Profile.face_status == "verified");
                faceCaption.EnableInClassList("face-enrolled", account?.IsActive == true && account.Profile.face_status == "enrolled");
                faceCaption.style.display = FaceCaption.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (credentialPhoto != null)
            {
                credentialPhoto.image = account?.IsActive == true ? facePhoto : null;
                credentialPhoto.style.display = credentialPhoto.image ? DisplayStyle.Flex : DisplayStyle.None;
                credentialIcon.style.display = credentialPhoto.image ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        private void ClearFacePhoto()
        {
            var flow = photoFlow;
            photoFlow = null;
            flow?.Cancel();
            if (facePhoto) Destroy(facePhoto);
            facePhoto = null;
            RefreshCredential();
        }

        private async void LoadFacePhoto(IdentitySession session)
        {
            ClearFacePhoto();
            var flow = new CancellationTokenSource();
            photoFlow = flow;
            byte[] bytes = null;
            try
            {
                bytes = await identity.GetFacePhoto(session, flow.Token);
                if (!this || flow.IsCancellationRequested || account != session || !session.IsActive) return;
                var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (texture.LoadImage(bytes, true)) facePhoto = texture;
                else Destroy(texture);
                RefreshCredential();
            }
            catch (Exception) { /* The credential continues to show the catalog avatar. */ }
            finally
            {
                if (bytes != null) Array.Clear(bytes, 0, bytes.Length);
                if (photoFlow == flow) photoFlow = null;
                flow.Dispose();
            }
        }

        private void ConfirmIdentityLogout()
        {
            var card = Modal("Cerrar sesión");
            Text(card, account == null ? "Se perderán el historial y los resultados de este visitante." :
                "La estación cerrará la sesión local. Confirma el cierre de Keycloak en el navegador.", "paragraph");
            ActionButton(card, "confirm-logout", "Cerrar sesión", "power", SignOut, "primary");
        }

        private async void SignOut()
        {
            bool browser = account != null;
            account = null;
            ClearFacePhoto();
            Alias = "";
            Wins = 0;
            sessionNumber = 0;
            activity.Clear();
            ShowMenu();
            if (!browser) return;
            var flow = new CancellationTokenSource();
            identityFlow = flow;
            var card = Modal("Cerrar sesión de Keycloak");
            var status = Text(card, "Confirma el cierre de sesión en el navegador.", "paragraph");
            try
            {
                await identity.Logout(accountBrowser, flow.Token);
                if (status.panel != null) status.text = "Sesión cerrada en Keycloak.";
            }
            catch (OperationCanceledException) when (flow.IsCancellationRequested) { }
            catch (Exception)
            {
                if (status.panel != null) status.text = "La sesión local se cerró. No se confirmó el cierre en Keycloak.";
            }
            finally { EndFlow(flow); }
        }
    }
}
