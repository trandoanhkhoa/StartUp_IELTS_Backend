BEGIN;

CREATE TABLE IF NOT EXISTS classrooms (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    teacher_id uuid NOT NULL REFERENCES users(id),
    name varchar(120) NOT NULL CHECK (btrim(name) <> ''),
    description varchar(1000) NOT NULL DEFAULT '',
    start_date date,
    end_date date,
    join_code varchar(16) NOT NULL UNIQUE,
    created_at timestamptz NOT NULL DEFAULT now(),
    archived_at timestamptz,
    CHECK (start_date IS NULL OR end_date IS NULL OR start_date <= end_date)
);

CREATE INDEX IF NOT EXISTS classrooms_teacher_idx ON classrooms (teacher_id, archived_at);

CREATE TABLE IF NOT EXISTS classroom_members (
    classroom_id uuid NOT NULL REFERENCES classrooms(id) ON DELETE CASCADE,
    student_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    joined_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (classroom_id, student_id)
);

CREATE INDEX IF NOT EXISTS classroom_members_student_idx ON classroom_members (student_id, classroom_id);

COMMIT;
