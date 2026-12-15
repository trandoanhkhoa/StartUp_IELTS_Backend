using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Startup_IELTS.Models;

[Table("course_templates")]
public sealed class CourseTemplate
{
    [Column("id")] public Guid Id { get; set; }
    [Column("teacher_id")] public Guid TeacherId { get; set; }
    [Column("content", TypeName = "jsonb")] public JsonElement Content { get; set; }
    [Column("revision")] public Guid Revision { get; set; }
    [Column("archived_at")] public DateTime? ArchivedAt { get; set; }
}

[Table("class_courses")]
public sealed class ClassCourse
{
    [Column("id")] public Guid Id { get; set; }
    [Column("classroom_id")] public Guid ClassroomId { get; set; }
    [ForeignKey(nameof(TemplateId))] public CourseTemplate Template { get; set; } = null!;
    [Column("template_id")] public Guid TemplateId { get; set; }
    [Column("content", TypeName = "jsonb")] public JsonElement Content { get; set; }
}

[Table("course_materials")]
public sealed class CourseMaterial
{
    [Column("id")] public Guid Id { get; set; }
    [Column("template_id")] public Guid TemplateId { get; set; }
    [Column("file_name")] public string FileName { get; set; } = "";
    [Column("content_type")] public string ContentType { get; set; } = "";
    [Column("content")] public byte[] Content { get; set; } = [];
}

[PrimaryKey(nameof(ClassCourseId), nameof(StudentId), nameof(ItemId))]
[Table("class_course_progress")]
public sealed class ClassCourseProgress
{
    [Column("class_course_id")] public Guid ClassCourseId { get; set; }
    [Column("student_id")] public Guid StudentId { get; set; }
    [Column("item_id")] public Guid ItemId { get; set; }
    [Column("attempt_id")] public Guid? AttemptId { get; set; }
    [Column("completed_at")] public DateTime CompletedAt { get; set; }
}
