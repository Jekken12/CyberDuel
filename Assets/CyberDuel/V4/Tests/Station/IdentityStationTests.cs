using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CyberDuel.V4.Tests
{
    public sealed class IdentityStationTests
    {
        [UnityTest]
        public IEnumerator BiometricRegistrationReturnsToAccessAndLoginRequiresFreshMatch()
        {
            string fixture = Environment.GetEnvironmentVariable("CYBERDUEL_CREDENTIAL_FIXTURE");
            if (!Environment.GetCommandLineArgs().Contains("-cyberIdentityLive") || string.IsNullOrEmpty(fixture))
                Assert.Ignore("Requiere el servicio local y retratos de prueba autorizados.");
            string photos = Path.GetDirectoryName(fixture);
            yield return SceneManager.LoadSceneAsync("ProtocoloCero");
            yield return null;
            var shell = Object.FindAnyObjectByType<StationShell>();
            var root = shell.GetComponent<UIDocument>().rootVisualElement;
            string user = "qa-bio-" + Guid.NewGuid().ToString("N").Substring(0, 10);
            string password = Guid.NewGuid().ToString("N") + "aA9!";
            using var browser = new LoopbackBrowser();
            Task browserTask = null;
            const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(StationShell).GetField("accountBrowser", members).SetValue(shell,
                (Action<string>)(url => browserTask = BrowserForm(browser, url, user, user + "@example.test", password)));

            Click("start"); Click("skip"); Click("biometric-register");
            root.Q<TextField>("account-alias").value = "Alias de Prueba";
            Click("confirm-alias");
            yield return WaitFor(() => shell.Screen == StationShell.ScreenId.AccountAccess, "Cuenta creada");
            Click("confirm-alias");
            yield return WaitFor(() => root.Q<Button>("start-access-face") != null, "Alias guardado");
            Click("start-access-face");
            Assert.IsFalse(root.Q<Button>("face-authorize").enabledInHierarchy);
            Assert.IsNull(root.Q<Image>("face-preview"));
            Click("face-skip");
            var pending = Session("pendingAccount");
            var enroll = Submit(pending, true, fixture);
            yield return WaitFor(() => enroll.IsCompleted, "Procesamiento de registro");
            Complete(pending, true, enroll);
            Assert.IsNotNull(root.Q<Label>("biometric-registration-complete"));
            Assert.IsNull(Session("account"));
            Click("finish-biometric-registration");
            yield return WaitFor(() => root.Q<Label>("access-status")?.text.Contains("Ya puedes iniciar sesión") == true, "Cierre y regreso al acceso");

            Click("login");
            yield return WaitFor(() => shell.Screen == StationShell.ScreenId.Factions, "Acceso por contraseña");
            Assert.AreEqual(pending.Profile.operator_id, Session("account").Profile.operator_id);
            Assert.AreEqual("Alias de Prueba", shell.Alias);
            Click("back-access"); Click("biometric-login");
            yield return WaitFor(() => shell.Screen == StationShell.ScreenId.AccountAccess, "Identificación biométrica");
            pending = Session("pendingAccount");
            typeof(StationShell).GetMethod("PickFaction", members).Invoke(shell, null);
            Assert.IsNull(root.Q<Button>("pick-aegis"));
            Assert.IsNull(Session("account"));

            yield return new WaitForSecondsRealtime(2.1f);
            var different = Submit(pending, false, Path.Combine(photos, "other.jpg"));
            yield return WaitFor(() => different.IsCompleted, "Comparación de rostro distinto");
            Complete(pending, false, different);
            Assert.AreEqual(StationShell.ScreenId.AccountAccess, shell.Screen);
            Assert.IsNull(root.Q<Button>("pick-ghost"));

            yield return new WaitForSecondsRealtime(2.1f);
            var replay = Submit(pending, false, Path.Combine(photos, "other.jpg"));
            yield return WaitFor(() => replay.IsCompleted, "Repetición de los mismos bytes");
            Assert.IsInstanceOf<IdentityException>(replay.Exception?.GetBaseException());
            Assert.That(replay.Exception.GetBaseException().Message, Does.Contain("captura se repitió"));

            yield return new WaitForSecondsRealtime(2.1f);
            var match = Submit(pending, false, Path.Combine(photos, "same.jpg"));
            yield return WaitFor(() => match.IsCompleted, "Coincidencia de rostro");
            Complete(pending, false, match);
            Assert.AreEqual(StationShell.ScreenId.Factions, shell.Screen);
            Click("pick-aegis"); Click("skip");
            yield return WaitFor(() => root.Q<Image>("operator-photo")?.image != null, "Foto en AEGIS");
            var portrait = root.Q<Image>("operator-photo").image;
            Click("expand-credential");
            Assert.AreSame(portrait, root.Q<Image>("operator-photo-expanded").image);
            Assert.That(root.Q<Label>("expanded-face-status").text, Does.Contain("verificada"));
            Click("close-modal"); Click("app-5"); Click("edit-alias");
            root.Q<TextField>("account-alias").value = "correo@example.test";
            Click("confirm-alias");
            Assert.That(root.Q<Label>(className: "form-warning").text, Does.Contain("2 a 20"));
            root.Q<TextField>("account-alias").value = "Alias actualizado";
            Click("confirm-alias");
            yield return WaitFor(() => shell.Alias == "Alias actualizado", "Cambio de alias");
            Click("face-switch-faction"); Click("pick-ghost"); Click("skip");
            Click("expand-credential");
            Assert.AreSame(portrait, root.Q<Image>("operator-photo-expanded").image);
            Click("close-modal"); Click("app-5"); Click("face-delete"); Click("face-confirm-delete");
            yield return WaitFor(() => root.Q<Image>("operator-photo").image == null, "Borrado desde el escritorio");
            Click("close-modal"); Click("logout"); Click("confirm-logout");
            yield return WaitFor(() => root.Query<Label>().ToList().Any(l => l.text == "Sesión cerrada en Keycloak."), "Cierre final");

            IdentitySession Session(string field) => (IdentitySession)typeof(StationShell).GetField(field, members).GetValue(shell);
            Task Submit(IdentitySession session, bool registration, string image) =>
                (Task)typeof(StationShell).GetMethod("SubmitFaceSample", members).Invoke(shell,
                    new object[] { session, registration, true, File.ReadAllBytes(image), CancellationToken.None });
            void Complete(IdentitySession session, bool registration, Task work)
            {
                Assert.IsTrue(work.IsCompletedSuccessfully, work.Exception?.GetBaseException().Message);
                var receipt = work.GetType().GetProperty("Result").GetValue(work);
                typeof(StationShell).GetMethod("CompletePendingFace", members).Invoke(shell, new[] { session, (object)registration, receipt });
            }
            void Click(string name)
            {
                var button = root.Q<Button>(name);
                Assert.IsNotNull(button, name);
                Assert.IsTrue(button.enabledInHierarchy, name);
                using var evt = NavigationSubmitEvent.GetPooled();
                evt.target = button;
                button.SendEvent(evt);
            }
            IEnumerator WaitFor(Func<bool> check, string step)
            {
                double deadline = Time.realtimeSinceStartupAsDouble + 25;
                while (!check() && browserTask?.IsFaulted != true && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Assert.IsFalse(browserTask?.IsFaulted == true, browserTask?.Exception?.GetBaseException().Message);
                Assert.IsTrue(check(), step);
            }
        }

        [UnityTest]
        public IEnumerator RegistersLogsInUpdatesCredentialAndLogsOut()
        {
            if (!Environment.GetCommandLineArgs().Contains("-cyberIdentityLive"))
                Assert.Ignore("Requiere iniciar la infraestructura local y pasar -cyberIdentityLive.");
            yield return SceneManager.LoadSceneAsync("ProtocoloCero");
            yield return null;
            var shell = Object.FindAnyObjectByType<StationShell>();
            var root = shell.GetComponent<UIDocument>().rootVisualElement;
            string alias = "qa-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            string email = alias + "@example.test";
            string password = Guid.NewGuid().ToString("N") + "aA9!";
            string portraitFixture = Environment.GetEnvironmentVariable("CYBERDUEL_CREDENTIAL_FIXTURE");
            using var browser = new LoopbackBrowser();
            Task interaction = null;
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(StationShell).GetField("accountBrowser", fields).SetValue(shell,
                (Action<string>)(url => interaction = BrowserForm(browser, url, alias, email, password)));
            var accountField = typeof(StationShell).GetField("account", fields);
            IdentitySession Account() => (IdentitySession)accountField.GetValue(shell);

            Click("start"); Click("skip"); Click("register");
            yield return Until(() => shell.Screen == StationShell.ScreenId.Factions, "registro");
            var id = Account().Profile.operator_id;
            Assert.AreEqual(alias, Account().Profile.alias);
            Click("pick-aegis"); Click("skip");
            Assert.AreEqual("Cuenta autenticada", root.Q<Label>("operator-auth-status").text);
            Assert.IsTrue(root.Q<Label>("operator-id").text.StartsWith("PC-"));
            Assert.AreEqual(alias, root.Q<Label>(className: "person-name").text);
            yield return Until(() => Account().Profile.faction == "AEGIS", "persistir preferencia");
            Click("app-5");
            Assert.IsNotNull(root.Q<Button>("manage-account"));
            Assert.AreEqual("Sin registro facial", root.Q<Label>("operator-face-status").text);
            Assert.AreEqual("Sesión autenticada", root.Q<Label>(className: "status-text").text);
            Click("face-enroll");
            Assert.IsFalse(root.Q<Button>("face-authorize").enabledInHierarchy);
            Assert.IsNull(root.Q<Image>("face-preview"));
            Click("face-skip");
            Assert.IsNull(root.Q<Toggle>("face-consent"));
            if (!string.IsNullOrEmpty(portraitFixture))
            {
                interaction = EnrollFixture(Account(), portraitFixture);
                yield return Until(() => interaction.IsCompleted, "registro facial de prueba");
            }
            Click("logout"); Click("confirm-logout");
            yield return Until(HasLogoutConfirmation, "cierre de sesión");
            Assert.IsNull(Account());

            Click("close-modal");
            Click("start"); Click("skip"); Click("login");
            yield return Until(() => shell.Screen == StationShell.ScreenId.Factions, "inicio por correo");
            Assert.AreEqual(id, Account().Profile.operator_id);
            Assert.AreEqual("AEGIS", Account().Profile.faction);
            Click("pick-ghost"); Click("skip");
            yield return Until(() => Account().Profile.faction == "GHOST", "segunda preferencia");
            if (!string.IsNullOrEmpty(portraitFixture))
            {
                Image Photo() => root.Q<Image>("operator-photo");
                yield return Until(() => Photo().image != null, "foto de GHOST");
                var portrait = Photo().image;
                Assert.AreEqual("Rostro registrado", root.Q<Label>("operator-face-status").text);
                Click("app-5"); Click("face-switch-faction"); Click("pick-aegis"); Click("skip");
                Assert.AreSame(portrait, Photo().image);
                Click("app-5"); Click("face-delete"); Click("face-confirm-delete");
                yield return Until(() => Photo().image == null, "borrado de la foto");
                Assert.AreEqual("Sin registro facial", root.Q<Label>("operator-face-status").text);
                Click("close-modal");
            }
            Click("logout"); Click("confirm-logout");
            yield return Until(HasLogoutConfirmation, "segundo cierre de sesión");

            bool HasLogoutConfirmation() =>
                root.Query<Label>().ToList().Any(label => label.text == "Sesión cerrada en Keycloak.");

            void Click(string name)
            {
                var element = root.Q<Button>(name);
                Assert.IsNotNull(element, name);
                interaction = null;
                using var evt = NavigationSubmitEvent.GetPooled();
                evt.target = element;
                element.SendEvent(evt);
            }

            IEnumerator Until(Func<bool> check, string step)
            {
                double stop = Time.realtimeSinceStartupAsDouble + 18;
                while (!check() && !((interaction?.IsFaulted) ?? false) && Time.realtimeSinceStartupAsDouble < stop)
                    yield return null;
                if (interaction?.IsFaulted == true)
                    Assert.Fail(step + ": " + interaction.Exception.GetBaseException().Message);
                Assert.IsTrue(check(), step + " · " + root.Q<Label>(className: "form-warning")?.text);
            }
        }

        private static async Task EnrollFixture(IdentitySession session, string path)
        {
            string token = (string)typeof(IdentitySession).GetField("accessToken",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);
            using var client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false });
            using var request = new HttpRequestMessage(HttpMethod.Post, IdentityClient.Api + "/me/face/enroll");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Add("X-Face-Consent", "adult-v1");
            request.Content = new ByteArrayContent(File.ReadAllBytes(path));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            using var response = await client.SendAsync(request);
            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, "Registro con imagen de prueba autorizada.");
        }

        private static async Task BrowserForm(LoopbackBrowser browser, string address, string alias, string email, string password)
        {
            var endpoint = new Uri(address);
            bool registering = endpoint.AbsolutePath.EndsWith("/registrations", StringComparison.Ordinal);
            bool loggingOut = endpoint.AbsolutePath.EndsWith("/logout", StringComparison.Ordinal);
            using var first = await browser.Send(endpoint);
            if (loggingOut && first.RequestMessage.RequestUri.Port == IdentityClient.CallbackPort)
            {
                Assert.IsTrue(first.IsSuccessStatusCode, "Respuesta del callback de cierre.");
                return;
            }
            Assert.IsTrue(first.IsSuccessStatusCode, "Keycloak no mostró el formulario esperado.");
            string page = await first.Content.ReadAsStringAsync();
            Match form = Regex.Matches(page, @"<form\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>().FirstOrDefault(match =>
                Action(match.Value).Contains(loggingOut ? "logout-confirm" : registering ? "/registration" : "/authenticate"));
            Assert.IsNotNull(form, "No se encontró el formulario de Keycloak.");
            var post = new Uri(first.RequestMessage.RequestUri, Action(form.Value));
            Assert.AreEqual("localhost", post.Host);
            Assert.AreEqual(8080, post.Port);
            var values = new Dictionary<string, string>();
            if (loggingOut)
            {
                foreach (Match input in Regex.Matches(page, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
                {
                    string name = Attribute(input.Value, "name");
                    if (name.Length > 0) values[name] = Attribute(input.Value, "value");
                }
            }
            else
            {
                values["username"] = registering ? alias : email;
                values["password"] = password;
                if (registering)
                {
                    values["password-confirm"] = password;
                    values["firstName"] = "Prueba";
                    values["lastName"] = "CyberDuel";
                    values["email"] = email;
                }
            }
            using var result = await browser.Send(post, values);
            Assert.IsTrue(result.IsSuccessStatusCode, "El navegador no recibió un callback válido.");
            Assert.AreEqual(IdentityClient.CallbackPort, result.RequestMessage.RequestUri.Port,
                "Keycloak no completó el flujo.");
        }

        private static string Action(string form) => Attribute(form, "action");
        private static string Attribute(string html, string name) =>
            WebUtility.HtmlDecode(Regex.Match(html, "\\b" + name + "\\s*=\\s*[\"']([^\"']*)[\"']",
                RegexOptions.IgnoreCase).Groups[1].Value);

        private sealed class LoopbackBrowser : IDisposable
        {
            private readonly CookieContainer cookies = new();
            private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            { Timeout = TimeSpan.FromSeconds(10) };

            public async Task<HttpResponseMessage> Send(Uri destination, Dictionary<string, string> form = null)
            {
                for (int redirects = 0; redirects < 10; redirects++)
                {
                    bool keycloak = destination.Scheme == "http" && destination.Host == "localhost" && destination.Port == 8080;
                    Assert.IsTrue(keycloak || destination.Scheme == "http" && destination.Host == "127.0.0.1" &&
                        destination.Port == IdentityClient.CallbackPort, "Destino inesperado en el flujo local.");
                    using var request = new HttpRequestMessage(form == null ? HttpMethod.Get : HttpMethod.Post, destination);
                    if (form != null) request.Content = new FormUrlEncodedContent(form);
                    // Desktop browsers accept Secure cookies for localhost. Emulate that exception only in this test.
                    var cookieOrigin = new UriBuilder(destination) { Scheme = "https" }.Uri;
                    if (keycloak)
                        request.Headers.TryAddWithoutValidation("Cookie", cookies.GetCookieHeader(cookieOrigin));
                    var response = await client.SendAsync(request);
                    if (keycloak && response.Headers.TryGetValues("Set-Cookie", out var headers))
                        foreach (var header in headers) cookies.SetCookies(cookieOrigin, header);
                    int code = (int)response.StatusCode;
                    if (code < 300 || code >= 400 || response.Headers.Location == null) return response;
                    destination = new Uri(destination, response.Headers.Location);
                    if (code == 301 || code == 302 || code == 303) form = null;
                    response.Dispose();
                }
                throw new InvalidOperationException("Demasiadas redirecciones en el flujo local.");
            }

            public void Dispose() => client.Dispose();
        }
    }
}
