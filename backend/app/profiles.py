import os
from pathlib import Path
from typing import Literal
from uuid import uuid4

import psycopg
from psycopg.rows import dict_row
from pydantic import BaseModel, ConfigDict, field_validator

from .auth import Player

Faction = Literal["AEGIS", "GHOST"]
Avatar = Literal["generic", "shield", "fingerprint"]


class ProfileUpdate(BaseModel):
    model_config = ConfigDict(extra="forbid")
    alias: str | None = None
    faction: Faction | None = None
    avatar: Avatar | None = None

    @field_validator("alias")
    @classmethod
    def validate_alias(cls, value):
        if value is None:
            return value
        value = value.strip()
        if not valid_alias(value):
            raise ValueError("Usa 2 a 20 letras, números, espacios, guiones o guiones bajos.")
        return value


class Profile(BaseModel):
    operator_id: str
    alias: str
    alias_customized: bool
    faction: Faction | None = None
    avatar: Avatar
    rank: str
    wins: int
    losses: int
    face_status: Literal["not_enrolled", "enrolled", "verified"]
    otp_verified: bool


def valid_alias(value):
    return 2 <= len(value) <= 20 and all(c.isalnum() or c in " -_" for c in value)


def connect():
    return psycopg.connect(
        host=os.environ.get("DB_HOST", "postgres"), dbname="profiles", user="profiles",
        password=os.environ["DB_PASSWORD"], connect_timeout=3, row_factory=dict_row,
        options="-c statement_timeout=5000 -c lock_timeout=3000",
    )


def migrate():
    with connect() as db:
        db.execute("SELECT pg_advisory_xact_lock(773002004)")
        for migration in sorted((Path(__file__).resolve().parents[1] / "migrations").glob("*.sql")):
            db.execute(migration.read_text(encoding="utf-8"))


def default_alias(username):
    alias = "".join(c for c in username if c.isalnum() or c in " -_")[:20].strip()
    return alias if valid_alias(alias) else "Operador"


def profile(player: Player, update: ProfileUpdate | None = None) -> Profile:
    keys = (player.issuer, player.subject)
    alias = default_alias(player.username.split("@", 1)[0])
    with connect() as db:
        db.execute(
            """INSERT INTO player_profiles (issuer, subject, operator_id, alias, alias_customized)
               VALUES (%s, %s, %s, %s, false) ON CONFLICT (issuer, subject) DO NOTHING""",
            (*keys, uuid4(), alias),
        )
        if update is not None:
            db.execute(
                """UPDATE player_profiles SET alias = COALESCE(%s, alias), faction = COALESCE(%s, faction),
                   avatar = COALESCE(%s, avatar), alias_customized = CASE WHEN %s::text IS NOT NULL
                   THEN true ELSE alias_customized END WHERE issuer = %s AND subject = %s""",
                (update.alias, update.faction, update.avatar, update.alias, *keys),
            )
        row = db.execute(
            """SELECT operator_id::text, alias, alias_customized, faction, avatar, rank, wins, losses,
                      CASE WHEN b.subject IS NULL THEN 'not_enrolled'
                           WHEN s.expires_at > now() THEN 'verified' ELSE 'enrolled' END AS face_status
               FROM player_profiles p LEFT JOIN player_biometrics b USING (issuer, subject)
               LEFT JOIN face_sessions s ON s.issuer = p.issuer AND s.subject = p.subject AND s.session_id = %s
               WHERE p.issuer = %s AND p.subject = %s""", (player.session_id, *keys),
        ).fetchone()
    if row["alias_customized"] is None:
        row["alias_customized"] = row["alias"] not in (alias, default_alias(player.username), "Operador")
    return Profile(**row, otp_verified=player.otp_verified)
