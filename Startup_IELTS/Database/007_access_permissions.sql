CREATE TABLE IF NOT EXISTS access_permissions (
    subject text PRIMARY KEY,
    permissions jsonb NOT NULL
);
