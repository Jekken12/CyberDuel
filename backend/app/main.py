import os
from contextlib import asynccontextmanager
from urllib.error import URLError
from urllib.request import urlopen

import psycopg
from fastapi import Depends, FastAPI, HTTPException
from fastapi.responses import JSONResponse

from .auth import JWKS_URL, Player, authenticate
from .biometrics import engine, router
from .profiles import Profile, ProfileUpdate, connect, migrate, profile


@asynccontextmanager
async def lifespan(_app):
    migrate()
    try:
        yield
    finally:
        engine.close()


app = FastAPI(title="Cyber Duel Profiles", docs_url=None, redoc_url=None, openapi_url=None, lifespan=lifespan)
app.include_router(router)


@app.exception_handler(psycopg.Error)
def storage_error(_request, _error):
    return JSONResponse(status_code=503, content={"detail": "Almacenamiento no disponible."})


@app.get("/health")
def health():
    try:
        with connect() as db:
            db.execute("SELECT 1")
        with urlopen(JWKS_URL, timeout=3):
            pass
    except (psycopg.Error, URLError, TimeoutError):
        raise HTTPException(503, "Servicios de identidad no disponibles.") from None
    return {"status": "ok", "google_configured": os.environ.get("GOOGLE_CONFIGURED") == "true"}


@app.get("/me", response_model=Profile)
def me(player: Player = Depends(authenticate)):
    return profile(player)


@app.put("/me/profile", response_model=Profile)
def update_me(update: ProfileUpdate, player: Player = Depends(authenticate)):
    return profile(player, update)
