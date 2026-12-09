ALTER TABLE class_course_progress
    ADD COLUMN IF NOT EXISTS attempt_id uuid REFERENCES practice_attempts(id);
