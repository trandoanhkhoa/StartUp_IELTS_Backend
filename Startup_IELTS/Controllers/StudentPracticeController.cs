using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

[ApiController]
[Authorize(Roles = "Student,Admin")]
[Route("api/student")]
public sealed class StudentPracticeController(StartupIeltsContext db) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private IQueryable<PracticeAttempt> Attempts => db.PracticeAttempts.Where(item => item.UserId == UserId);
    private IQueryable<StudentVocabulary> VocabularyItems => db.StudentVocabulary.Where(item => item.UserId == UserId);

    public sealed record Attempt(string Kind, long ExerciseId, int Section, JsonElement? Result, Guid? AssignmentId = null,
        Guid? CourseId = null, Guid? CourseItemId = null);
    public sealed record VocabularySource(string Term, string Kind, long ExerciseId, int Section);
    public sealed record VocabularyUpdate(string Term, string? Meaning, bool Mastered);

    [HttpGet("progress")]
    public async Task<IActionResult> Progress(CancellationToken ct) =>
        Ok(await Attempts.AsNoTracking().GroupBy(item => new { item.Kind, item.ExerciseId, item.Section })
            .Select(group => new
            {
                group.Key.Kind, group.Key.ExerciseId, group.Key.Section,
                status = group.Any(item => item.CompletedAt != null) ? "completed" : "inProgress"
            }).ToListAsync(ct));

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken ct)
    {
        var attempts = await Attempts.AsNoTracking().Where(item => item.CompletedAt != null)
            .OrderByDescending(item => item.CompletedAt).Take(100)
            .Select(item => new
            {
                item.Id, item.Kind, item.ExerciseId, item.Section, item.Title, item.CompletedAt,
                item.Result, item.AssignmentRecipientId
            }).ToListAsync(ct);
        return Ok(attempts.Select(item => new
        {
            item.Id, item.Kind, item.ExerciseId, item.Section, item.Title, item.CompletedAt,
            source = item.AssignmentRecipientId.HasValue ? "assignment" : "selfPractice",
            result = item.Kind == "dictation" ? new
            {
                correct = ResultField(item.Result, "correct"),
                total = ResultField(item.Result, "total")
            } : null
        }));
    }

    [HttpGet("exercise-attempts")]
    public async Task<IActionResult> ExerciseAttempts(string kind, long exerciseId, int section, CancellationToken ct)
    {
        if (!PracticeExercises.Valid(kind, exerciseId, section)) return BadRequest();

        return Ok(await Attempts.AsNoTracking()
            .Where(item => item.Kind == kind && item.ExerciseId == exerciseId &&
                item.Section == section && item.CompletedAt != null)
            .OrderByDescending(item => item.CompletedAt).ThenByDescending(item => item.Id)
            .Select(item => new { item.Id, item.CompletedAt }).ToListAsync(ct));
    }


    [HttpGet("attempts/{id:guid}")]
    public async Task<IActionResult> AttemptResult(Guid id, CancellationToken ct)
    {
        var result = await Attempts.AsNoTracking().Where(item => item.Id == id && item.CompletedAt != null)
            .Select(item => item.Result).SingleOrDefaultAsync(ct);
        return result is null ? NotFound() : Ok(result.Value);
    }

    [HttpPut("attempts/{id:guid}")]
    [RequestSizeLimit(131072)]
    public async Task<IActionResult> SaveAttempt(Guid id, Attempt input, CancellationToken ct)
    {
        if (id == Guid.Empty || !PracticeExercises.Valid(input.Kind, input.ExerciseId, input.Section) ||
            input.Result is { ValueKind: not JsonValueKind.Object })
            return BadRequest();

        var courseExercise = input.CourseId.HasValue || input.CourseItemId.HasValue;
        if (courseExercise && (!input.CourseId.HasValue || !input.CourseItemId.HasValue ||
            input.AssignmentId.HasValue || !User.IsInRole("Student")))
            return BadRequest();

        var title = await PracticeExercises.Title(db, input.Kind, input.ExerciseId, input.Section, ct);
        if (title is null) return NotFound();

        Guid? recipientId = null;
        await using var transaction = input.AssignmentId.HasValue || courseExercise
            ? await db.Database.BeginTransactionAsync(ct) : null;
        if (courseExercise)
        {
            var course = await db.ClassCourses.AsNoTracking().Include(item => item.Template).SingleOrDefaultAsync(item => item.Id == input.CourseId, ct);
            var userId = UserId;
            if (course is null || !await ClassroomsController.LockOpenClass(db.Classrooms.Where(item =>
                item.Id == course.ClassroomId && item.Members.Any(member => member.StudentId == userId)), ct))
                return NotFound();

            var content = course.Template.Content.Deserialize<ClassroomsController.CourseContent>(ClassroomsController.CourseJson)!;
            if (!content.Lessons.SelectMany(lesson => lesson.Exercises).Any(exercise =>
                exercise.Id == input.CourseItemId && exercise.Kind == input.Kind &&
                exercise.ExerciseId == input.ExerciseId && exercise.Section == input.Section))
                return NotFound();
        }
        if (input.AssignmentId.HasValue)
        {
            var assignment = input.AssignmentId.Value;
            var userId = UserId;
            var classes = db.Classrooms.Where(item =>
                item.Members.Any(member => member.StudentId == userId) &&
                db.AssignmentRecipients.Any(recipient => recipient.Id == id &&
                    recipient.StudentId == userId && recipient.AssignmentId == assignment &&
                    recipient.Assignment.ClassroomId == item.Id && recipient.Assignment.Kind == input.Kind &&
                    recipient.Assignment.ExerciseId == input.ExerciseId && recipient.Assignment.Section == input.Section));
            if (!await ClassroomsController.LockOpenClass(classes, ct)) return NotFound();
            recipientId = id;
        }
        else if (await db.AssignmentRecipients.AnyAsync(item => item.Id == id, ct))
        {
            return NotFound();
        }

        var matching = Attempts.Where(item => item.Id == id && item.Kind == input.Kind &&
            item.ExerciseId == input.ExerciseId && item.Section == input.Section && item.AssignmentRecipientId == recipientId);
        var now = DateTime.UtcNow;
        if (!await matching.AnyAsync(ct))
        {
            var attempt = new PracticeAttempt
            {
                Id = id, UserId = UserId, Kind = input.Kind, ExerciseId = input.ExerciseId,
                Section = input.Section, Title = title, StartedAt = now, AssignmentRecipientId = recipientId,
                CompletedAt = input.Result is null ? null : now, Result = input.Result
            };
            db.PracticeAttempts.Add(attempt);
            try
            {
                await db.SaveChangesAsync(ct);

            }
            catch (DbUpdateException error) when (error.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                db.Entry(attempt).State = EntityState.Detached;
                if (!await matching.AnyAsync(ct)) return NotFound();
            }
        }

        if (input.Result is not null)
        {
            await matching.Where(item => item.CompletedAt == null).ExecuteUpdateAsync(set => set
                .SetProperty(item => item.CompletedAt, now).SetProperty(item => item.Result, input.Result), ct);
        }
        if (courseExercise && input.Result is not null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""INSERT INTO class_course_progress (class_course_id, student_id, item_id, attempt_id) VALUES ({input.CourseId}, {UserId}, {input.CourseItemId}, {id}) ON CONFLICT (class_course_id, student_id, item_id) DO UPDATE SET attempt_id = EXCLUDED.attempt_id, completed_at = EXCLUDED.completed_at WHERE class_course_progress.attempt_id IS NULL""", ct);
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("vocabulary")]
    public async Task<IActionResult> Vocabulary(CancellationToken ct) =>
        Ok(await VocabularyItems.AsNoTracking().OrderByDescending(item => item.CreatedAt)
            .Select(item => new { item.Id, item.Term, item.Kind, item.ExerciseId, item.Section, item.Meaning, item.Mastered })
            .ToListAsync(ct));

    [HttpPost("vocabulary")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> AddWord(VocabularySource input, CancellationToken ct)
    {
        var term = CleanTerm(input.Term);
        if (term is null || input.Kind is not ("reading" or "listening") ||
            !PracticeExercises.Valid(input.Kind, input.ExerciseId, input.Section))
            return BadRequest();
        if (await PracticeExercises.Title(db, input.Kind, input.ExerciseId, input.Section, ct) is null)
            return NotFound();

        db.StudentVocabulary.Add(new StudentVocabulary
        {
            Id = Guid.NewGuid(), UserId = UserId, Term = term, NormalizedTerm = term.ToLowerInvariant(),
            Kind = input.Kind, ExerciseId = input.ExerciseId, Section = input.Section, CreatedAt = DateTime.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(ct);
            return Ok(new { added = true });
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Ok(new { added = false });
        }
    }

    [HttpPut("vocabulary/{id:guid}")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> UpdateWord(Guid id, VocabularyUpdate input, CancellationToken ct)
    {
        var term = CleanTerm(input.Term);
        var meaning = input.Meaning?.Trim() ?? "";
        if (term is null || meaning.Length > 500) return BadRequest();

        try
        {
            var normalized = term.ToLowerInvariant();
            var updated = await VocabularyItems.Where(item => item.Id == id).ExecuteUpdateAsync(set => set
                .SetProperty(item => item.Term, term).SetProperty(item => item.NormalizedTerm, normalized)
                .SetProperty(item => item.Meaning, meaning).SetProperty(item => item.Mastered, input.Mastered), ct);
            return updated == 0 ? NotFound() : NoContent();
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Conflict(new { message = "Từ này đã có trong danh sách." });
        }
    }

    [HttpDelete("vocabulary/{id:guid}")]
    public async Task<IActionResult> DeleteWord(Guid id, CancellationToken ct) =>
        await VocabularyItems.Where(item => item.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFound() : NoContent();

    private static JsonElement? ResultField(JsonElement? result, string name) =>
        result is { ValueKind: JsonValueKind.Object } json && json.TryGetProperty(name, out var value) ? value : null;

    private static string? CleanTerm(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains('\0')) return null;
        var term = string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return term.Length <= 160 ? term : null;
    }
}
