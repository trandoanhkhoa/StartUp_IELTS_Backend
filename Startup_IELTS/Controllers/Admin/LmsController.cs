using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers.Admin;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/lms")]
public sealed class LmsController(StartupIeltsContext db) : ControllerBase
{
    public sealed record TeacherInput(
        [Required, MaxLength(100)] string Name,
        [Required, EmailAddress, MaxLength(100)] string Email,
        [Required, MinLength(12), MaxLength(72)] string Password);
    public sealed record TeacherUpdate([Required, MaxLength(100)] string Name,
        [Required, EmailAddress, MaxLength(100)] string Email);
    public sealed record StatusInput([Required] bool? Active);
    public sealed record CourseStatusInput([Required] bool? Archived);

    private IQueryable<User> Accounts(string role) => db.Users.Where(user => user.Role!.Name == role);
    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
    private static bool AccountRole(string role) => role is "Teacher" or "Student";
    private IActionResult DuplicateEmail() => Conflict(new { message = "Email đã được sử dụng." });
    private static bool EmailConflict(PostgresException error) => error.SqlState == PostgresErrorCodes.UniqueViolation &&
        error.ConstraintName is "users_email_key" or "users_lower_email_key";

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(Guid? classId, CancellationToken ct)
    {
        var classes = db.Classrooms.Where(item => classId == null || item.Id == classId);
        if (classId.HasValue && !await classes.AnyAsync(ct)) return NotFound();

        var members = classes.SelectMany(item => item.Members);
        var courses = db.ClassCourses.Where(course => classes.Any(item => item.Id == course.ClassroomId));
        var recipients = db.AssignmentRecipients.Where(item => classes.Any(c => c.Id == item.Assignment.ClassroomId));
        var students = Accounts("Student").Where(user => classId == null || members.Any(member => member.StudentId == user.Id));
        var teachers = Accounts("Teacher").Where(user => classId == null || classes.Any(item => item.TeacherId == user.Id));
        var progress = await recipients.GroupBy(_ => 1).Select(group => new
        {
            assigned = group.Count(),
            submitted = group.Count(item => item.Attempt != null && item.Attempt.CompletedAt != null),
            completed = group.Count(item => item.ReviewedAt != null)
        }).SingleOrDefaultAsync(ct);

        return Ok(new
        {
            students = await students.CountAsync(ct),
            teachers = await teachers.CountAsync(ct),
            classrooms = await classes.CountAsync(ct),
            courses = classId.HasValue ? await courses.CountAsync(ct) : await db.CourseTemplates.CountAsync(ct),
            assigned = progress?.assigned ?? 0,
            submitted = progress?.submitted ?? 0,
            completed = progress?.completed ?? 0,
            completedPractice = await db.PracticeAttempts.CountAsync(attempt => attempt.CompletedAt != null &&
                attempt.AssignmentRecipientId == null && students.Any(user => user.Id == attempt.UserId), ct)
        });
    }

    [HttpGet("accounts/{role}")]
    public async Task<IActionResult> ListAccounts(string role, CancellationToken ct)
    {
        if (!AccountRole(role)) return NotFound();
        return Ok(await Accounts(role).AsNoTracking().OrderBy(user => user.FullName).ThenBy(user => user.Email)
            .Select(user => new { user.Id, name = user.FullName, user.Email, active = user.IsActive != false }).ToListAsync(ct));
    }

    [HttpGet("accounts/{role}/{id:guid}")]
    public async Task<IActionResult> Account(string role, Guid id, CancellationToken ct)
    {
        if (!AccountRole(role)) return NotFound();
        var profile = await Accounts(role).AsNoTracking().Where(user => user.Id == id)
            .Select(user => new { user.Id, name = user.FullName, user.Email, active = user.IsActive != false, user.CreatedAt })
            .SingleOrDefaultAsync(ct);
        if (profile is null) return NotFound();

        var classes = db.Classrooms.AsNoTracking().Where(item => role == "Teacher"
            ? item.TeacherId == id : item.Members.Any(member => member.StudentId == id));
        var classrooms = await classes.OrderBy(item => item.Name)
            .Select(item => new { item.Id, item.Name, item.ArchivedAt }).ToListAsync(ct);

        if (role == "Teacher") return Ok(new { profile, classrooms });

        var attempts = db.PracticeAttempts.AsNoTracking().Where(item => item.UserId == id);
        var recipients = db.AssignmentRecipients.AsNoTracking().Where(item => item.StudentId == id);
        var recent = await attempts.Where(item => item.CompletedAt != null).OrderByDescending(item => item.CompletedAt)
            .ThenBy(item => item.Id).Take(10).Select(item => new
            {
                item.Id, item.Kind, item.Title, item.CompletedAt, assigned = item.AssignmentRecipientId != null
            }).ToListAsync(ct);
        return Ok(new
        {
            profile, classrooms, recent,
            practiceCompleted = await attempts.CountAsync(item => item.AssignmentRecipientId == null && item.CompletedAt != null, ct),
            assigned = await recipients.CountAsync(ct),
            submitted = await recipients.CountAsync(item => item.Attempt != null && item.Attempt.CompletedAt != null, ct),
            completed = await recipients.CountAsync(item => item.ReviewedAt != null, ct),
            courseItemsCompleted = await db.ClassCourseProgress.CountAsync(item => item.StudentId == id, ct)
        });
    }

