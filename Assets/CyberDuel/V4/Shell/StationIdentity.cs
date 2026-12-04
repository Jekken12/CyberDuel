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
        private IdentitySession pendingAccount;
        private CancellationTokenSource identityFlow;
        private Texture2D facePhoto;
        private CancellationTokenSource photoFlow;
        private string IdentityCaption => account == null ? "Visitante · sin verificar" :
            !account.IsActive ? "Sesión expirada" : "Cuenta autenticada";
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
            var signIn = Box(buttons, "access-option-row");
            ActionButton(signIn, "login", "Iniciar sesión", "lock-keyhole", () => BeginAccount(IdentityMode.Login, status));
            ActionButton(signIn, "google", "Continuar con Google", "", () => BeginAccount(IdentityMode.Google, status));
            var biometric = Box(buttons, "access-option-row");
            ActionButton(biometric, "biometric-login", "Acceso biométrico", "scan-line", () => BeginAccount(IdentityMode.Login, status, true));
            ActionButton(biometric, "biometric-register", "Registrar identidad biométrica", "fingerprint", BeginBiometricRegistration);
            var registration = Box(buttons, "access-option-row");
            ActionButton(registration, "register", "Crear cuenta", "user-round", () => BeginAccount(IdentityMode.Register, status));
            Text(body, "Identificación de cuenta en el navegador.", "small");
        }

        private async void BeginAccount(IdentityMode mode, Label status, bool biometric = false, string alias = null)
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
                    status.text = biometric && mode == IdentityMode.Login
                        ? "Identifica tu cuenta en Keycloak y completa los factores que solicite."
                        : "Completa el acceso en el navegador.";
                    accountBrowser(url);
                }, flow.Token);
                if (flow.IsCancellationRequested || !this || status.panel == null || Screen != ScreenId.Access) return;
                if (biometric)
                {
                    ShowBiometricAccess(session, mode == IdentityMode.Register, alias);
                    return;
                }
                if (mode == IdentityMode.Google && !session.Profile.alias_customized)
                {
                    ShowGoogleAlias(session);
                    return;
                }
                AcceptAccount(session);
            }
            catch (OperationCanceledException) when (flow.IsCancellationRequested) { }
            catch (IdentityException error) { if (status.panel != null) status.text = error.Message; }
            catch (Exception)
            {
                if (status.panel != null) status.text = "El acceso no está disponible. Comprueba los servicios o continúa como visitante.";
            }
            finally { EndFlow(flow); }
        }

        private void AcceptAccount(IdentitySession session)
        {
            if (!session.IsActive) { Access(); return; }
            pendingAccount = null;
            ClearFacePhoto();
            account = session;
            Alias = session.Profile.alias;
            Wins = 0;
            sessionNumber = 0;
            activity.Clear();
            PickFaction();
            if (session.Profile.face_status is "enrolled" or "verified") LoadFacePhoto(session);
        }

        private static bool ValidAlias(string value) => value.Length >= 2 && value.Length <= 20 &&
            Array.TrueForAll(value.ToCharArray(), c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_');

        private void AliasEditor(VisualElement container, string initial, string buttonText, Action<string, Label> save)
        {
            Text(container, "Alias público", "subhead");
            var field = new TextField { name = "account-alias", value = initial, maxLength = 20 };
            field.AddToClassList("entry"); container.Add(field);
            var status = Text(container, "", "form-warning");
            Action confirm = () =>
            {
                string alias = field.value.Trim();
                if (!ValidAlias(alias))
                {
                    status.text = "Usa de 2 a 20 letras, números, espacios, guiones o guiones bajos.";
                    field.Focus();
                    return;
                }
                save(alias, status);
            };
            ActionButton(container, "confirm-alias", buttonText, "check", confirm, "primary");
            field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return) { confirm(); e.StopPropagation(); } });
            field.Focus();
        }

        private async void PersistAlias(IdentitySession session, string alias, Label status, Action complete)
        {
            var form = status.parent;
            if (!form.enabledInHierarchy) return;
            form.SetEnabled(false);
            status.text = "Guardando alias…";
            using var flow = new CancellationTokenSource();
            EventCallback<DetachFromPanelEvent> detach = _ => flow.Cancel();
            form.RegisterCallback(detach);
            try
            {
                var saved = await identity.SaveAlias(session, alias, flow.Token);
                if (flow.IsCancellationRequested || !this || (account != session && pendingAccount != session)) return;
                session.Profile.alias = saved.alias;
                session.Profile.alias_customized = saved.alias_customized;
                complete();
            }
            catch (Exception error)
            {
                if (status.panel != null) status.text = error is IdentityException ? error.Message : "No se pudo guardar el alias.";
            }
            finally
            {
                form.UnregisterCallback(detach);
                form.SetEnabled(true);
            }
        }

        private void BeginBiometricRegistration()
        {
            if (identityFlow != null) return;
            var card = Modal("Registrar identidad biométrica");
            Text(card, "Elige tu alias de juego. En Keycloak crearás tu cuenta con usuario y contraseña.", "paragraph");
            card.RegisterCallback<DetachFromPanelEvent>(_ => CancelIdentityFlow());
            AliasEditor(card, "", "Continuar en Keycloak", (alias, status) =>
            {
                if (identityFlow == null) BeginAccount(IdentityMode.Register, status, true, alias);
            });
        }

        private VisualElement PendingAccess(IdentitySession session, string title)
        {
            pendingAccount = session;
            Base(ScreenId.AccountAccess, menuArt);
            var body = Box(surface, "access-card");
            Text(body, "Cuenta identificada en Keycloak", "eyebrow");
            Text(body, title, "h1");
            return body;
        }

        private void ShowGoogleAlias(IdentitySession session)
        {
            var body = PendingAccess(session, "Elige tu alias");
            Text(body, "Este nombre aparecerá en tu credencial y en las partidas.", "paragraph");
            AliasEditor(Box(body), "", "Confirmar alias", (alias, status) =>
                PersistAlias(session, alias, status, () => AcceptAccount(session)));
            ActionButton(body, "cancel-account-access", "Volver al acceso", "chevron-left", Access, "quiet");
        }

        private void ShowBiometricAccess(IdentitySession session, bool enroll, string alias)
        {
            var body = PendingAccess(session, enroll ? "Registra tu rostro" : "Acceso biométrico");
            var status = Text(body, "", "paragraph");
            var controls = Box(body);
            ActionButton(body, "cancel-account-access", "Volver al acceso", "chevron-left", Access, "quiet");
            if (!enroll && session.Profile.face_status == "not_enrolled")
            {
                status.text = "Esta cuenta aún no tiene un rostro registrado. Entra con Iniciar sesión y elige Registrar rostro en Perfil o Identidad.";
                return;
            }
            void Ready()
            {
                controls.Clear();
                status.text = enroll ? "Guarda un retrato para esta cuenta con tu consentimiento." :
                    "Verifica el rostro de esta cuenta para elegir tu facción.";
                ActionButton(controls, "start-access-face", enroll ? "Registrar rostro" : "Verificar identidad facial",
                    "webcam", () => FaceConsent(null, enroll, session), "primary");
            }
            if (!enroll || session.Profile.alias_customized) { Ready(); return; }
            status.text = "Confirma el alias de la nueva cuenta.";
            AliasEditor(controls, alias, "Guardar alias y continuar", (value, feedback) => PersistAlias(session, value, feedback, Ready));
        }

        private void CompletePendingFace(IdentitySession session, bool enroll, FaceStatus result)
        {
            if (pendingAccount != session || Screen != ScreenId.AccountAccess || !session.IsActive) return;
            if (!enroll)
            {
                if (!result.access_authorized || !result.matched || result.face_status != "verified") return;
                session.Profile.face_status = result.face_status;
                AcceptAccount(session);
                return;
            }
            if (result.face_status != "enrolled") return;
            pendingAccount = null;
            Base(ScreenId.AccountAccess, menuArt);
            var body = Box(surface, "access-card");
            Text(body, "Usuario registrado correctamente", "h1").name = "biometric-registration-complete";
            Text(body, "Rostro detectado · Calidad aceptada · Comprobación pasiva completada", "small");
            Text(body, "Tu cuenta y tu rostro están registrados. Finaliza la sesión y vuelve al acceso.", "paragraph");
            ActionButton(body, "finish-biometric-registration", "Finalizar registro", "check", () =>
            {
                Access();
                BrowserLogout(true);
            }, "primary");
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
            ActionButton(content, "edit-alias", "Modificar alias", "user-round", () =>
            {
                var session = account;
                var card = Modal("Modificar alias");
                AliasEditor(Box(card), Alias, "Guardar alias", (alias, status) =>
                    PersistAlias(session, alias, status, () =>
                    {
                        Alias = session.Profile.alias;
                        RefreshCredential();
                        if (content.panel != null) ShowIdentityProfile(content);
                        CloseModal();
                    }));
            });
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

        private void SignOut()
        {
            bool browser = account != null;
            account = null;
            ClearFacePhoto();
            Alias = "";
            Wins = 0;
            sessionNumber = 0;
            activity.Clear();
            ShowMenu();
            if (browser) BrowserLogout();
        }

        private async void BrowserLogout(bool registration = false)
        {
            var flow = new CancellationTokenSource();
            identityFlow = flow;
            var card = Modal("Cerrar sesión de Keycloak");
            var status = Text(card, "Confirma el cierre de sesión en el navegador.", "paragraph");
            try
            {
                await identity.Logout(accountBrowser, flow.Token);
                if (status.panel != null)
                {
                    if (registration)
                    {
                        CloseModal();
                        root.Q<Label>("access-status").text = "Usuario registrado correctamente. Ya puedes iniciar sesión.";
                    }
                    else status.text = "Sesión cerrada en Keycloak.";
                }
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
