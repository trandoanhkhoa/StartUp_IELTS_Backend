using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

public sealed partial class ClassroomsController
{
    private const int MaxResourceBytes = 10 * 1024 * 1024;
    public sealed record ResourceDetails([Required, MaxLength(160)] string Title, [Required, MaxLength(80)] string Category,
        [MaxLength(2000)] string? Description);

    [Authorize(Roles = "Teacher,Student,Admin")]
    [HttpGet("{classId:guid}/resources")]
    public async Task<IActionResult> ListResources(Guid classId, CancellationToken ct)
    {
        if (!await AccessibleResourceClasses().AnyAsync(item => item.Id == classId, ct)) return NotFound();
        return Ok(await context.ClassResources.AsNoTracking().Where(item => item.ClassroomId == classId)
            .OrderBy(item => item.Category).ThenByDescending(item => item.CreatedAt)
            .Select(item => new
            {
                item.Id, item.Title, item.Category, item.Description, item.FileName, item.Size, item.CreatedAt
            }).ToListAsync(ct));
    }

    [Authorize(Roles = "Teacher,Student,Admin")]
    [HttpGet("{classId:guid}/resources/{id:guid}/download")]
    public async Task<IActionResult> DownloadResource(Guid classId, Guid id, CancellationToken ct)
    {
        var classes = AccessibleResourceClasses();
        var file = await context.ClassResources.AsNoTracking()
            .Where(item => item.Id == id && item.ClassroomId == classId && classes.Any(group => group.Id == classId))
            .Select(item => new { item.Content, item.ContentType, item.FileName }).SingleOrDefaultAsync(ct);
        if (file is null) return NotFound();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [Authorize(Roles = Managers)]
    [HttpPost("{classId:guid}/resources")]
    [RequestSizeLimit(MaxResourceBytes + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxResourceBytes + 65536)]
    public async Task<IActionResult> UploadResource(Guid classId, [FromForm] ResourceDetails input, IFormFile file, CancellationToken ct)
    {
        if (!ValidResource(input) || file.Length is <= 0 or > MaxResourceBytes)
            return BadRequest(new { message = "Hãy nhập tên, danh mục và chọn tài liệu tối đa 10 MB." });
        if (!await OpenClassResourceScope(classId).AnyAsync(ct)) return NotFound();

        var fileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 220 || fileName.Any(char.IsControl))
            return BadRequest(new { message = "Tên tệp không hợp lệ." });
        using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream, ct);
        var bytes = stream.ToArray();
        var contentType = ResourceContentType(fileName, bytes);
        if (contentType is null)
            return BadRequest(new { message = "Chỉ hỗ trợ tệp PDF, DOCX hoặc PPTX hợp lệ." });

        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == classId), ct)) return NotFound();
        var resource = new ClassResource
        {
            Id = Guid.NewGuid(), ClassroomId = classId, Title = input.Title.Trim(), Category = input.Category.Trim(),
            Description = input.Description?.Trim() ?? "", FileName = fileName, ContentType = contentType,
            Size = bytes.Length, Content = bytes, CreatedAt = DateTime.UtcNow
        };
        context.ClassResources.Add(resource);
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return StatusCode(201, new { resource.Id });
    }

    [Authorize(Roles = Managers)]
    [HttpPut("{classId:guid}/resources/{id:guid}")]
    public async Task<IActionResult> EditResource(Guid classId, Guid id, ResourceDetails input, CancellationToken ct)
    {
        if (!ValidResource(input)) return BadRequest(new { message = "Hãy nhập tên và danh mục tài liệu." });
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == classId), ct)) return NotFound();

        var updated = await context.ClassResources.Where(item => item.ClassroomId == classId && item.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.Title, input.Title.Trim())
                .SetProperty(item => item.Category, input.Category.Trim())
                .SetProperty(item => item.Description, input.Description == null ? "" : input.Description.Trim()), ct);
        await transaction.CommitAsync(ct);
        return updated == 0 ? NotFound() : NoContent();
    }

    [Authorize(Roles = Managers)]
    [HttpDelete("{classId:guid}/resources/{id:guid}")]
    public async Task<IActionResult> DeleteResource(Guid classId, Guid id, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (!await LockOpenClass(ManagedClasses.Where(item => item.Id == classId), ct)) return NotFound();

        var deleted = await context.ClassResources.Where(item => item.ClassroomId == classId && item.Id == id)
            .ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return deleted == 0 ? NotFound() : NoContent();
    }

    private IQueryable<Classroom> AccessibleResourceClasses() => User.IsInRole("Student") ? MyStudentClasses : ManagedClasses;

    private IQueryable<Classroom> OpenClassResourceScope(Guid id) =>
        ManagedClasses.Where(item => item.Id == id && item.ArchivedAt == null);

    private static bool ValidResource(ResourceDetails input) =>
        !string.IsNullOrWhiteSpace(input.Title) && !string.IsNullOrWhiteSpace(input.Category) &&
        !input.Title.Contains('\0') && !input.Category.Contains('\0') && input.Description?.Contains('\0') != true;

    private static string? ResourceContentType(string name, byte[] bytes)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension == ".pdf")
            return bytes.AsSpan().StartsWith("%PDF-"u8) ? "application/pdf" : null;

        var package = extension switch
        {
            ".docx" => ("word/document.xml", "application/vnd.openxmlformats-officedocument.wordprocessingml.document"),
            ".pptx" => ("ppt/presentation.xml", "application/vnd.openxmlformats-officedocument.presentationml.presentation"),
            _ => (null, null)
        };
        if (package.Item1 is null) return null;
        try
        {
            using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
            return zip.GetEntry("[Content_Types].xml") is not null &&
                zip.GetEntry(package.Item1) is not null &&
                !zip.Entries.Any(entry => entry.Name.Equals("vbaProject.bin", StringComparison.OrdinalIgnoreCase))
                ? package.Item2 : null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
