ALTER TABLE player_profiles ADD COLUMN IF NOT EXISTS face_revision bigint NOT NULL DEFAULT 0;

CREATE TABLE IF NOT EXISTS player_biometrics (
    issuer text NOT NULL,
    subject text NOT NULL,
    model text NOT NULL,
    embedding bytea NOT NULL,
    photo bytea NOT NULL,
    consent_version text NOT NULL,
    enrolled_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (issuer, subject),
    FOREIGN KEY (issuer, subject) REFERENCES player_profiles ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS face_sessions (
    issuer text NOT NULL,
    subject text NOT NULL,
    session_id text NOT NULL,
    expires_at timestamptz NOT NULL,
    PRIMARY KEY (issuer, subject, session_id),
    FOREIGN KEY (issuer, subject) REFERENCES player_biometrics ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS face_attempts (
    issuer text NOT NULL,
    subject text NOT NULL,
    window_start timestamptz NOT NULL,
    last_attempt timestamptz NOT NULL,
    attempts integer NOT NULL CHECK (attempts BETWEEN 1 AND 5),
    PRIMARY KEY (issuer, subject),
    FOREIGN KEY (issuer, subject) REFERENCES player_profiles ON DELETE CASCADE
);
