import os
from dataclasses import dataclass

import jwt
from fastapi import Depends, HTTPException
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer

ISSUER = os.environ.get("OIDC_ISSUER", "http://localhost:8080/realms/cyberduel")
JWKS_URL = os.environ.get(
    "OIDC_JWKS_URL", ISSUER + "/protocol/openid-connect/certs"
)
CLIENT_ID = "cyberduel-unity"
AUDIENCE = "cyberduel-api"
PROFILE_SCOPE = "cyberduel-profile"
jwks = jwt.PyJWKClient(JWKS_URL, timeout=3, lifespan=300)
bearer = HTTPBearer(auto_error=False)


@dataclass(frozen=True)
class Player:
    issuer: str
    subject: str
    username: str
    session_id: str | None = None
    expires: int = 0
    otp_verified: bool = False


def unauthenticated():
    return HTTPException(401, "Sesión inválida o expirada.", headers={"WWW-Authenticate": "Bearer"})


def authenticate(headers: HTTPAuthorizationCredentials | None = Depends(bearer)) -> Player:
    if not headers or len(headers.credentials) > 12000:
        raise unauthenticated()
    token = headers.credentials
    try:
        header = jwt.get_unverified_header(token)
        if header.get("alg") != "RS256" or not isinstance(header.get("kid"), str):
            raise unauthenticated()
        key = jwks.get_signing_key_from_jwt(token)
        claims = jwt.decode(
            token, key.key, algorithms=["RS256"], audience=AUDIENCE, issuer=ISSUER,
            options={"require": ["exp", "iat", "iss", "sub", "aud"]},
        )
    except jwt.PyJWKClientConnectionError:
        raise HTTPException(503, "Proveedor de identidad no disponible.") from None
    except (jwt.PyJWTError, ValueError):
        raise unauthenticated() from None
    subject = claims["sub"]
    if not isinstance(subject, str) or not (1 <= len(subject) <= 255):
        raise unauthenticated()
    scope = claims.get("scope")
    if (claims.get("typ") != "Bearer" or claims.get("azp") != CLIENT_ID
            or not isinstance(scope, str) or PROFILE_SCOPE not in scope.split()):
        raise HTTPException(403, "El token no concede acceso al perfil.")
    username = claims.get("preferred_username")
    session_id = claims.get("sid") or claims.get("session_state")
    if not isinstance(session_id, str) or not 1 <= len(session_id) <= 255:
        session_id = None
    amr = claims.get("amr")
    return Player(ISSUER, subject, username if isinstance(username, str) else "",
                  session_id, int(claims["exp"]), isinstance(amr, list) and "otp" in amr)
