BEGIN;
CREATE TABLE IF NOT EXISTS class_assignments (
    id uuid PRIMARY KEY,
    classroom_id uuid NOT NULL REFERENCES classrooms(id) ON DELETE CASCADE,
    kind text NOT NULL CHECK (kind IN ('reading','listening','listening-full','dictation')),
    exercise_id bigint NOT NULL CHECK (exercise_id > 0),
    section integer NOT NULL CHECK (section BETWEEN 0 AND 3 AND (kind='reading' OR section=0)),
    title varchar(200) NOT NULL,
    description varchar(2000) NOT NULL,
    deadline timestamptz NOT NULL,
    created_at timestamptz NOT NULL
);
CREATE INDEX IF NOT EXISTS class_assignments_class_idx ON class_assignments (classroom_id, deadline);
CREATE TABLE IF NOT EXISTS assignment_recipients (
    id uuid PRIMARY KEY,
    assignment_id uuid NOT NULL REFERENCES class_assignments(id) ON DELETE CASCADE,
    student_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    reviewed_at timestamptz,
    UNIQUE (assignment_id, student_id)
);
CREATE INDEX IF NOT EXISTS assignment_recipients_student_idx ON assignment_recipients (student_id, assignment_id);
ALTER TABLE practice_attempts ADD COLUMN IF NOT EXISTS assignment_recipient_id uuid
    REFERENCES assignment_recipients(id) ON DELETE SET NULL;
CREATE UNIQUE INDEX IF NOT EXISTS practice_attempt_recipient_idx
    ON practice_attempts (assignment_recipient_id) WHERE assignment_recipient_id IS NOT NULL;
CREATE TABLE IF NOT EXISTS class_resources (
    id uuid PRIMARY KEY,
    classroom_id uuid NOT NULL REFERENCES classrooms(id) ON DELETE CASCADE,
    title varchar(160) NOT NULL,
    category varchar(80) NOT NULL,
    description varchar(2000) NOT NULL,
    file_name varchar(220) NOT NULL,
    content_type varchar(120) NOT NULL,
    size integer NOT NULL CHECK (size BETWEEN 1 AND 10485760),
    content bytea NOT NULL,
    created_at timestamptz NOT NULL
);
CREATE INDEX IF NOT EXISTS class_resources_class_idx ON class_resources (classroom_id, created_at);
COMMIT;
