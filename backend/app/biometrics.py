import asyncio
import hmac
import json
import math
import os
from datetime import datetime, timezone
from threading import BoundedSemaphore
from uuid import UUID, uuid4

from cryptography.exceptions import InvalidTag
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from fastapi import APIRouter, Depends, HTTPException, Request, Response
from starlette.concurrency import run_in_threadpool
from starlette.requests import ClientDisconnect

from .auth import Player, authenticate, unauthenticated
from .face_engine import (DISTANCE_THRESHOLD, MAX_IMAGE_BYTES, MODEL, SIZE, EngineBusy,
                          EngineUnavailable, FaceEngine, InvalidCapture)
from .face_weights import ready
from .profiles import connect, profile

router = APIRouter(prefix="/me/face")
engine = FaceEngine()
capture_slot = BoundedSemaphore(1)
CONSENT = "adult-v1"


def cipher():
    try:
        raw = bytes.fromhex(os.environ.get("BIOMETRICS_KEY_HEX", ""))
        return AESGCM(raw) if len(raw) == 32 else None
    except ValueError:
        return None


def associated_data(player, purpose):
    return json.dumps([player.issuer, player.subject, MODEL, purpose]).encode()


def encrypt(key, player, purpose, plain):
    nonce = os.urandom(12)
    return nonce + key.encrypt(nonce, plain, associated_data(player, purpose))


def decrypt(key, player, purpose, data):
    try:
        return key.decrypt(data[:12], data[12:], associated_data(player, purpose))
    except InvalidTag:
        raise HTTPException(503, "No se pueden abrir los datos faciales almacenados.") from None


def distance(first, second):
    if len(first) != SIZE or len(second) != SIZE:
        raise EngineUnavailable()
    return 1 - math.fsum(a * b for a, b in zip(first, second)) / (math.hypot(*first) * math.hypot(*second))


def status(player):
    return {"face_status": profile(player).face_status,
            "configured": cipher() is not None and bool(player.session_id) and ready()}


@router.get("")
def get_status(response: Response, player: Player = Depends(authenticate)):
    response.headers["Cache-Control"] = "no-store"
    return status(player)


@router.post("/access/challenge")
def access_challenge(response: Response, player: Player = Depends(authenticate)):
    current = status(player)
    if not current["configured"]:
        raise HTTPException(503, "La biometría facial no está disponible para esta sesión.")
    keys = (player.issuer, player.subject)
    challenge = uuid4()
    with connect() as db:
        # Serialize issuance with enrollment and deletion for this account.
        db.execute("SELECT 1 FROM player_profiles WHERE issuer = %s AND subject = %s FOR UPDATE", keys)
        if not db.execute("SELECT 1 FROM player_biometrics WHERE issuer = %s AND subject = %s AND model = %s",
                          (*keys, MODEL)).fetchone():
            raise HTTPException(409, "Inicia sesión de forma tradicional y registra tu rostro desde Perfil o Identidad.")
        db.execute("""DELETE FROM face_access_challenges
                      WHERE issuer = %s AND subject = %s AND session_expires <= now()""", keys)
        db.execute(
            """INSERT INTO face_access_challenges (issuer, subject, session_id, challenge,
                                                   challenge_expires, session_expires)
               VALUES (%s, %s, %s, %s, LEAST(now() + interval '90 seconds', to_timestamp(%s)), to_timestamp(%s))
               ON CONFLICT (issuer, subject, session_id) DO UPDATE
               SET challenge = EXCLUDED.challenge, challenge_expires = EXCLUDED.challenge_expires""",
            (*keys, player.session_id, challenge, player.expires, player.expires),
        )
    response.headers["Cache-Control"] = "no-store"
    return {"challenge": str(challenge)}


