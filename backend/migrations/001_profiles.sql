CREATE TABLE IF NOT EXISTS player_profiles (
    issuer text NOT NULL,
    subject text NOT NULL,
    operator_id uuid UNIQUE NOT NULL,
    alias varchar(20) NOT NULL,
    faction text CHECK (faction IN ('AEGIS', 'GHOST')),
    avatar text NOT NULL DEFAULT 'generic' CHECK (avatar IN ('generic', 'shield', 'fingerprint')),
    rank text NOT NULL DEFAULT 'Inicial',
    wins integer NOT NULL DEFAULT 0 CHECK (wins >= 0),
    losses integer NOT NULL DEFAULT 0 CHECK (losses >= 0),
    face_status text NOT NULL DEFAULT 'not_enrolled' CHECK (face_status = 'not_enrolled'),
    PRIMARY KEY (issuer, subject)
);
