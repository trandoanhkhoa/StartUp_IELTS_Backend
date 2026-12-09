using System.ComponentModel.DataAnnotations.Schema;

namespace Startup_IELTS.Models;

[Table("class_assignments")]
public sealed class ClassAssignment
{
    [Column("id")] public Guid Id { get; set; }
    [Column("classroom_id")] public Guid ClassroomId { get; set; }
    [Column("kind")] public string Kind { get; set; } = null!;
    [Column("exercise_id")] public long ExerciseId { get; set; }
    [Column("section")] public int Section { get; set; }
    [Column("title")] public string Title { get; set; } = null!;
    [Column("description")] public string Description { get; set; } = "";
    [Column("deadline")] public DateTime Deadline { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    public Classroom Classroom { get; set; } = null!;
    public ICollection<AssignmentRecipient> Recipients { get; } = new List<AssignmentRecipient>();
}

[Table("assignment_recipients")]
public sealed class AssignmentRecipient
{
    [Column("id")] public Guid Id { get; set; }
    [Column("assignment_id")] public Guid AssignmentId { get; set; }
    [Column("student_id")] public Guid StudentId { get; set; }
    [Column("reviewed_at")] public DateTime? ReviewedAt { get; set; }
    public ClassAssignment Assignment { get; set; } = null!;
    public User Student { get; set; } = null!;
    public PracticeAttempt? Attempt { get; set; }
}

[Table("class_resources")]
public sealed class ClassResource
{
    [Column("id")] public Guid Id { get; set; }
    [Column("classroom_id")] public Guid ClassroomId { get; set; }
    [Column("title")] public string Title { get; set; } = null!;
    [Column("category")] public string Category { get; set; } = null!;
    [Column("description")] public string Description { get; set; } = "";
    [Column("file_name")] public string FileName { get; set; } = null!;
    [Column("content_type")] public string ContentType { get; set; } = null!;
    [Column("size")] public int Size { get; set; }
    [Column("content")] public byte[] Content { get; set; } = null!;
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    public Classroom Classroom { get; set; } = null!;
}
