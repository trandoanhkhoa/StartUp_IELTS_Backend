using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

public sealed partial class ClassroomsController
{
    public sealed record AssignmentInput(
        [Required, MaxLength(32)] string Kind, long ExerciseId, int Section,
        [MaxLength(200)] string? Title, [MaxLength(2000)] string? Description,
        DateTimeOffset Deadline, bool AllStudents, [MaxLength(1000)] Guid[]? StudentIds);

    private IQueryable<Classroom> MyStudentClasses =>
        context.Classrooms.Where(item => item.Members.Any(member => member.StudentId == UserId));

    [Authorize(Roles = Managers)]
    [HttpGet("{classId:guid}/assignments")]
    public async Task<IActionResult> ListAssignments(Guid classId, CancellationToken ct)
    {
        var classroom = await ManagedClasses.AsNoTracking().Where(item => item.Id == classId)
            .Select(item => new { item.Name, item.ArchivedAt }).SingleOrDefaultAsync(ct);
        if (classroom is null) return NotFound();

        var assignments = await context.ClassAssignments.AsNoTracking()
            .Where(item => item.ClassroomId == classId).OrderBy(item => item.Deadline)
            .Select(item => new
            {
                item.Id, item.Kind, item.ExerciseId, item.Section, item.Title, item.Description, item.Deadline,
                recipients = item.Recipients.OrderBy(recipient => recipient.Student.FullName)
                    .ThenBy(recipient => recipient.Student.Email).Select(recipient => new
                    {
                        recipient.Id, studentName = recipient.Student.FullName, studentEmail = recipient.Student.Email,
                        recipient.ReviewedAt, startedAt = (DateTime?)recipient.Attempt!.StartedAt,
                        submittedAt = recipient.Attempt!.CompletedAt, attemptId = (Guid?)recipient.Attempt.Id
                    }).ToList()
            }).ToListAsync(ct);
        var now = DateTime.UtcNow;
        return Ok(new
        {
            classroom,
            assignments = assignments.Select(item => new
            {
                item.Id, item.Kind, item.ExerciseId, item.Section, item.Title, item.Description, item.Deadline,
                recipients = item.recipients.Select(recipient => new
                {
                    recipient.Id, recipient.studentName, recipient.studentEmail, recipient.startedAt,
                    recipient.submittedAt, recipient.ReviewedAt, recipient.attemptId,
                    status = AssignmentStatus(now, item.Deadline, recipient.startedAt, recipient.submittedAt, recipient.ReviewedAt),
                    late = recipient.submittedAt > item.Deadline
                })
            })
        });
    }

