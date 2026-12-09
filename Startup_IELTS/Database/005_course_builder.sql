BEGIN;

CREATE TABLE IF NOT EXISTS course_templates (
    id uuid PRIMARY KEY,
    teacher_id uuid NOT NULL REFERENCES users(id),
    content jsonb NOT NULL,
    revision uuid NOT NULL,
    archived_at timestamptz
);
CREATE INDEX IF NOT EXISTS course_templates_teacher_idx ON course_templates (teacher_id);

CREATE TABLE IF NOT EXISTS class_courses (
    id uuid PRIMARY KEY,
    classroom_id uuid NOT NULL REFERENCES classrooms(id),
    template_id uuid NOT NULL REFERENCES course_templates(id),
    content jsonb NOT NULL,
    UNIQUE (classroom_id, template_id)
);

CREATE TABLE IF NOT EXISTS course_materials (
    id uuid PRIMARY KEY,
    template_id uuid NOT NULL REFERENCES course_templates(id),
    file_name text NOT NULL,
    content_type text NOT NULL,
    content bytea NOT NULL CHECK (octet_length(content) BETWEEN 1 AND 10485760)
);
CREATE INDEX IF NOT EXISTS course_materials_template_idx ON course_materials (template_id);

CREATE TABLE IF NOT EXISTS class_course_progress (
    class_course_id uuid NOT NULL REFERENCES class_courses(id),
    student_id uuid NOT NULL REFERENCES users(id),
    item_id uuid NOT NULL,
    completed_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (class_course_id, student_id, item_id)
);

COMMIT;
