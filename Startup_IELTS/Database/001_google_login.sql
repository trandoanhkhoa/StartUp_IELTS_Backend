BEGIN;

CREATE UNIQUE INDEX IF NOT EXISTS users_lower_email_key ON users (lower(email));

CREATE TABLE IF NOT EXISTS google_identities (
    subject varchar(255) PRIMARY KEY,
    user_id uuid NOT NULL UNIQUE REFERENCES users(id) ON DELETE CASCADE
);

COMMIT;
