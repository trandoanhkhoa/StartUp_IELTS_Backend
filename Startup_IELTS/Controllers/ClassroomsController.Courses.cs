using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

public sealed partial class ClassroomsController
{
    public sealed record CourseExercise(Guid Id, string Kind, long ExerciseId, int Section, string? Title);
    public sealed record CourseFile(Guid Id, string? Name);
    public sealed record CourseLesson(Guid Id, string Title, string? Notes, CourseExercise[] Exercises, CourseFile[] Materials);
    public sealed record CourseContent(
        [Required, MaxLength(200)] string Title, [MaxLength(4000)] string? Description,
        [MaxLength(100)] CourseLesson[] Lessons);
    public sealed record SaveCourseInput(Guid Revision, [Required] CourseContent Content);
    public sealed record PublishCourseInput(Guid ClassId);

    internal static readonly JsonSerializerOptions CourseJson = new(JsonSerializerDefaults.Web);

    private IQueryable<CourseTemplate> ManagedTemplates => context.CourseTemplates
        .Where(course => IsAdmin || course.TeacherId == UserId);

    private IQueryable<ClassCourse> VisibleCourses(Guid classId)
    {
        var classes = User.IsInRole("Student") ? MyStudentClasses : ManagedClasses;
        return context.ClassCourses.Include(course => course.Template).Where(course => course.ClassroomId == classId &&
            classes.Any(item => item.Id == classId));
    }

    [Authorize(Roles = Managers)]
    [HttpGet("course-templates")]
    public async Task<IActionResult> ListCourseTemplates(CancellationToken ct) =>
        Ok(await ManagedTemplates.AsNoTracking().OrderBy(course => course.ArchivedAt)
            .Select(course => new { course.Id, course.Content, course.Revision, course.ArchivedAt }).ToListAsync(ct));

    [Authorize(Roles = Managers)]
    [HttpPost("course-templates")]
    public async Task<IActionResult> CreateCourseTemplate(CourseContent input, CancellationToken ct)
    {
        var content = await ValidateCourse(input, Guid.Empty, ct);
        if (content is null) return BadRequest(new { message = "Nội dung khóa học không hợp lệ." });

        var course = new CourseTemplate
        {
            Id = Guid.NewGuid(), TeacherId = UserId, Content = content.Value, Revision = Guid.NewGuid()
        };
        context.CourseTemplates.Add(course);
        await context.SaveChangesAsync(ct);
        return StatusCode(201, new { course.Id, course.Content, course.Revision, course.ArchivedAt });
    }

    [Authorize(Roles = Managers)]
    [HttpPut("course-templates/{id:guid}")]
    public async Task<IActionResult> UpdateCourseTemplate(Guid id, SaveCourseInput input, CancellationToken ct)
    {
        var scope = ManagedTemplates.Where(course => course.Id == id);
        if (!await scope.AnyAsync(ct)) return NotFound();
        var content = await ValidateCourse(input.Content, id, ct);
        if (content is null) return BadRequest(new { message = "Nội dung khóa học không hợp lệ." });

        var revision = Guid.NewGuid();
        var changed = await scope.Where(course => course.Revision == input.Revision && course.ArchivedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(course => course.Content, content.Value)
                .SetProperty(course => course.Revision, revision), ct);
        if (changed == 0) return Conflict(new { message = "Khóa học đã thay đổi. Hãy tải lại trước khi lưu." });
        return Ok(new { id, content, revision, archivedAt = (DateTime?)null });
    }

    [Authorize(Roles = Managers)]
    [HttpPost("course-templates/{id:guid}/archive")]
    public async Task<IActionResult> ArchiveCourseTemplate(Guid id, CancellationToken ct)
    {
        var scope = ManagedTemplates.Where(course => course.Id == id);
        if (!await scope.AnyAsync(ct)) return NotFound();
        await scope.Where(course => course.ArchivedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(course => course.ArchivedAt, DateTime.UtcNow), ct);
        return NoContent();
    }

    [Authorize(Roles = Managers)]
    [HttpPost("course-templates/{id:guid}/restore")]
    public async Task<IActionResult> RestoreCourseTemplate(Guid id, CancellationToken ct)
    {
        var scope = ManagedTemplates.Where(course => course.Id == id);
        if (!await scope.AnyAsync(ct)) return NotFound();
        await scope.Where(course => course.ArchivedAt != null)
            .ExecuteUpdateAsync(update => update.SetProperty(course => course.ArchivedAt, (DateTime?)null)
                .SetProperty(course => course.Revision, Guid.NewGuid()), ct);
        return NoContent();
    }

