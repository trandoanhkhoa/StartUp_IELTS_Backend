using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Startup_IELTS.Models;

[Table("student_feedback")]
public sealed class StudentFeedback
{
    [Column("id")] public Guid Id { get; set; }
    [Column("classroom_id")] public Guid ClassroomId { get; set; }
    [Column("student_id")] public Guid StudentId { get; set; }
    [Column("author_id")] public Guid AuthorId { get; set; }
    [Column("body")] public string Body { get; set; } = "";
    [Column("period")] public string? Period { get; set; }
    [Column("class_course_id")] public Guid? ClassCourseId { get; set; }
    [Column("lesson_id")] public Guid? LessonId { get; set; }
    [Column("lesson_title")] public string? LessonTitle { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    [Column("revision")] public Guid Revision { get; set; }
    [ForeignKey(nameof(AuthorId))] public User Author { get; set; } = null!;
}

public partial class StartupIeltsContext
{
    public DbSet<StudentFeedback> StudentFeedbackEntries => Set<StudentFeedback>();
}