    [HttpPost("teachers")]
    public async Task<IActionResult> CreateTeacher(TeacherInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Password) || Encoding.UTF8.GetByteCount(input.Password) > 72 ||
            input.Password.Contains('\0'))
            return BadRequest(new { message = "Mật khẩu phải có ít nhất 12 ký tự và tối đa 72 byte UTF-8." });

        var email = NormalizeEmail(input.Email);
        if (await db.Users.AnyAsync(user => user.Email.ToLower() == email, ct)) return DuplicateEmail();
        var roleId = await db.Roles.Where(role => role.Name == "Teacher").Select(role => (int?)role.Id).SingleOrDefaultAsync(ct);
        if (roleId is null) return Conflict(new { message = "Chưa cấu hình vai trò Teacher." });

        var user = new User
        {
            Id = Guid.NewGuid(), FullName = input.Name.Trim(), Email = email,
            RoleId = roleId, PasswordHash = BCrypt.Net.BCrypt.HashPassword(input.Password), IsActive = true
        };
        db.Users.Add(user);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException postgres && EmailConflict(postgres))
        { return DuplicateEmail(); }
        return StatusCode(201, new { user.Id });
    }

    [HttpPut("teachers/{id:guid}")]
    public async Task<IActionResult> UpdateTeacher(Guid id, TeacherUpdate input, CancellationToken ct)
    {
        var email = NormalizeEmail(input.Email);
        if (await db.Users.AnyAsync(user => user.Id != id && user.Email.ToLower() == email, ct)) return DuplicateEmail();
        try
        {
            var changed = await Accounts("Teacher").Where(user => user.Id == id)
                .ExecuteUpdateAsync(set => set.SetProperty(user => user.FullName, input.Name.Trim())
                    .SetProperty(user => user.Email, email)
                    .SetProperty(user => user.UpdatedAt, DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)), ct);
            return changed == 0 ? NotFound() : NoContent();
        }
        catch (PostgresException error) when (EmailConflict(error)) { return DuplicateEmail(); }
    }

    [HttpPut("accounts/{role}/{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(string role, Guid id, StatusInput input, CancellationToken ct)
    {
        if (!AccountRole(role)) return NotFound();
        var now = DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified);
        var changed = await Accounts(role).Where(user => user.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.IsActive, input.Active)
                .SetProperty(user => user.UpdatedAt, now), ct);
        return changed == 0 ? NotFound() : NoContent();
    }

    [HttpGet("courses")]
    public async Task<IActionResult> Courses(CancellationToken ct) =>
        Ok(await db.CourseTemplates.AsNoTracking().Select(course => new
        {
            course.Id, course.ArchivedAt, course.Content,
            teacher = db.Users.Where(user => user.Id == course.TeacherId).Select(user => user.FullName).FirstOrDefault(),
            classrooms = (from deployment in db.ClassCourses
                          join classroom in db.Classrooms on deployment.ClassroomId equals classroom.Id
                          where deployment.TemplateId == course.Id
                          orderby classroom.Name
                          select new { classroom.Id, classroom.Name }).ToList()
        }).ToListAsync(ct));

    [HttpPut("courses/{id:guid}/status")]
    public async Task<IActionResult> UpdateCourseStatus(Guid id, CourseStatusInput input, CancellationToken ct)
    {
        var courses = db.CourseTemplates.Where(course => course.Id == id);
        var archived = input.Archived!.Value;
        var updated = await courses.Where(course => (course.ArchivedAt != null) != archived)
            .ExecuteUpdateAsync(set => set.SetProperty(course => course.ArchivedAt, archived ? DateTime.UtcNow : (DateTime?)null)
                .SetProperty(course => course.Revision, Guid.NewGuid()), ct);
        return updated > 0 || await courses.AnyAsync(ct) ? NoContent() : NotFound();
    }
}