def consume_challenge(player, challenge, data):
    context = associated_data(player, "access-replay:" + player.session_id)
    key = bytes.fromhex(os.environ["BIOMETRICS_KEY_HEX"])
    capture_tag = hmac.digest(key, context + data, "sha256")
    with connect() as db:
        consumed = db.execute(
            """UPDATE face_access_challenges SET challenge = NULL, capture_tags = array_append(capture_tags, %s)
               WHERE issuer = %s AND subject = %s AND session_id = %s AND challenge = %s
                 AND challenge_expires > now() AND session_expires > now() AND NOT (%s = ANY(capture_tags))
               RETURNING 1""",
            (capture_tag, player.issuer, player.subject, player.session_id, challenge, capture_tag),
        ).fetchone()
    if not consumed:
        raise HTTPException(409, "El reto venció, ya fue usado o la captura se repitió. Toma otra imagen.")


def reserve(player, enroll):
    profile(player)
    keys = (player.issuer, player.subject)
    with connect() as db:
        row = db.execute(
            """SELECT face_revision, model, embedding FROM player_profiles
               LEFT JOIN player_biometrics USING (issuer, subject) WHERE issuer = %s AND subject = %s""", keys
        ).fetchone()
        if enroll == (row["model"] is not None):
            raise HTTPException(409, "Ya hay un rostro registrado. Elimínalo antes de cambiarlo." if enroll
                                else "Registra un rostro antes de verificar tu identidad.")
        if not enroll and row["model"] != MODEL:
            raise HTTPException(409, "El modelo cambió. Elimina el registro facial y vuelve a registrarlo.")
        db.execute("DELETE FROM face_sessions WHERE issuer = %s AND subject = %s AND expires_at <= now()", keys)
        allowed = db.execute(
            """INSERT INTO face_attempts VALUES (%s, %s, now(), now(), 1)
               ON CONFLICT (issuer, subject) DO UPDATE SET last_attempt = now(),
               attempts = CASE WHEN face_attempts.window_start <= now() - interval '10 minutes'
                               THEN 1 ELSE face_attempts.attempts + 1 END,
               window_start = CASE WHEN face_attempts.window_start <= now() - interval '10 minutes'
                                   THEN now() ELSE face_attempts.window_start END
               WHERE face_attempts.last_attempt <= now() - interval '2 seconds'
                 AND (face_attempts.attempts < 5 OR face_attempts.window_start <= now() - interval '10 minutes')
               RETURNING attempts""", keys,
        ).fetchone()
        if not allowed:
            raise HTTPException(429, "Límite de capturas alcanzado. Espera antes de volver a intentarlo.")
    return row


def process(player, key, pending, data, media_type, enroll):
    try:
        embedding, photo = engine.run(data, media_type, enroll)
        if not enroll:
            reference = json.loads(decrypt(key, player, "embedding", pending["embedding"]))
            matched = distance(reference, embedding) <= DISTANCE_THRESHOLD
    except InvalidCapture as error:
        raise HTTPException(422, str(error)) from None
    except EngineBusy:
        raise HTTPException(503, "El procesador facial está ocupado. Inténtalo de nuevo.") from None
    except (EngineUnavailable, ValueError, ZeroDivisionError):
        raise HTTPException(503, "DeepFace no está disponible o agotó el tiempo de procesamiento.") from None
    keys = (player.issuer, player.subject)
    with connect() as db:
        row = db.execute("""SELECT face_revision FROM player_profiles WHERE issuer = %s AND subject = %s
                            FOR UPDATE""", keys).fetchone()
        if datetime.now(timezone.utc).timestamp() >= player.expires:
            raise unauthenticated()
        if row["face_revision"] != pending["face_revision"]:
            raise HTTPException(409, "El registro facial cambió. Vuelve a abrir Perfil.")
        if enroll:
            db.execute(
                """INSERT INTO player_biometrics (issuer, subject, model, embedding, photo, consent_version)
                   VALUES (%s, %s, %s, %s, %s, %s)""",
                (*keys, MODEL, encrypt(key, player, "embedding", json.dumps(embedding).encode()),
                 encrypt(key, player, "photo", photo), CONSENT),
            )
            db.execute("UPDATE player_profiles SET face_revision = face_revision + 1 WHERE issuer = %s AND subject = %s", keys)
        elif matched:
            db.execute(
                """INSERT INTO face_sessions VALUES (%s, %s, %s, to_timestamp(%s))
                   ON CONFLICT (issuer, subject, session_id) DO UPDATE SET expires_at = EXCLUDED.expires_at""",
                (*keys, player.session_id, player.expires),
            )
        else:
            db.execute("DELETE FROM face_sessions WHERE issuer = %s AND subject = %s AND session_id = %s",
                       (*keys, player.session_id))
    return {**status(player), "matched": not enroll and matched}


