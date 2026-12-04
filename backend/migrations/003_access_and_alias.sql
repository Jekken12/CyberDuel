ALTER TABLE player_profiles ADD COLUMN IF NOT EXISTS alias_customized boolean;

CREATE TABLE IF NOT EXISTS face_access_challenges (
    issuer text NOT NULL,
    subject text NOT NULL,
    session_id text NOT NULL,
    challenge uuid,
    challenge_expires timestamptz NOT NULL,
    session_expires timestamptz NOT NULL,
    capture_tags bytea[] NOT NULL DEFAULT '{}',
    PRIMARY KEY (issuer, subject, session_id),
    FOREIGN KEY (issuer, subject) REFERENCES player_biometrics ON DELETE CASCADE
);
