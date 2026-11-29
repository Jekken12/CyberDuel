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
        private Label identityCaption;
        private string IdentityCaption => account == null ? "Visitante · sin verificar" :
            account.IsActive ? "Cuenta autenticada" : "Sesión expirada";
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
                account = session;
                Alias = session.Profile.alias;
                Wins = 0;
                sessionNumber = 0;
                activity.Clear();
                PickFaction();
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
                if (this && account == current) current.Profile = updated;
            }
            catch (Exception)
            {
                if (this && account == current) Record("La facción se eligió para esta sesión, pero no se pudo guardar la preferencia.");
            }
        }

        private void ShowIdentityProfile(VisualElement content)
        {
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
            Text(content, profile.face_status == "not_enrolled" ? "Sin enrolamiento facial" : "Estado facial no disponible", "small");
            Text(content, "Puedes gestionar tu cuenta y configurar TOTP en Keycloak.", "small");
            ActionButton(content, "manage-account", "Gestión de cuenta", "settings", () => accountBrowser(IdentityClient.AccountUrl));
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
