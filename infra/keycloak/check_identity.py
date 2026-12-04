import base64
import hashlib
import hmac
import http.cookiejar
import json
import secrets
import struct
import time
from html.parser import HTMLParser
from urllib import error, parse, request

BASE = "http://localhost:8080"
REALM = BASE + "/realms/cyberduel"
OIDC = REALM + "/protocol/openid-connect/"
CALLBACK = "http://127.0.0.1:8765/callback"
ACCOUNT = REALM + "/account/"


class LocalRedirect(request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        parsed = parse.urlsplit(newurl)
        # Do not visit external IdPs or the application's callback from this HTTP fixture.
        if parsed.scheme != "http" or parsed.netloc != "localhost:8080" or (parsed.path.rstrip("/") == "/realms/cyberduel/account"
                and "code" in parse.parse_qs(parsed.query)):
            return None
        return super().redirect_request(req, fp, code, msg, headers, newurl)


class Browser:
    def __init__(self):
        # Match desktop browsers' loopback exception for Secure cookies only in this test.
        jar = http.cookiejar.CookieJar(http.cookiejar.DefaultCookiePolicy(secure_protocols=("https", "http")))
        self.client = request.build_opener(request.ProxyHandler({}), request.HTTPCookieProcessor(jar), LocalRedirect())

    def page(self, url, fields=None, headers=None):
        if not url.startswith(BASE + "/"):
            raise RuntimeError("La prueba solo admite el Keycloak en loopback.")
        try:
            data = None if fields is None else parse.urlencode(fields).encode()
            with self.client.open(request.Request(url, data=data, headers=headers or {}), timeout=10) as response:
                return response.status, response.url, response.read().decode()
        except error.HTTPError as response:
            return response.code, response.headers.get("Location") or response.url, response.read().decode()


class Page(HTMLParser):
    def __init__(self, page):
        super().__init__()
        self.forms = []
        self.links = []
        self.active = None
        self.manual = ""
        self.secret_text = False
        self.feed(page)

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "form":
            self.active = (attrs.get("action", ""), {})
            self.forms.append(self.active)
        elif tag == "input" and self.active and attrs.get("name"):
            if attrs.get("type") in ("hidden", "radio"):
                self.active[1][attrs["name"]] = attrs.get("value", "")
        elif tag == "a":
            self.links.append(attrs.get("href", ""))
        elif tag == "span" and attrs.get("id") == "kc-totp-secret-key":
            self.secret_text = True

    def handle_endtag(self, tag):
        if tag == "form":
            self.active = None
        if tag == "span":
            self.secret_text = False

    def handle_data(self, text):
        if self.secret_text:
            self.manual += text.strip()

    def form(self, route):
        found = next((entry for entry in self.forms if route in entry[0]), None)
        if not found:
            raise RuntimeError("Formulario ausente: " + route)
        return found


def start(browser, endpoint, client="cyberduel-unity", callback=CALLBACK, **extra):
    verifier = secrets.token_urlsafe(32)
    challenge = base64.urlsafe_b64encode(hashlib.sha256(verifier.encode()).digest()).decode().rstrip("=")
    state = secrets.token_urlsafe(32)
    fields = dict(client_id=client, redirect_uri=callback, response_type="code", response_mode="query",
                  scope="openid", state=state, nonce=secrets.token_urlsafe(32),
                  code_challenge_method="S256", code_challenge=challenge, prompt="login")
    fields.update(extra)
    return browser.page(OIDC + endpoint + "?" + parse.urlencode(fields)), verifier, state


def submit(browser, page, form_route, **values):
    action, hidden = Page(page[2]).form(form_route)
    return browser.page(parse.urljoin(BASE, action), dict(hidden, **values))


def code_from(result, state):
    fields = parse.parse_qs(parse.urlsplit(result[1]).query)
    if fields.get("state") != [state] or not fields.get("code"):
        raise RuntimeError("No hubo callback OIDC válido.")
    return fields["code"][0]


def redeem(browser, result, verifier, state, client="cyberduel-unity", callback=CALLBACK):
    status, _, body = browser.page(OIDC + "token", dict(grant_type="authorization_code", client_id=client,
        redirect_uri=callback, code=code_from(result, state), code_verifier=verifier))
    if status != 200:
        raise RuntimeError("No se pudo canjear el código OIDC.")
    return json.loads(body)["access_token"]


def totp(key, counter, digits=6):
    mac = hmac.new(key, struct.pack(">Q", counter), hashlib.sha1).digest()
    offset = mac[-1] & 15
    value = struct.unpack(">I", mac[offset:offset + 4])[0] & 0x7fffffff
    return str(value % (10 ** digits)).zfill(digits)


def epoch():
    return int(time.time()) // 30


def check_enrollment():
    assert totp(b"12345678901234567890", 59 // 30, 8) == "94287082"
    username = "qa-otp-" + secrets.token_hex(5)
    password = secrets.token_urlsafe(25) + "aA9!"
    browser = Browser()
    form, verifier, state = start(browser, "registrations", kc_action="CONFIGURE_TOTP")
    enrollment = submit(browser, form, "/registration", username=username, email=username + "@example.test",
                        firstName="Prueba", lastName="CyberDuel", password=password,
                        **{"password-confirm": password})
    parsed = Page(enrollment[2])
    action, hidden = parsed.form("/required-action")
    if "totpSecret" not in hidden:
        raise RuntimeError("Configure OTP no se abrió tras el registro.")
    # The manual form and the POST must represent the same seed.
    manual_url = next(link for link in parsed.links if "mode=manual" in link)
    manual = browser.page(parse.urljoin(BASE, manual_url))
    manual_page = Page(manual[2])
    _, new_hidden = manual_page.form("/required-action")
    seed = base64.b32decode(manual_page.manual.replace(" ", ""))
    assert hmac.compare_digest(seed, hidden["totpSecret"].encode())
    assert hmac.compare_digest(seed, new_hidden["totpSecret"].encode())
    moment = epoch()
    neighboring = {totp(seed, step) for step in range(moment - 1, moment + 2)}
    incorrect = next(str(i).zfill(6) for i in range(4) if str(i).zfill(6) not in neighboring)
    denied = submit(browser, manual, "/required-action", totp=incorrect, userLabel="Dispositivo ficticio")
    _, denied_hidden = Page(denied[2]).form("/required-action")
    assert "Invalid authenticator code" in denied[2]
    assert hmac.compare_digest(seed, denied_hidden["totpSecret"].encode())
    used = epoch()
    accepted = submit(browser, denied, "/required-action", totp=totp(seed, used), userLabel="Dispositivo ficticio")
    if "Invalid authenticator code" in accepted[2]:
        raise RuntimeError("El código de referencia se rechazó con la misma semilla y época.")
    redeem(browser, accepted, verifier, state)
    print("Configure OTP: código incorrecto rechazado, semilla estable y código RFC 6238 aceptado.", flush=True)
    login = Browser()
    form, verifier, state = start(login, "auth", client="account-console", callback=ACCOUNT)
    challenge = submit(login, form, "/authenticate", username=username, password=password, credentialId="")
    assert 'name="otp"' in challenge[2] and "code" not in parse.parse_qs(parse.urlsplit(challenge[1]).query), (
        "El acceso posterior no pidió OTP.")
    while epoch() == used:
        time.sleep(.25)
    passed = submit(login, challenge, "/authenticate", otp=totp(seed, epoch()))
    token = redeem(login, passed, verifier, state, client="account-console", callback=ACCOUNT)
    print("Acceso por contraseña: Keycloak pidió y validó un nuevo TOTP.", flush=True)
    segment = token.split(".")[1]
    claims = json.loads(base64.urlsafe_b64decode(segment + "=" * (-len(segment) % 4)))
    assert claims.get("sub") and claims.get("azp") == "account-console", "Faltan claims de Account Console."
    assert "realm-management" not in claims.get("resource_access", {}), "Se encontraron permisos administrativos."
    assert "admin" not in claims.get("realm_access", {}).get("roles", []), "Se encontró un rol administrativo."
    html, _, _ = login.page(ACCOUNT, headers={"Accept": "text/html"})
    assert html == 200, "La aplicación de Account Console no respondió."
    headers = {"Authorization": "Bearer " + token, "Accept": "application/json", "Origin": BASE}
    status, _, _ = login.page(ACCOUNT, headers=headers)
    print("Account REST HTTP", status, flush=True)
    credentials, _, body = login.page(ACCOUNT + "credentials", headers=headers)
    print("Account credentials HTTP", credentials, flush=True)
    if credentials == 200:
        assert "otp" in str(json.loads(body)).lower(), "El servicio de cuenta no muestra la credencial OTP."
    return 200 if status == 200 and credentials == 200 else status if status != 200 else credentials


if __name__ == "__main__":
    try:
        raise SystemExit(0 if check_enrollment() == 200 else 1)
    except (AssertionError, KeyError, StopIteration, RuntimeError, OSError, ValueError) as failure:
        if isinstance(failure, (AssertionError, RuntimeError)):
            print("Prueba no completada:", str(failure))
        else:
            print("Prueba no completada:", type(failure).__name__)
        raise SystemExit(1) from None
