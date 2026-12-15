using Startup_IELTS.Controllers.Admin;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

[ApiController]
[Authorize]
[Route("api/classrooms")]
public sealed partial class ClassroomsController(StartupIeltsContext db) : ControllerBase
{
    private readonly StartupIeltsContext context = db;
    private const string Managers = "Teacher,Admin";
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsAdmin => User.IsInRole("Admin");
    private IQueryable<Classroom> ManagedClasses => IsAdmin
        ? context.Classrooms
        : context.Classrooms.Where(item => item.TeacherId == UserId);

    public sealed record ClassInput([Required, MaxLength(120)] string Name,
        [MaxLength(1000)] string? Description, DateOnly? StartDate, DateOnly? EndDate, Guid? TeacherId);
    public sealed record StudentEmail([Required, EmailAddress, MaxLength(100)] string Email);
    public sealed record JoinInput([Required, MaxLength(32)] string Code);

    [Authorize(Roles = Managers)]
    [HttpGet]
    [AccessPermission("classes.view")]
    public async Task<IActionResult> Classes(CancellationToken ct) =>
        Ok(await ManagedClasses.AsNoTracking().OrderByDescending(item => item.CreatedAt)
            .Select(item => new
            {
                item.Id, item.Name, item.Description, item.StartDate, item.EndDate,
                item.JoinCode, item.ArchivedAt, item.CreatedAt, item.TeacherId,
                teacherName = item.Teacher.FullName, studentsCount = item.Members.Count,
                courses = IsAdmin ? context.ClassCourses.Where(course => course.ClassroomId == item.Id)
                    .Select(course => course.Template.Content.GetProperty("title").GetString()).ToList() : null,
                assignmentsCount = IsAdmin ? context.ClassAssignments.Count(assignment => assignment.ClassroomId == item.Id) : 0,
                assignedCount = IsAdmin ? context.AssignmentRecipients.Count(recipient => recipient.Assignment.ClassroomId == item.Id) : 0,
                completedCount = IsAdmin ? context.AssignmentRecipients.Count(recipient =>
                    recipient.Assignment.ClassroomId == item.Id && recipient.ReviewedAt != null) : 0
            }).ToListAsync(ct));

    [Authorize(Roles = "Admin")]
    [HttpGet("teachers")]
    public async Task<IActionResult> Teachers(CancellationToken ct) =>
        Ok(await context.Users.AsNoTracking().Where(user => user.Role!.Name == "Teacher" && user.IsActive != false)
            .OrderBy(user => user.FullName).Select(user => new { user.Id, name = user.FullName }).ToListAsync(ct));

