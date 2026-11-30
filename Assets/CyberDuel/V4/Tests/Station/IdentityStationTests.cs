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