    [Authorize(Roles = Managers)]
    [HttpDelete("{classId:guid}/assignments/{assignmentId:guid}")]
    public async Task<IActionResult> DeleteAssignment(Guid classId, Guid assignmentId, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == classId), ct)) return NotFound();

        // Recipient rows cascade, while practice attempts retain their results via ON DELETE SET NULL.
        var deleted = await context.ClassAssignments
            .Where(item => item.Id == assignmentId && item.ClassroomId == classId)
            .ExecuteDeleteAsync(ct);
        if (deleted == 0) return NotFound();
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles = Managers)]
    [HttpPost("{classId:guid}/assignments")]
    public async Task<IActionResult> CreateAssignment(Guid classId, AssignmentInput input, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (!PracticeExercises.Valid(input.Kind, input.ExerciseId, input.Section) || input.Deadline.UtcDateTime <= now ||
            input.Title?.Contains('\0') == true || input.Description?.Contains('\0') == true)
            return BadRequest(new { message = "Bài tập hoặc hạn nộp không hợp lệ." });

        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == classId), ct)) return NotFound();

        var exerciseTitle = await PracticeExercises.Title(context, input.Kind, input.ExerciseId, input.Section, ct);
        if (exerciseTitle is null) return BadRequest(new { message = "Không tìm thấy bài tập." });

        var selected = input.StudentIds?.Distinct().ToArray() ?? [];
        if (!input.AllStudents && selected.Length == 0)
            return BadRequest(new { message = "Hãy chọn ít nhất một học sinh." });

        var students = context.ClassroomMembers.Where(member => member.ClassroomId == classId &&
            member.Student.Role!.Name == "Student" && member.Student.IsActive != false);
        if (!input.AllStudents) students = students.Where(member => selected.Contains(member.StudentId));
        var studentIds = await students.Select(member => member.StudentId).ToListAsync(ct);
        if (studentIds.Count == 0 || (!input.AllStudents && studentIds.Count != selected.Length))
            return BadRequest(new { message = "Chỉ có thể giao bài cho học sinh đang hoạt động trong lớp." });

        var assignment = new ClassAssignment
        {
            Id = Guid.NewGuid(), ClassroomId = classId, Kind = input.Kind, ExerciseId = input.ExerciseId,
            Section = input.Section, Title = string.IsNullOrWhiteSpace(input.Title)
                ? exerciseTitle[..Math.Min(200, exerciseTitle.Length)] : input.Title.Trim(),
            Description = input.Description?.Trim() ?? "", Deadline = input.Deadline.UtcDateTime, CreatedAt = now
        };
        foreach (var studentId in studentIds)
            assignment.Recipients.Add(new AssignmentRecipient { Id = Guid.NewGuid(), StudentId = studentId });
        context.ClassAssignments.Add(assignment);
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(201, new { assignment.Id });
    }

    [Authorize(Roles = Managers)]
    [HttpPost("{classId:guid}/assignments/{assignmentId:guid}/recipients/{recipientId:guid}/complete")]
    public async Task<IActionResult> CompleteAssignment(Guid classId, Guid assignmentId, Guid recipientId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var updated = await context.AssignmentRecipients.Where(item => item.Id == recipientId &&
                item.AssignmentId == assignmentId && item.Assignment.ClassroomId == classId &&
                ManagedClasses.Any(group => group.Id == classId && group.ArchivedAt == null) && item.Attempt!.CompletedAt != null)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.ReviewedAt, item => item.ReviewedAt ?? now), ct);
        return updated == 0 ? NotFound() : NoContent();
    }

    [Authorize(Roles = Managers)]
    [HttpGet("{classId:guid}/assignment-attempts/{id:guid}")]
    public async Task<IActionResult> AssignmentResult(Guid classId, Guid id, CancellationToken ct)
    {
        var result = await context.PracticeAttempts.AsNoTracking()
            .Where(item => item.Id == id && item.CompletedAt != null &&
                item.AssignmentRecipient!.Assignment.ClassroomId == classId &&
                ManagedClasses.Any(group => group.Id == classId))
            .Select(item => item.Result).SingleOrDefaultAsync(ct);
        return result is null ? NotFound() : Ok(result.Value);
    }

    [Authorize(Roles = "Student,Admin")]
    [HttpGet("/api/student/classes/{classId:guid}/assignments")]
    public async Task<IActionResult> MyAssignments(Guid classId, CancellationToken ct)
    {
        var classroom = await MyStudentClasses.AsNoTracking().Where(item => item.Id == classId)
            .Select(item => new { item.Name, item.ArchivedAt }).SingleOrDefaultAsync(ct);
        if (classroom is null) return NotFound();

        var rows = await context.AssignmentRecipients.AsNoTracking()
            .Where(item => item.Assignment.ClassroomId == classId && item.StudentId == UserId)
            .OrderBy(item => item.Assignment.Deadline).Select(item => new
            {
                recipientId = item.Id, item.Assignment.Id, item.Assignment.Kind, item.Assignment.ExerciseId,
                item.Assignment.Section, item.Assignment.Title, item.Assignment.Description, item.Assignment.Deadline,
                startedAt = (DateTime?)item.Attempt!.StartedAt, submittedAt = item.Attempt!.CompletedAt,
                attemptId = (Guid?)item.Attempt.Id, item.ReviewedAt
            }).ToListAsync(ct);

        var now = DateTime.UtcNow;
        return Ok(new
        {
            classroom,
            assignments = rows.Select(item => new
            {
                item.recipientId, item.Id, item.Kind, item.ExerciseId, item.Section, item.Title, item.Description,
                item.Deadline, item.attemptId, item.submittedAt, item.ReviewedAt,
                status = AssignmentStatus(now, item.Deadline, item.startedAt, item.submittedAt, item.ReviewedAt),
                late = item.submittedAt > item.Deadline
            })
        });
    }

    private static string AssignmentStatus(DateTime now, DateTime deadline, DateTime? started, DateTime? submitted, DateTime? reviewed)
    {
        if (reviewed.HasValue) return "completed";
        if (submitted.HasValue) return "submitted";
        if (deadline < now) return "overdue";
        return started.HasValue ? "inProgress" : "notStarted";
    }
}