    [Authorize(Roles = Managers)]
    [HttpPost("course-templates/{id:guid}/publish")]
    public async Task<IActionResult> PublishCourse(Guid id, PublishCourseInput input, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == input.ClassId), ct)) return NotFound();

        var template = await ManagedTemplates.AsNoTracking()
            .SingleOrDefaultAsync(course => course.Id == id && course.ArchivedAt == null, ct);
        if (template is null) return NotFound();
        if (template.Content.Deserialize<CourseContent>(CourseJson)!.Lessons.Length == 0)
            return BadRequest(new { message = "Hãy thêm ít nhất một buổi học." });

        var existing = await context.ClassCourses.AsNoTracking()
            .SingleOrDefaultAsync(course => course.ClassroomId == input.ClassId && course.TemplateId == id, ct);
        if (existing is not null) return Ok(new { existing.Id });

        var course = new ClassCourse
        {
            Id = Guid.NewGuid(), ClassroomId = input.ClassId, TemplateId = id, Content = template.Content
        };
        context.ClassCourses.Add(course);
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(201, new { course.Id });
    }

    [Authorize(Roles = Managers)]
    [HttpPost("course-templates/{id:guid}/materials")]
    [RequestSizeLimit(MaxResourceBytes + 65536)]
    public async Task<IActionResult> UploadCourseMaterial(Guid id, IFormFile file, CancellationToken ct)
    {
        if (!await ManagedTemplates.AnyAsync(course => course.Id == id && course.ArchivedAt == null, ct))
            return NotFound();
        var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (file.Length is <= 0 or > MaxResourceBytes || name.Length > 255 ||
            Path.GetExtension(name).ToLowerInvariant() is not (".pdf" or ".docx" or ".pptx"))
            return BadRequest(new { message = "Chỉ hỗ trợ PDF, DOCX, PPTX tối đa 10 MB." });

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        var type = ResourceContentType(name, bytes);
        if (type is null) return BadRequest(new { message = "Nội dung tệp không đúng định dạng." });

        var material = new CourseMaterial
        {
            Id = Guid.NewGuid(), TemplateId = id, FileName = name, ContentType = type, Content = bytes
        };
        context.CourseMaterials.Add(material);
        await context.SaveChangesAsync(ct);
        return Ok(new { material.Id, name });
    }

    [Authorize(Roles = "Teacher,Student,Admin")]
    [HttpGet("{classId:guid}/courses")]
    public async Task<IActionResult> ListClassCourses(Guid classId, CancellationToken ct)
    {
        var classes = User.IsInRole("Student") ? MyStudentClasses : ManagedClasses;
        if (!await classes.AnyAsync(item => item.Id == classId, ct)) return NotFound();
        var courses = await VisibleCourses(classId).AsNoTracking().ToListAsync(ct);
        var ids = courses.Select(course => course.Id).ToArray();
        var students = context.ClassroomMembers.Where(member => member.ClassroomId == classId);
        if (User.IsInRole("Student")) students = students.Where(member => member.StudentId == UserId);
        var roster = await students.Select(member => new
        {
            id = member.StudentId, name = member.Student.FullName ?? member.Student.Email
        }).ToListAsync(ct);
        var studentIds = roster.Select(student => student.id).ToArray();
        var progress = await context.ClassCourseProgress.AsNoTracking()
            .Where(item => ids.Contains(item.ClassCourseId) && studentIds.Contains(item.StudentId))
            .ToListAsync(ct);
        var byCourse = progress.ToLookup(item => item.ClassCourseId);
        return Ok(courses.Select(course =>
        {
            var lessons = course.Template.Content.Deserialize<CourseContent>(CourseJson)!.Lessons;
            var lessonIds = lessons.Select(lesson => lesson.Id).ToHashSet();
            var exerciseIds = lessons.SelectMany(lesson => lesson.Exercises).Select(item => item.Id).ToHashSet();
            return new
            {
                course.Id, course.Template.Content, students = roster,
                editableTemplate = !User.IsInRole("Student") && course.Template.ArchivedAt == null &&
                    (IsAdmin || course.Template.TeacherId == UserId)
                    ? new { course.Template.Id, course.Template.Revision } : null,
                progress = byCourse[course.Id].Where(item => lessonIds.Contains(item.ItemId) ||
                    (item.AttemptId.HasValue && exerciseIds.Contains(item.ItemId)))
            };
        }));
    }

    [Authorize(Roles = "Student")]
    [HttpPut("{classId:guid}/courses/{courseId:guid}/progress/{itemId:guid}")]
    public async Task<IActionResult> CompleteCourseItem(Guid classId, Guid courseId, Guid itemId, CancellationToken ct)
    {
        var course = await VisibleCourses(classId).AsNoTracking().SingleOrDefaultAsync(item => item.Id == courseId, ct);
        if (course is null) return NotFound();
        var content = course.Template.Content.Deserialize<CourseContent>(CourseJson)!;
        if (!content.Lessons.Any(lesson => lesson.Id == itemId))
            return NotFound();

        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(MyStudentClasses.Where(item => item.Id == classId), ct)) return NotFound();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO class_course_progress (class_course_id, student_id, item_id) VALUES ({courseId}, {UserId}, {itemId}) ON CONFLICT DO NOTHING""", ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    [Authorize(Roles = "Teacher,Student,Admin")]
    [HttpGet("{classId:guid}/courses/{courseId:guid}/materials/{materialId:guid}")]
    public async Task<IActionResult> DownloadCourseMaterial(Guid classId, Guid courseId, Guid materialId, CancellationToken ct)
    {
        var course = await VisibleCourses(classId).AsNoTracking().SingleOrDefaultAsync(item => item.Id == courseId, ct);
        if (course is null || !course.Template.Content.Deserialize<CourseContent>(CourseJson)!.Lessons
            .Any(lesson => lesson.Materials.Any(file => file.Id == materialId))) return NotFound();

        var material = await context.CourseMaterials.AsNoTracking()
            .SingleOrDefaultAsync(file => file.Id == materialId && file.TemplateId == course.TemplateId, ct);
        return material is null ? NotFound() : File(material.Content, material.ContentType, material.FileName);
    }

    private async Task<JsonElement?> ValidateCourse(CourseContent content, Guid templateId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(content.Title) || content.Title.Length > 200 ||
            content.Description?.Length > 4000 || content.Lessons is null || content.Lessons.Length > 100)
            return null;

        var itemIds = new HashSet<Guid>();
        var cleanLessons = new List<CourseLesson>();
        var files = await context.CourseMaterials.AsNoTracking().Where(file => file.TemplateId == templateId)
            .Select(file => new { file.Id, file.FileName }).ToDictionaryAsync(file => file.Id, file => file.FileName, ct);
        foreach (var lesson in content.Lessons)
        {
            if (lesson is null || lesson.Id == Guid.Empty || !itemIds.Add(lesson.Id) ||
                string.IsNullOrWhiteSpace(lesson.Title) || lesson.Title.Length > 200 || lesson.Notes?.Length > 4000 ||
                lesson.Materials is null || lesson.Materials.Length > 20 ||
                lesson.Exercises is null || lesson.Exercises.Length > 20)
                return null;

            var materials = new List<CourseFile>();
            foreach (var file in lesson.Materials)
            {
                if (file is null || !files.TryGetValue(file.Id, out var name)) return null;
                materials.Add(new CourseFile(file.Id, name));
            }
            var exercises = new List<CourseExercise>();
            foreach (var exercise in lesson.Exercises)
            {
                if (exercise is null || exercise.Id == Guid.Empty || !itemIds.Add(exercise.Id) ||
                    string.IsNullOrWhiteSpace(exercise.Kind) ||
                    !PracticeExercises.Valid(exercise.Kind, exercise.ExerciseId, exercise.Section)) return null;
                var title = await PracticeExercises.Title(context, exercise.Kind, exercise.ExerciseId, exercise.Section, ct);
                if (title is null) return null;
                exercises.Add(exercise with { Title = title });
            }
            cleanLessons.Add(lesson with
            {
                Title = lesson.Title.Trim(), Materials = materials.Distinct().ToArray(), Exercises = exercises.ToArray()
            });
        }
        return JsonSerializer.SerializeToElement(content with { Title = content.Title.Trim(), Lessons = cleanLessons.ToArray() }, CourseJson);
    }
}
