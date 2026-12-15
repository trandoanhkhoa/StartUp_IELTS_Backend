using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

[ApiController]
[Route("api/placement-tests")]
public sealed class PlacementTestsController(StartupIeltsContext db) : ControllerBase
{
    public sealed record Score(string Title, int Correct, int Total, bool Available);
    public sealed record Submission(Guid Id, string Name, Score[] Scores, string Suggestion,
        Dictionary<string, string> Essays);
    public sealed record Result(string Name, DateTime SubmittedAt, string Report);

    private Task EnsureTable(CancellationToken ct) => db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS placement_submissions (
            id uuid PRIMARY KEY,
            name varchar(120) NOT NULL,
            submitted_at timestamptz NOT NULL DEFAULT now(),
            report text NOT NULL
        );
        CREATE INDEX IF NOT EXISTS placement_submissions_date ON placement_submissions(submitted_at DESC);
        """, ct);

    [AllowAnonymous]
    [HttpPost]
    [RequestSizeLimit(131072)]
    public async Task<IActionResult> Submit(Submission input, CancellationToken ct)
    {
        if (input.Id == Guid.Empty || string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 120 ||
            input.Scores.Length is < 1 or > 10 || input.Scores.Any(s => s == null ||
                string.IsNullOrWhiteSpace(s.Title) || s.Title.Length > 100 ||
                s.Total is < 1 or > 500 || s.Correct < 0 || s.Correct > s.Total) ||
            input.Suggestion.Length > 200 || input.Essays.Count > 2)
            return BadRequest();

        await EnsureTable(ct);
        var report = JsonSerializer.Serialize(new { input.Scores, input.Suggestion, input.Essays },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO placement_submissions (id, name, report)
            VALUES ({input.Id}, {input.Name.Trim()}, {report})
            ON CONFLICT (id) DO NOTHING
            """, ct);
        return NoContent();
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpGet]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery, Range(1, 1000000)] int page = 1,
        CancellationToken ct = default)
    {
        await EnsureTable(ct);
        var term = search?.Trim() ?? "";
        return Ok(await db.Database.SqlQuery<Result>($"""
            SELECT name AS "Name", submitted_at AS "SubmittedAt", report AS "Report"
            FROM placement_submissions
            WHERE strpos(lower(name), lower({term})) > 0
            ORDER BY submitted_at DESC, id
            LIMIT 21 OFFSET {(page - 1) * 20}
            """).ToListAsync(ct));
    }
}

