using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Startup_IELTS.Models;

[Table("classrooms")]
public sealed class Classroom
{
    [Column("id")] public Guid Id { get; set; }
    [Column("teacher_id")] public Guid TeacherId { get; set; }
    [Column("name")] public string Name { get; set; } = null!;
    [Column("description")] public string Description { get; set; } = "";
    [Column("start_date")] public DateOnly? StartDate { get; set; }
    [Column("end_date")] public DateOnly? EndDate { get; set; }
    [Column("join_code")] public string JoinCode { get; set; } = null!;
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("archived_at")] public DateTime? ArchivedAt { get; set; }
    public User Teacher { get; set; } = null!;
    public ICollection<ClassroomMember> Members { get; } = new List<ClassroomMember>();
}

[PrimaryKey(nameof(ClassroomId), nameof(StudentId))]
[Table("classroom_members")]
public sealed class ClassroomMember
{
    [Column("classroom_id")] public Guid ClassroomId { get; set; }
    [Column("student_id")] public Guid StudentId { get; set; }
    [Column("joined_at")] public DateTime JoinedAt { get; set; }
    public Classroom Classroom { get; set; } = null!;
    public User Student { get; set; } = null!;
}
