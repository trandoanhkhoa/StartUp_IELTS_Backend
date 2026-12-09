BEGIN;

CREATE TABLE IF NOT EXISTS practice_attempts (
    id uuid PRIMARY KEY,
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    kind text NOT NULL CHECK (kind IN ('reading', 'listening', 'listening-full', 'dictation')),
    exercise_id bigint NOT NULL CHECK (exercise_id > 0),
    section integer NOT NULL DEFAULT 0 CHECK (section BETWEEN 0 AND 3),
    title text NOT NULL,
    started_at timestamptz NOT NULL DEFAULT now(),
    completed_at timestamptz,
    result jsonb,
    CHECK ((completed_at IS NULL) = (result IS NULL))
);

CREATE INDEX IF NOT EXISTS practice_attempts_user_exercise_idx
    ON practice_attempts (user_id, kind, exercise_id, section);
CREATE INDEX IF NOT EXISTS practice_attempts_user_history_idx
    ON practice_attempts (user_id, completed_at DESC) WHERE completed_at IS NOT NULL;

CREATE TABLE IF NOT EXISTS student_vocabulary (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    term varchar(160) NOT NULL,
    normalized_term text NOT NULL,
    kind text NOT NULL CHECK (kind IN ('reading', 'listening')),
    exercise_id bigint NOT NULL CHECK (exercise_id > 0),
    section integer NOT NULL DEFAULT 0 CHECK (section BETWEEN 0 AND 3),
    meaning varchar(500) NOT NULL DEFAULT '',
    mastered boolean NOT NULL DEFAULT false,
    created_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (user_id, normalized_term)
);

COMMIT;
