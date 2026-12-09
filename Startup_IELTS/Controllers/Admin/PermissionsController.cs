using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers.Admin;

internal static class Permissions
{
    internal static readonly string[] Teacher =
    [
        "classes.view", "classes.create", "classes.edit", "classes.delete",
        "students.view", "students.edit", "writing.view", "writing.grade", "writing.feedback"
    ];

    internal static readonly string[] Student = ["classes.view", "writing.view", "writing.grade"];

    internal static string[] Keys(string? role) => role switch
    {
        "Teacher" => Teacher,
        "Student" => Student,
        _ => []
    };

    internal static async Task<Dictionary<string, bool?>> Read(
        StartupIeltsContext db, string subject, CancellationToken ct)
    {
        var json = await db.Database.SqlQuery<string>(
            $"SELECT permissions::text AS \"Value\" FROM access_permissions WHERE subject = {subject}")
            .SingleOrDefaultAsync(ct);
        return json is null ? new() : JsonSerializer.Deserialize<Dictionary<string, bool?>>(json)!;
    }

    internal static Task<int> Save(
        StartupIeltsContext db, string subject, Dictionary<string, bool?> values, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(values);
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO access_permissions (subject, permissions) VALUES ({subject}, CAST({json} AS jsonb))
            ON CONFLICT (subject) DO UPDATE SET permissions = EXCLUDED.permissions
            """, ct);
    }
}

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
internal sealed class AccessPermissionAttribute(string permission) : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.IsInRole("Admin")) return;
        var role = user.IsInRole("Teacher") ? "Teacher" : user.IsInRole("Student") ? "Student" : null;
        if (!Permissions.Keys(role).Contains(permission) ||
            !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            context.Result = new ForbidResult();
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<StartupIeltsContext>();
        var ct = context.HttpContext.RequestAborted;
        var overrides = await Permissions.Read(db, id.ToString(), ct);
        var allowed = overrides.GetValueOrDefault(permission) ??
            (await Permissions.Read(db, role!, ct)).GetValueOrDefault(permission) ?? true;
        if (!allowed) context.Result = new ForbidResult();
    }
}

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/permissions")]
public sealed class PermissionsController(StartupIeltsContext db) : ControllerBase
{
    [HttpGet("roles")]
    public async Task<IActionResult> Roles(CancellationToken ct)
    {
        var roles = new Dictionary<string, Dictionary<string, bool?>>();
        foreach (var role in new[] { "Teacher", "Student" })
        {
            var saved = await Permissions.Read(db, role, ct);
            roles[role] = Permissions.Keys(role).ToDictionary(key => key, key => saved.GetValueOrDefault(key) ?? (bool?)true);
        }
        return Ok(roles);
    }

    [HttpPut("roles/{role}")]
    public async Task<IActionResult> SaveRole(string role, Dictionary<string, bool?> values, CancellationToken ct)
    {
        var keys = Permissions.Keys(role);
        if (keys.Length == 0) return NotFound();
        if (values.Count != keys.Length || keys.Any(key => values.GetValueOrDefault(key) is null))
            return BadRequest();
        await Permissions.Save(db, role, values, ct);
        return NoContent();
    }

    private Task<string?> UserRole(Guid id, CancellationToken ct) =>
        db.Users.Where(user => user.Id == id && (user.Role!.Name == "Teacher" || user.Role.Name == "Student"))
            .Select(user => (string?)user.Role!.Name).SingleOrDefaultAsync(ct);

    [HttpGet("users/{id:guid}")]
    public async Task<IActionResult> UserPermissions(Guid id, CancellationToken ct)
    {
        if (await UserRole(id, ct) is null) return NotFound();
        return Ok(await Permissions.Read(db, id.ToString(), ct));
    }

    [HttpPut("users/{id:guid}")]
    public async Task<IActionResult> SaveUser(Guid id, Dictionary<string, bool?> values, CancellationToken ct)
    {
        var role = await UserRole(id, ct);
        if (role is null) return NotFound();
        if (values.Keys.Any(key => !Permissions.Keys(role).Contains(key))) return BadRequest();
        var overrides = values.Where(item => item.Value.HasValue).ToDictionary(item => item.Key, item => item.Value);
        await Permissions.Save(db, id.ToString(), overrides, ct);
        return NoContent();
    }
}
