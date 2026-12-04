using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace CyberDuel.V4
{
    public enum IdentityMode { Login, Register, Google }

    [Serializable]
    public sealed class PlayerProfile
    {
        public string operator_id, alias, faction, avatar, rank, face_status;
        public int wins, losses;
        public bool otp_verified, alias_customized;
    }

    [Serializable]
    internal sealed class FaceStatus
    {
        public string face_status;
        public bool configured, matched, access_authorized;
    }

    public sealed class IdentitySession
    {
        internal readonly string accessToken;
        internal readonly DateTimeOffset expires;
        public PlayerProfile Profile { get; internal set; }
        public bool IsActive => DateTimeOffset.UtcNow < expires;

        internal IdentitySession(string accessToken, DateTimeOffset expires)
        {
            this.accessToken = accessToken;
            this.expires = expires;
        }
    }

    public sealed class IdentityException : Exception
    {
        public IdentityException(string message) : base(message) { }
    }

    public sealed class IdentityClient
    {
        public const string Issuer = "http://localhost:8080/realms/cyberduel";
        public const string Api = "http://127.0.0.1:8000";
        public const string AccountUrl = Issuer + "/account/";
        public const int CallbackPort = 8765;
        private const string Loopback = "http://127.0.0.1:8765";
        private const string Redirect = Loopback + "/callback";
        private const string Protocol = Issuer + "/protocol/openid-connect/";
        private const string ClientId = "cyberduel-unity";
        private static readonly HttpClient Http = new(new HttpClientHandler
        { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
        { Timeout = TimeSpan.FromSeconds(8) };
        private static readonly HttpClient FaceHttp = new(new HttpClientHandler
        { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
        { Timeout = TimeSpan.FromSeconds(55) };

        [Serializable] private sealed class Health { public bool google_configured; }
        [Serializable] private sealed class FaceError { public string detail; }
        [Serializable] private sealed class FaceChallenge { public string challenge; }
        [Serializable] private sealed class AliasChange { public string alias; }
        [Serializable] private sealed class TokenReply { public string access_token, id_token, token_type; public int expires_in; }
        [Serializable] private sealed class JwkSet { public Jwk[] keys; }
        [Serializable] private sealed class Jwk { public string kid, kty, alg, use, n, e; }
        [Serializable] private sealed class Header { public string alg, kid; }
        [Serializable] private sealed class Claims { public string iss, aud, azp, sub, nonce; public long exp, iat; }
        [Serializable] private sealed class FactionChange { public string faction; }

        public async Task<IdentitySession> SignIn(IdentityMode mode, Action<string> openBrowser, CancellationToken cancel)
        {
            var health = JsonUtility.FromJson<Health>(await Request(HttpMethod.Get, Api + "/health", cancel));
            if (mode == IdentityMode.Google && health?.google_configured != true)
                throw new IdentityException("Google está pendiente de configurar en Keycloak.");

            string verifier = RandomValue(), state = RandomValue(), nonce = RandomValue();
            using var sha = SHA256.Create();
            string challenge = Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            var query = new Dictionary<string, string>
            {
                ["client_id"] = ClientId, ["redirect_uri"] = Redirect, ["response_type"] = "code",
                ["scope"] = "openid cyberduel-profile", ["state"] = state, ["nonce"] = nonce,
                ["code_challenge"] = challenge, ["code_challenge_method"] = "S256", ["prompt"] = "login"
            };
            if (mode == IdentityMode.Google) query["kc_idp_hint"] = "google";
            string endpoint = mode == IdentityMode.Register ? "registrations" : "auth";
            var response = await BrowserCallback(Protocol + endpoint + "?" + Encode(query), "/callback", state, openBrowser, cancel);
            if (response.ContainsKey("error") || (response.TryGetValue("iss", out string issuer) && issuer != Issuer) ||
                !response.TryGetValue("code", out string code) || code.Length == 0 || code.Length > 2048)
                throw new IdentityException("Keycloak no completó el acceso.");

            string tokens = await Request(HttpMethod.Post, Protocol + "token", cancel, content: new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code", ["client_id"] = ClientId, ["redirect_uri"] = Redirect,
                    ["code"] = code, ["code_verifier"] = verifier
                }));
            var reply = JsonUtility.FromJson<TokenReply>(tokens);
            if (reply == null || string.IsNullOrEmpty(reply.access_token) || string.IsNullOrEmpty(reply.id_token) ||
                !string.Equals(reply.token_type, "Bearer", StringComparison.OrdinalIgnoreCase) ||
                reply.expires_in <= 0 || reply.expires_in > 3600)
                throw InvalidSession();
            var expiration = DateTimeOffset.UtcNow.AddSeconds(reply.expires_in);
            await ValidateIdToken(reply.id_token, nonce, cancel);
            var session = new IdentitySession(reply.access_token, expiration);
            session.Profile = await GetProfile(session, cancel);
            return session;
        }

        public async Task Logout(Action<string> openBrowser, CancellationToken cancel)
        {
            string state = RandomValue();
            // Keycloak confirms logout in the browser with client_id. The URL contains no tokens.
            var response = await BrowserCallback(Protocol + "logout?" + Encode(new Dictionary<string, string>
            {
                ["client_id"] = ClientId, ["post_logout_redirect_uri"] = Loopback + "/logout", ["state"] = state
            }), "/logout", state, openBrowser, cancel);
            if (response.ContainsKey("error")) throw new IdentityException("Keycloak no confirmó el cierre de sesión.");
        }

        public async Task<PlayerProfile> SaveFaction(IdentitySession session, string faction, CancellationToken cancel)
        {
            if (!session.IsActive) throw InvalidSession();
            string json = JsonUtility.ToJson(new FactionChange { faction = faction });
            return ParseProfile(await Request(HttpMethod.Put, Api + "/me/profile", cancel, session.accessToken,
                new StringContent(json, Encoding.UTF8, "application/json")));
        }

        internal async Task<PlayerProfile> SaveAlias(IdentitySession session, string alias, CancellationToken cancel)
        {
            if (!session.IsActive) throw InvalidSession();
            var json = JsonUtility.ToJson(new AliasChange { alias = alias });
            return ParseProfile(await Request(HttpMethod.Put, Api + "/me/profile", cancel, session.accessToken,
                new StringContent(json, Encoding.UTF8, "application/json")));
        }

        internal async Task<FaceStatus> VerifyAccess(IdentitySession session, byte[] photo, CancellationToken cancel)
        {
            using var response = await FaceRequest(session, HttpMethod.Post, "/access/challenge", cancel);
            var reply = JsonUtility.FromJson<FaceChallenge>(await response.Content.ReadAsStringAsync());
            if (reply == null || !Guid.TryParse(reply.challenge, out _))
                throw new IdentityException("El servidor no devolvió un reto facial válido.");
            return await RequestFace(session, HttpMethod.Post, "/access/verify", cancel, photo, reply.challenge);
        }

        private static async Task<PlayerProfile> GetProfile(IdentitySession session, CancellationToken cancel) =>
            ParseProfile(await Request(HttpMethod.Get, Api + "/me", cancel, session.accessToken));

        internal async Task<FaceStatus> RequestFace(IdentitySession session, HttpMethod method, string suffix,
            CancellationToken cancel, byte[] photo = null, string challenge = null)
        {
            using var response = await FaceRequest(session, method, suffix, cancel, photo, challenge);
            var result = JsonUtility.FromJson<FaceStatus>(await response.Content.ReadAsStringAsync());
            if (result == null || (result.face_status != "not_enrolled" &&
                result.face_status != "enrolled" && result.face_status != "verified"))
                throw new IdentityException("El servidor no devolvió un estado facial válido.");
            return result;
        }

        internal async Task<byte[]> GetFacePhoto(IdentitySession session, CancellationToken cancel)
        {
            using var response = await FaceRequest(session, HttpMethod.Get, "/photo", cancel);
            if (response.Content.Headers.ContentType?.MediaType != "image/jpeg")
                throw new IdentityException("La fotografía recibida no es válida.");
            return await response.Content.ReadAsByteArrayAsync();
        }

        private static async Task<HttpResponseMessage> FaceRequest(IdentitySession session, HttpMethod method,
            string suffix, CancellationToken cancel, byte[] photo = null, string challenge = null)
        {
            if (!session.IsActive) throw InvalidSession();
            using var request = new HttpRequestMessage(method, Api + "/me/face" + suffix);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.accessToken);
            if (challenge != null) request.Headers.Add("X-Face-Challenge", challenge);
            if (photo != null)
            {
                request.Headers.Add("X-Face-Consent", "adult-v1");
                request.Content = new ByteArrayContent(photo);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            }
            var response = await FaceHttp.SendAsync(request, cancel);
            if (response.IsSuccessStatusCode) return response;
            using (response)
            {
                if (response.StatusCode == HttpStatusCode.Unauthorized) throw InvalidSession();
                FaceError error = null;
                if (response.Content.Headers.ContentType?.MediaType == "application/json")
                    error = JsonUtility.FromJson<FaceError>(await response.Content.ReadAsStringAsync());
                throw new IdentityException(error?.detail ?? "El servicio facial no pudo completar la solicitud.");
            }
        }

        private static PlayerProfile ParseProfile(string json)
        {
            var profile = JsonUtility.FromJson<PlayerProfile>(json);
            if (profile == null || !Guid.TryParse(profile.operator_id, out _) || string.IsNullOrWhiteSpace(profile.alias) ||
                profile.alias.Length > 20 || profile.alias.Length < 2 || string.IsNullOrWhiteSpace(profile.rank))
                throw new IdentityException("El perfil recibido no es válido.");
            return profile;
        }

        private static async Task<string> Request(HttpMethod method, string url, CancellationToken cancel,
            string accessToken = null, HttpContent content = null)
        {
            using var request = new HttpRequestMessage(method, url) { Content = content };
            if (accessToken != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await Http.SendAsync(request, cancel);
            if (response.StatusCode == HttpStatusCode.Unauthorized) throw InvalidSession();
            if (!response.IsSuccessStatusCode)
                throw new IdentityException("El servicio de identidad no pudo completar la solicitud.");
            return await response.Content.ReadAsStringAsync();
        }

        private static async Task ValidateIdToken(string token, string nonce, CancellationToken cancel)
        {
            var parts = token.Split('.');
            if (parts.Length != 3 || token.Length > 12000) throw InvalidSession();
            var header = JsonUtility.FromJson<Header>(Encoding.UTF8.GetString(Decode(parts[0])));
            if (header?.alg != "RS256" || string.IsNullOrEmpty(header.kid)) throw InvalidSession();
            var jwks = JsonUtility.FromJson<JwkSet>(await Request(HttpMethod.Get, Protocol + "certs", cancel));
            var key = jwks?.keys?.FirstOrDefault(jwk => jwk.kid == header.kid && jwk.kty == "RSA" &&
                (string.IsNullOrEmpty(jwk.alg) || jwk.alg == "RS256") &&
                (string.IsNullOrEmpty(jwk.use) || jwk.use == "sig"));
            if (key == null) throw InvalidSession();
            using var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = Decode(key.n), Exponent = Decode(key.e) });
            if (!rsa.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), Decode(parts[2]),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) throw InvalidSession();
            var claims = JsonUtility.FromJson<Claims>(Encoding.UTF8.GetString(Decode(parts[1])));
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (claims == null || claims.iss != Issuer || claims.aud != ClientId ||
                (!string.IsNullOrEmpty(claims.azp) && claims.azp != ClientId) ||
                string.IsNullOrEmpty(claims.sub) || claims.nonce != nonce || claims.exp <= now ||
                claims.iat <= 0 || claims.iat > now + 30) throw InvalidSession();
        }

        private static IdentityException InvalidSession() => new("La sesión es inválida o ha expirado.");

        private static async Task<Dictionary<string, string>> BrowserCallback(string url, string route, string state,
            Action<string> openBrowser, CancellationToken cancel)
        {
            var listener = new TcpListener(IPAddress.Loopback, CallbackPort);
            try { listener.Start(); }
            catch (SocketException) { throw new IdentityException("El puerto local 8765 está ocupado."); }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            using var stop = timeout.Token.Register(listener.Stop);
            try
            {
                openBrowser(url);
                while (true)
                {
                    using var client = await listener.AcceptTcpClientAsync();
                    Dictionary<string, string> fields;
                    try
                    {
                        fields = await ReadCallback(client, route, state, timeout.Token);
                        if (fields != null) return fields;
                    }
                    catch (IOException) { }
                    catch (OperationCanceledException) when (!timeout.IsCancellationRequested) { }
                }
            }
            catch (Exception ex) when (timeout.IsCancellationRequested &&
                (ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException))
            {
                cancel.ThrowIfCancellationRequested();
                throw new IdentityException("Se agotó el tiempo para confirmar en el navegador.");
            }
            finally { listener.Stop(); }
        }

        private static async Task<Dictionary<string, string>> ReadCallback(TcpClient client, string route,
            string state, CancellationToken cancel)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            deadline.CancelAfter(TimeSpan.FromSeconds(3));
            using var close = deadline.Token.Register(client.Close);
            using var stream = client.GetStream();
            byte[] buffer = new byte[4096];
            int total = 0;
            string line = null;
            while (total < buffer.Length)
            {
                int received = await stream.ReadAsync(buffer, total, buffer.Length - total, deadline.Token);
                if (received == 0) break;
                total += received;
                int end = Array.IndexOf(buffer, (byte)'\n', 0, total);
                if (end < 0) continue;
                line = Encoding.ASCII.GetString(buffer, 0, end).TrimEnd('\r');
                break;
            }
            var parts = line?.Split(' ');
            Dictionary<string, string> query = null;
            if (parts?.Length == 3 && parts[0] == "GET" && parts[1].StartsWith(route + "?", StringComparison.Ordinal) &&
                Uri.TryCreate(Loopback + parts[1], UriKind.Absolute, out var uri) && uri.AbsolutePath == route)
            {
                query = ParseQuery(uri.Query);
                if (query == null || !query.TryGetValue("state", out var receivedState) || receivedState != state)
                    query = null;
            }
            string message = query != null ? "Solicitud recibida. Puedes volver a Cyber Duel." : "Callback no valido.";
            byte[] body = Encoding.UTF8.GetBytes(message);
            byte[] headers = Encoding.ASCII.GetBytes("HTTP/1.1 " + (query != null ? "200 OK" : "400 Bad Request") +
                "\r\nContent-Type: text/plain; charset=utf-8\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: " +
                body.Length + "\r\n\r\n");
            await stream.WriteAsync(headers, 0, headers.Length, deadline.Token);
            await stream.WriteAsync(body, 0, body.Length, deadline.Token);
            return query;
        }

        private static Dictionary<string, string> ParseQuery(string query)
        {
            var fields = new Dictionary<string, string>();
            foreach (string pair in query.TrimStart('?').Split('&'))
            {
                int equal = pair.IndexOf('=');
                if (equal <= 0 || !fields.TryAdd(Uri.UnescapeDataString(pair.Substring(0, equal)),
                    Uri.UnescapeDataString(pair.Substring(equal + 1)))) return null;
            }
            return fields;
        }

        private static string Encode(Dictionary<string, string> fields) =>
            string.Join("&", fields.Select(field => Uri.EscapeDataString(field.Key) + "=" + Uri.EscapeDataString(field.Value)));

        private static string RandomValue()
        {
            using var rng = RandomNumberGenerator.Create();
            var bytes = new byte[32];
            rng.GetBytes(bytes);
            return Base64Url(bytes);
        }

        private static string Base64Url(byte[] value) =>
            Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static byte[] Decode(string value)
        {
            string base64 = value.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(base64.PadRight((base64.Length + 3) / 4 * 4, '='));
        }
    }
}