    [Authorize(Roles = Managers)]
    [HttpPost]
    [AccessPermission("classes.create")]
    public async Task<IActionResult> Create(ClassInput input, CancellationToken ct)
    {
        if (!ValidClass(input)) return InvalidClass();
        if (!IsAdmin && input.TeacherId.HasValue && input.TeacherId != UserId) return Forbid();
        var teacherId = IsAdmin ? input.TeacherId : UserId;
        if (!teacherId.HasValue) return BadRequest(new { message = "Hãy chọn giáo viên phụ trách." });
        if (!await context.Users.AnyAsync(user => user.Id == teacherId && user.Role!.Name == "Teacher" && user.IsActive != false, ct))
            return BadRequest(new { message = "Giáo viên phụ trách không hợp lệ." });

        var classroom = new Classroom
        {
            Id = Guid.NewGuid(),
            TeacherId = teacherId.Value,
            Name = input.Name.Trim(),
            Description = input.Description?.Trim() ?? "",
            StartDate = input.StartDate,
            EndDate = input.EndDate,
            CreatedAt = DateTime.UtcNow,
            JoinCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(8))
        };
        context.Classrooms.Add(classroom);
        await context.SaveChangesAsync(ct);
        return StatusCode(201, new { classroom.Id });
    }

    [Authorize(Roles = Managers)]
    [HttpPut("{id:guid}")]
    [AccessPermission("classes.edit")]
    public async Task<IActionResult> Update(Guid id, ClassInput input, CancellationToken ct)
    {
        if (!ValidClass(input)) return InvalidClass();
        var name = input.Name.Trim();
        var description = input.Description?.Trim() ?? "";
        if (!IsAdmin && input.TeacherId.HasValue && input.TeacherId != UserId) return Forbid();
        var teacherId = IsAdmin ? input.TeacherId : null;
        var eligibleTeachers = context.Users.Where(user => user.Role!.Name == "Teacher" && user.IsActive != false);
        var scope = ManagedClasses.Where(item => item.Id == id && item.ArchivedAt == null);
        var updated = await scope.Where(item => teacherId == null || item.TeacherId == teacherId ||
                eligibleTeachers.Any(user => user.Id == teacherId))
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.Name, name)
                .SetProperty(item => item.TeacherId, item => teacherId ?? item.TeacherId)
                .SetProperty(item => item.Description, description)
                .SetProperty(item => item.StartDate, input.StartDate)
                .SetProperty(item => item.EndDate, input.EndDate), ct);
        if (updated != 0) return NoContent();
        if (teacherId.HasValue && await scope.AnyAsync(ct))
            return BadRequest(new { message = "Hãy chọn giáo viên đang hoạt động." });
        return NotFound();
    }

    [Authorize(Roles = Managers)]
    [HttpPost("{id:guid}/archive")]
    [AccessPermission("classes.delete")]
    public async Task<IActionResult> Archive(Guid id, CancellationToken ct)
    {
        var archivedAt = DateTime.UtcNow;
        var updated = await ManagedClasses.Where(item => item.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.ArchivedAt, item => item.ArchivedAt ?? archivedAt), ct);
        return updated == 0 ? NotFound() : NoContent();
    }

    [Authorize(Roles = Managers)]
    [HttpGet("students")]
    [AccessPermission("students.view")]
    public async Task<IActionResult> Students(CancellationToken ct)
    {
        var memberships = ManagedClasses.SelectMany(item => item.Members);
        return Ok(await context.Users.AsNoTracking()
            .Where(user => user.Role!.Name == "Student" && memberships.Any(member => member.StudentId == user.Id))
            .OrderBy(user => user.FullName).ThenBy(user => user.Email)
            .Select(user => new
            {
                user.Id, name = user.FullName, user.Email, active = user.IsActive != false,
                classes = memberships.Where(member => member.StudentId == user.Id)
                    .OrderBy(member => member.Classroom.Name)
                    .Select(member => new
                    {
                        member.Classroom.Id, member.Classroom.Name, member.JoinedAt, member.Classroom.ArchivedAt
                    }).ToList()
            }).ToListAsync(ct));
    }

    [Authorize(Roles = Managers)]
    [HttpGet("activity")]
    [AccessPermission("students.view")]
    public async Task<IActionResult> Activity(CancellationToken ct)
    {
        var members = ManagedClasses.Where(item => item.ArchivedAt == null).SelectMany(item => item.Members);
        return Ok(await context.PracticeAttempts.AsNoTracking()
            .Where(attempt => attempt.CompletedAt != null && attempt.User.Role!.Name == "Student" &&
                attempt.AssignmentRecipientId != null &&
                members.Any(member => member.ClassroomId == attempt.AssignmentRecipient!.Assignment.ClassroomId &&
                    member.StudentId == attempt.UserId && member.JoinedAt <= attempt.CompletedAt))
            .OrderByDescending(attempt => attempt.CompletedAt).ThenBy(attempt => attempt.Id).Take(12)
            .Select(attempt => new
            {
                attempt.Id, attempt.Kind, attempt.Title, attempt.CompletedAt, studentName = attempt.User.FullName
            }).ToListAsync(ct));
    }

    [Authorize(Roles = Managers)]
    [HttpGet("{id:guid}/students")]
    [AccessPermission("students.view")]
    public async Task<IActionResult> Roster(Guid id, CancellationToken ct)
    {
        var roster = await ManagedClasses.AsNoTracking().Where(item => item.Id == id)
            .Select(item => item.Members.OrderBy(member => member.Student.FullName).ThenBy(member => member.Student.Email)
                .Select(member => new { member.Student.Id, name = member.Student.FullName, member.Student.Email }).ToList())
            .SingleOrDefaultAsync(ct);
        return roster is null ? NotFound() : Ok(roster);
    }

    [Authorize(Roles = Managers)]
    [HttpPost("{id:guid}/students")]
    [AccessPermission("students.edit")]
    public async Task<IActionResult> AddStudent(Guid id, StudentEmail input, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == id), ct)) return NotFound();

        var email = input.Email.Trim().ToLowerInvariant();
        var studentId = await context.Users.AsNoTracking()
            .Where(user => user.Email.ToLower() == email && user.Role!.Name == "Student" && user.IsActive != false)
            .Select(user => (Guid?)user.Id).SingleOrDefaultAsync(ct);
        if (studentId is null)
            return NotFound(new { message = "Không tìm thấy tài khoản Student đang hoạt động với email này." });

        await Enroll(id, studentId.Value, ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles = Managers)]
    [HttpDelete("{id:guid}/students/{studentId:guid}")]
    [AccessPermission("students.edit")]
    public async Task<IActionResult> RemoveStudent(Guid id, Guid studentId, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == id), ct)) return NotFound();
        var removed = await context.ClassroomMembers.Where(member => member.ClassroomId == id && member.StudentId == studentId)
            .ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return removed == 0 ? NotFound() : NoContent();
    }

    [Authorize(Roles = "Student,Admin")]
    [HttpGet("/api/student/classes")]
    [AccessPermission("classes.view")]
    public async Task<IActionResult> StudentClasses(CancellationToken ct) =>
        Ok(await context.ClassroomMembers.AsNoTracking().Where(member => member.StudentId == UserId)
            .OrderByDescending(member => member.JoinedAt).Select(member => new
            {
                member.Classroom.Id, member.Classroom.Name, member.Classroom.Description,
                member.Classroom.StartDate, member.Classroom.EndDate, member.Classroom.ArchivedAt,
                teacherName = member.Classroom.Teacher.FullName
            }).ToListAsync(ct));

    [Authorize(Roles = "Student")]
    [HttpPost("/api/student/classes/join")]
    [AccessPermission("classes.view")]
    public async Task<IActionResult> Join(JoinInput input, CancellationToken ct)
    {
        var code = input.Code.Trim().ToUpperInvariant();
        if (code.Length != 16 || !code.All(Uri.IsHexDigit)) return BadRequest(new { message = "Mã tham gia không hợp lệ." });
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        var classes = context.Classrooms.Where(item => item.JoinCode == code);
        if (!await LockOpenClass(classes, ct))
            return NotFound(new { message = "Không tìm thấy lớp đang nhận học sinh với mã này." });

        var id = await classes.Select(item => item.Id).SingleAsync(ct);
        await Enroll(id, UserId, ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    // Membership changes and archival take the same row lock until their transaction commits.
    internal static async Task<bool> LockOpenClass(IQueryable<Classroom> classes, CancellationToken ct) =>
        await classes.Where(item => item.ArchivedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.ArchivedAt, item => item.ArchivedAt), ct) > 0;

    private async Task Enroll(Guid id, Guid studentId, CancellationToken ct)
    {
        if (await context.ClassroomMembers.AnyAsync(member => member.ClassroomId == id && member.StudentId == studentId, ct)) return;
        context.ClassroomMembers.Add(new ClassroomMember { ClassroomId = id, StudentId = studentId, JoinedAt = DateTime.UtcNow });
        await context.SaveChangesAsync(ct);
    }

    private static bool ValidClass(ClassInput input) =>
        !string.IsNullOrWhiteSpace(input.Name) && !input.Name.Contains('\0') &&
        !(input.Description?.Contains('\0') ?? false) &&
        !(input.StartDate.HasValue && input.EndDate.HasValue && input.StartDate > input.EndDate);

    private BadRequestObjectResult InvalidClass() =>
        BadRequest(new { message = "Hãy nhập tên lớp và kiểm tra khoảng ngày." });
}
