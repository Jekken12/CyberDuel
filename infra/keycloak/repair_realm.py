"""Repair Cyber Duel's local Keycloak 26.8.2 realm through its Admin API."""

import argparse
from contextlib import contextmanager
from getpass import getpass
import json
from pathlib import Path
import subprocess
from urllib import error, parse, request
import uuid

ROOT = Path(__file__).resolve().parents[2]
BASE = "http://localhost:8080"
COMPOSE = ["docker", "compose", "--env-file", "infra/.env", "-f", "infra/docker-compose.yml"]
ACCOUNT_SCOPES = ("basic", "profile", "email", "roles", "web-origins", "acr")
FLOW = "cyberduel-google-otp"


class RepairError(Exception):
    pass


def docker(*args, stdin=None):
    data = stdin.encode("utf-8") if stdin is not None else None
    result = subprocess.run(COMPOSE + list(args), input=data, capture_output=True, cwd=ROOT)
    if result.returncode:
        raise RepairError("Docker o kcadm no completó la operación. Comprueba la sesión administrativa y el stack.")
    return result.stdout.decode("utf-8")


class NoRedirect(request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


class Admin:
    def __init__(self, token, refresh=None):
        self.token = token
        self.refresh = refresh
        self.http = request.build_opener(request.ProxyHandler({}), NoRedirect())

    def __call__(self, path, method="GET", value=None, *, allow_missing=False, can_refresh=True):
        body = json.dumps(value).encode("utf-8") if value is not None else None
        url = BASE + "/admin/realms" + ("/" + path if path else "")
        try:
            req = request.Request(url, data=body, method=method,
                headers={"Authorization": "Bearer " + self.token, "Content-Type": "application/json"})
            with self.http.open(req, timeout=10) as response:
                data = response.read()
                return json.loads(data) if data else None
        except error.HTTPError as exc:
            if exc.code == 401 and self.refresh and can_refresh:
                self.token = self.refresh()
                return self(path, method, value, allow_missing=allow_missing, can_refresh=False)
            if allow_missing and exc.code == 404:
                return None
            raise RepairError(f"Keycloak rechazó la operación administrativa ({method}, HTTP {exc.code}).") from None


def find_token(value):
    if isinstance(value, dict):
        for name in ("access_token", "token"):
            candidate = value.get(name)
            if isinstance(candidate, str) and candidate.count(".") == 2:
                return candidate
        values = value.values()
    elif isinstance(value, list):
        values = value
    else:
        return None
    return next((found for part in values if (found := find_token(part))), None)


def cli_token(path):
    token = find_token(json.loads(docker("exec", "-T", "keycloak", "cat", path)))
    if not token:
        raise RepairError("kcadm no devolvió una sesión administrativa.")
    return token


def cli_refresh(path):
    docker("exec", "-T", "keycloak", "/opt/keycloak/bin/kcadm.sh", "get", "realms/master",
           "--fields", "realm", "--config", path)
    return cli_token(path)


@contextmanager
def admin_session(username, password):
    path = "/tmp/cyberduel-repair-" + uuid.uuid4().hex + ".json"
    runner = """
set -eu
umask 077
IFS= read -r username
IFS= read -r password
exec /opt/keycloak/bin/kcadm.sh config credentials --config "$1" \
    --server http://127.0.0.1:8080 --realm master --user "$username" --password "$password"
"""
    try:
        docker("exec", "-T", "keycloak", "bash", "-c", runner, "repair", path, stdin=username + "\n" + password + "\n")
        yield Admin(cli_token(path), lambda: cli_refresh(path))
    finally:
        docker("exec", "-T", "keycloak", "rm", "-f", path)


def repair(api, apply):
    realm = "cyberduel"
    scope_path = realm + "/client-scopes"
    flow_path = realm + "/authentication/flows"
    google_path = realm + "/identity-provider/instances/google"
    scopes = {item["name"]: item for item in api(scope_path)}
    reference = {item["name"]: item for item in api("master/client-scopes")}
    policy = api(realm)
    print("Política OTP activa:",
          policy.get("otpPolicyType"), policy.get("otpPolicyAlgorithm"), policy.get("otpPolicyDigits"),
          policy.get("otpPolicyPeriod"), "s; ventana", policy.get("otpPolicyLookAheadWindow"),
          "; reutilización", policy.get("otpPolicyCodeReusable"))

    clients = {}
    for name in ("account", "account-console"):
        matches = api(realm + "/clients?clientId=" + name)
        if len(matches) != 1:
            raise RepairError(f"No se encontró un único cliente {name}.")
        clients[name] = matches[0]
        print(name + " · ámbitos estándar pendientes:",
              ", ".join(sorted(set(ACCOUNT_SCOPES) - set(matches[0].get("defaultClientScopes", [])))) or "ninguno")
    google = api(google_path, allow_missing=True)
    print("Google:", "configurado" if google and google.get("enabled") else "no habilitado",
          "· flujo OTP administrado:", "sí" if google and google.get("postBrokerLoginFlowAlias") == FLOW else "no")
    events = api(realm + "/events?max=100")
    print("Eventos guardados (últimos 100):", len(events), "· con error:", sum(bool(item.get("error")) for item in events))
    if not apply:
        return

    if google and google.get("postBrokerLoginFlowAlias") not in (None, "", FLOW):
        raise RepairError("Google tiene otro flujo posterior configurado. Revísalo antes de sustituirlo.")
    if not set(ACCOUNT_SCOPES) <= reference.keys():
        raise RepairError("El realm master no contiene todos los ámbitos estándar esperados.")
    existing_flow = next((item for item in api(flow_path) if item["alias"] == FLOW), None)
    executions_path = flow_path + "/" + parse.quote(FLOW) + "/executions"
    if existing_flow:
        executions = api(executions_path)
        if any(item.get("providerId") != "auth-otp-form" for item in executions) or len(executions) > 1:
            raise RepairError("El flujo local tiene otras ejecuciones. Se requiere revisión manual.")

    for name in ACCOUNT_SCOPES:
        if name not in scopes:
            new = {key: value for key, value in reference[name].items() if key not in ("id", "protocolMappers")}
            new["protocolMappers"] = [{key: value for key, value in mapper.items() if key != "id"}
                                     for mapper in reference[name].get("protocolMappers", [])]
            api(scope_path, "POST", new)
    scopes = {item["name"]: item["id"] for item in api(scope_path)}
    for client in clients.values():
        for name in ACCOUNT_SCOPES:
            if name not in client.get("defaultClientScopes", []):
                api(f"{realm}/clients/{client['id']}/default-client-scopes/{scopes[name]}", "PUT")

    if not existing_flow:
        api(flow_path, "POST", {"alias": FLOW, "providerId": "basic-flow", "topLevel": True, "builtIn": False})
    executions = api(executions_path)
    if not executions:
        api(executions_path + "/execution", "POST", {"provider": "auth-otp-form"})
        executions = api(executions_path)
    execution = executions[0]
    if execution["requirement"] != "REQUIRED":
        execution["requirement"] = "REQUIRED"
        api(executions_path, "PUT", execution)
    print("Ámbitos de Account Management restaurados; OTP obligatorio en el flujo posterior.")

    if google and google.get("postBrokerLoginFlowAlias") != FLOW:
        # Keycloak 26.8.2 retains its masked secret when provider/destination/config are unchanged.
        original_config = google.get("config", {}).copy()
        google["postBrokerLoginFlowAlias"] = FLOW
        api(google_path, "PUT", google)
        updated = api(google_path)
        if updated.get("config") != original_config or updated.get("postBrokerLoginFlowAlias") != FLOW:
            raise RepairError("Revisa el estado de Google. El proveedor no quedó como se esperaba.")
        print("Flujo conectado a Google. La configuración OAuth no cambió.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true", help="Aplicar; sin esta opción solo se inspecciona.")
    args = parser.parse_args()
    username = input("Administrador del realm master: ").strip()
    password = getpass("Contraseña (entrada oculta): ")
    if not username or not password:
        parser.error("Se necesita una cuenta administrativa válida.")
    try:
        with admin_session(username, password) as api:
            repair(api, args.apply)
    except (RepairError, OSError) as exc:
        raise SystemExit(str(exc) if isinstance(exc, RepairError) else "Keycloak local no está disponible.") from None


if __name__ == "__main__":
    main()