async def read_capture(request):
    data = bytearray()
    try:
        async with asyncio.timeout(8):
            async for chunk in request.stream():
                if len(data) + len(chunk) > MAX_IMAGE_BYTES:
                    raise HTTPException(413, "La captura supera el límite de 1,5 MB.")
                data.extend(chunk)
    except (TimeoutError, ClientDisconnect):
        raise HTTPException(408, "No se recibió la captura completa.") from None
    if not data:
        raise HTTPException(422, "La captura está vacía.")
    return bytes(data)


async def capture(request, player, enroll, challenge=None):
    key = cipher()
    if key is None or not player.session_id or not ready():
        raise HTTPException(503, "La biometría facial no está disponible para esta sesión.")
    if request.headers.get("X-Face-Consent") != CONSENT:
        raise HTTPException(403, "Se requiere el consentimiento explícito de un participante adulto.")
    media_type = request.headers.get("content-type")
    if media_type not in ("image/jpeg", "image/png"):
        raise HTTPException(415, "Usa JPEG o PNG.")
    length = request.headers.get("content-length")
    if length is not None and (not length.isdecimal() or len(length) > 7 or int(length) > MAX_IMAGE_BYTES):
        raise HTTPException(413, "La captura supera el límite de 1,5 MB.")
    if not capture_slot.acquire(blocking=False):
        raise HTTPException(503, "El procesador facial está ocupado. Inténtalo de nuevo.")
    try:
        pending = await run_in_threadpool(reserve, player, enroll)
        data = await read_capture(request)
        if challenge is not None:
            await run_in_threadpool(consume_challenge, player, challenge, data)
        return await run_in_threadpool(process, player, key, pending, data, media_type, enroll)
    finally:
        capture_slot.release()


@router.post("/enroll", status_code=201)
async def enroll_face(request: Request, player: Player = Depends(authenticate)):
    return await capture(request, player, True)


@router.post("/verify")
async def verify_face(request: Request, player: Player = Depends(authenticate)):
    return await capture(request, player, False)


@router.post("/access/verify")
async def verify_access(request: Request, response: Response, player: Player = Depends(authenticate)):
    try:
        challenge = UUID(request.headers.get("X-Face-Challenge", ""))
    except ValueError:
        raise HTTPException(400, "Falta un reto de acceso facial válido.") from None
    result = await capture(request, player, False, challenge)
    response.headers["Cache-Control"] = "no-store"
    return {**result, "access_authorized": result["matched"] and result["face_status"] == "verified"}


@router.get("/photo")
def get_photo(player: Player = Depends(authenticate)):
    key = cipher()
    if key is None:
        raise HTTPException(503, "La fotografía del perfil no está disponible.")
    with connect() as db:
        row = db.execute("SELECT model, photo FROM player_biometrics WHERE issuer = %s AND subject = %s",
                         (player.issuer, player.subject)).fetchone()
    if not row:
        raise HTTPException(404, "Esta cuenta no tiene fotografía.")
    if row["model"] != MODEL:
        raise HTTPException(503, "La fotografía del perfil no está disponible.")
    return Response(decrypt(key, player, "photo", row["photo"]), media_type="image/jpeg",
                    headers={"Cache-Control": "private, no-store", "X-Content-Type-Options": "nosniff"})


@router.delete("")
def delete_face(response: Response, player: Player = Depends(authenticate)):
    keys = (player.issuer, player.subject)
    with connect() as db:
        db.execute("UPDATE player_profiles SET face_revision = face_revision + 1 WHERE issuer = %s AND subject = %s", keys)
        db.execute("DELETE FROM player_biometrics WHERE issuer = %s AND subject = %s", keys)
    response.headers["Cache-Control"] = "no-store"
    return status(player)
