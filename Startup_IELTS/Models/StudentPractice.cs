using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace Startup_IELTS.Models;

[Table("practice_attempts")]
public sealed class PracticeAttempt
{
    [Column("id")] public Guid Id { get; set; }
    [Column("user_id")] public Guid UserId { get; set; }
    [Column("kind")] public string Kind { get; set; } = null!;
    [Column("exercise_id")] public long ExerciseId { get; set; }
    [Column("section")] public int Section { get; set; }
    [Column("title")] public string Title { get; set; } = null!;
    [Column("started_at")] public DateTime StartedAt { get; set; }
    [Column("completed_at")] public DateTime? CompletedAt { get; set; }
    [Column("result", TypeName = "jsonb")] public JsonElement? Result { get; set; }
    [Column("assignment_recipient_id")] public Guid? AssignmentRecipientId { get; set; }
    public AssignmentRecipient? AssignmentRecipient { get; set; }
    public User User { get; set; } = null!;
}

[Table("student_vocabulary")]
public sealed class StudentVocabulary
{
    [Column("id")] public Guid Id { get; set; }
    [Column("user_id")] public Guid UserId { get; set; }
    [Column("term")] public string Term { get; set; } = null!;
    [Column("normalized_term")] public string NormalizedTerm { get; set; } = null!;
    [Column("kind")] public string Kind { get; set; } = null!;
    [Column("exercise_id")] public long ExerciseId { get; set; }
    [Column("section")] public int Section { get; set; }
    [Column("meaning")] public string Meaning { get; set; } = "";
    [Column("mastered")] public bool Mastered { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
}
