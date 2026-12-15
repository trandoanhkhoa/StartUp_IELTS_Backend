using Startup_IELTS.Controllers.Admin;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

public sealed partial class ClassroomsController
{
    public sealed record FeedbackInput([Required, MaxLength(4000)] string Body,
        [MaxLength(160)] string? Period, Guid? ClassCourseId, Guid? LessonId, Guid? Revision);

    private IQueryable<Classroom> FeedbackClasses(IQueryable<Classroom> classes, Guid classId, Guid studentId) =>
        classes.Where(item => item.Id == classId && item.Members.Any(member => member.StudentId == studentId));

    private IQueryable<StudentFeedback> FeedbackEntries(Guid classId, Guid studentId) =>
        context.StudentFeedbackEntries.Where(item => item.ClassroomId == classId && item.StudentId == studentId);

    [Authorize(Roles = Managers)]
    [HttpGet("{classId:guid}/students/{studentId:guid}/feedback")]
    [AccessPermission("students.view")]
    public Task<IActionResult> ListManagedFeedback(Guid classId, Guid studentId, CancellationToken ct) =>
        ListFeedback(ManagedClasses, classId, studentId, ct);

    [Authorize(Roles = "Student,Admin")]
    [HttpGet("/api/student/classes/{classId:guid}/feedback")]
    public Task<IActionResult> ListOwnFeedback(Guid classId, CancellationToken ct) =>
        ListFeedback(context.Classrooms, classId, UserId, ct);

    private async Task<IActionResult> ListFeedback(
        IQueryable<Classroom> classes, Guid classId, Guid studentId, CancellationToken ct)
    {
        var scope = FeedbackClasses(classes, classId, studentId);
        if (!await scope.AnyAsync(ct)) return NotFound();

        return Ok(await FeedbackEntries(classId, studentId).AsNoTracking()
            .Where(item => scope.Any(classroom => classroom.Id == item.ClassroomId))
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.Id)
            .Select(item => new
            {
                item.Id, item.Body, item.Period, item.ClassCourseId, item.LessonId, item.LessonTitle,
                item.CreatedAt, item.UpdatedAt, item.Revision, authorName = item.Author.FullName
            }).ToListAsync(ct));
    }

    [Authorize(Roles = Managers)]
    [HttpPost("{classId:guid}/students/{studentId:guid}/feedback")]
    [AccessPermission("writing.feedback")]
    public Task<IActionResult> CreateFeedback(Guid classId, Guid studentId, FeedbackInput input, CancellationToken ct) =>
        SaveFeedback(classId, studentId, null, input, ct);

    [Authorize(Roles = Managers)]
    [HttpPut("{classId:guid}/students/{studentId:guid}/feedback/{id:guid}")]
    [AccessPermission("writing.feedback")]
    public Task<IActionResult> UpdateFeedback(Guid classId, Guid studentId, Guid id, FeedbackInput input, CancellationToken ct) =>
        SaveFeedback(classId, studentId, id, input, ct);

    private async Task<IActionResult> SaveFeedback(
        Guid classId, Guid studentId, Guid? id, FeedbackInput input, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == classId), ct)) return NotFound();
        if (!await FeedbackClasses(ManagedClasses, classId, studentId).AnyAsync(ct)) return NotFound();

        if (input.ClassCourseId.HasValue != input.LessonId.HasValue)
            return BadRequest(new { message = "Hãy chọn một buổi học hợp lệ." });

        string? lessonTitle = null;
        if (input.ClassCourseId.HasValue)
        {
            var course = await context.ClassCourses.AsNoTracking().Include(item => item.Template)
                .SingleOrDefaultAsync(item => item.Id == input.ClassCourseId && item.ClassroomId == classId, ct);
            lessonTitle = course?.Template.Content.Deserialize<CourseContent>(CourseJson)?.Lessons
                .FirstOrDefault(lesson => lesson.Id == input.LessonId)?.Title;
            if (lessonTitle is null) return BadRequest(new { message = "Buổi học không thuộc lớp này." });
        }

        var body = input.Body.Trim();
        var period = string.IsNullOrWhiteSpace(input.Period) ? null : input.Period.Trim();
        var now = DateTime.UtcNow;
        var revision = Guid.NewGuid();

        if (id.HasValue)
        {
            var entry = FeedbackEntries(classId, studentId).Where(item => item.Id == id);
            if (!await entry.AnyAsync(ct)) return NotFound();

            var updated = await entry.Where(item => item.Revision == input.Revision)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.Body, body)
                    .SetProperty(item => item.Period, period)
                    .SetProperty(item => item.ClassCourseId, input.ClassCourseId)
                    .SetProperty(item => item.LessonId, input.LessonId)
                    .SetProperty(item => item.LessonTitle, lessonTitle)
                    .SetProperty(item => item.UpdatedAt, now)
                    .SetProperty(item => item.Revision, revision), ct);
            if (updated == 0)
                return Conflict(new { message = "Nhận xét đã thay đổi. Hãy đóng biểu mẫu để tải lại." });

            await transaction.CommitAsync(ct);
            return NoContent();
        }

        var feedback = new StudentFeedback
        {
            Id = Guid.NewGuid(), ClassroomId = classId, StudentId = studentId, AuthorId = UserId,
            Body = body, Period = period, ClassCourseId = input.ClassCourseId, LessonId = input.LessonId,
            LessonTitle = lessonTitle, CreatedAt = now, UpdatedAt = now, Revision = revision
        };
        context.StudentFeedbackEntries.Add(feedback);
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(201, new { feedback.Id });
    }
}
