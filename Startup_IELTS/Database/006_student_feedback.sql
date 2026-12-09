BEGIN;
CREATE TABLE IF NOT EXISTS student_feedback (
    id uuid PRIMARY KEY,
    classroom_id uuid NOT NULL REFERENCES classrooms(id),
    student_id uuid NOT NULL REFERENCES users(id),
    author_id uuid NOT NULL REFERENCES users(id),
    body varchar(4000) NOT NULL CHECK (length(btrim(body)) > 0),
    period varchar(160),
    class_course_id uuid REFERENCES class_courses(id),
    lesson_id uuid,
    lesson_title text,
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL,
    revision uuid NOT NULL,
    CHECK ((class_course_id IS NULL AND lesson_id IS NULL AND lesson_title IS NULL)
        OR (class_course_id IS NOT NULL AND lesson_id IS NOT NULL AND lesson_title IS NOT NULL))
);
CREATE INDEX IF NOT EXISTS student_feedback_history_idx
    ON student_feedback (classroom_id, student_id, created_at DESC, id DESC);
COMMIT;
