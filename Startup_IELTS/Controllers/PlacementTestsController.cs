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
        Dictionary<string, string> Essays,
        [Required, RegularExpression(@"[+]?[0-9]{8,15}")] string Phone,
        [Required, EmailAddress, MaxLength(254)] string Email,
        [Required] Dictionary<string, int> Answers);
    public sealed record Result(Guid Id, string Name, DateTime SubmittedAt, string Report);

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
    [HttpPost("complete")]
    [RequestSizeLimit(131072)]
    public async Task<IActionResult> Submit(Submission input, CancellationToken ct)
    {
        if (input.Id == Guid.Empty || string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 120 ||
            input.Scores.Length is < 1 or > 10 || input.Scores.Any(s => s == null ||
                string.IsNullOrWhiteSpace(s.Title) || s.Title.Length > 100 ||
                s.Total is < 1 or > 500 || s.Correct < 0 || s.Correct > s.Total) ||
            input.Suggestion.Length > 200 || input.Essays.Count > 2 ||
            input.Answers.Any(a => a.Value is < 0 or > 10))
            return BadRequest();

        await EnsureTable(ct);
        var report = JsonSerializer.Serialize(new { input.Scores, input.Suggestion, input.Essays, input.Phone, input.Email, input.Answers },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var written = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO placement_submissions (id, name, report)
            VALUES ({input.Id}, {input.Name.Trim()}, {report})
            ON CONFLICT (id) DO UPDATE SET report = EXCLUDED.report
            WHERE placement_submissions.name = EXCLUDED.name
              AND placement_submissions.report::jsonb = EXCLUDED.report::jsonb
            """, ct);
        return written == 1 ? Ok(new { input.Id }) : Conflict();
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpGet("{id:guid}")]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> Detail(Guid id, CancellationToken ct)
    {
        await EnsureTable(ct);
        var result = await db.Database.SqlQuery<Result>($"""
            SELECT id AS "Id", name AS "Name", submitted_at AS "SubmittedAt", report AS "Report"
            FROM placement_submissions WHERE id = {id}
            """).SingleOrDefaultAsync(ct);
        return result is null ? NotFound() : Ok(result);
    }

    [Authorize(Roles = "Teacher,Admin")]
    [HttpGet]
    [ResponseCache(NoStore = true)]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery, Range(1, 1000000)] int page = 1,
        CancellationToken ct = default)
    {
        await EnsureTable(ct);
        const int pageSize = 10;
        var normalized = (search ?? "").Normalize(System.Text.NormalizationForm.FormD)
            .Replace('Đ', 'D').Replace('đ', 'd').ToLowerInvariant();
        var terms = System.Text.RegularExpressions.Regex.Replace(normalized, @"\p{Mn}", "")
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        return Ok(await db.Database.SqlQuery<Result>($"""
            SELECT id AS "Id", name AS "Name", submitted_at AS "SubmittedAt",
                   (report::jsonb - 'answers')::text AS "Report"
            FROM placement_submissions
            WHERE NOT EXISTS (
                SELECT 1 FROM unnest({terms}::text[]) AS word(term)
                WHERE strpos(lower(translate(regexp_replace(normalize(name, NFD),
                    U&'[\0300-\036f]', '', 'g'), 'Đđ', 'Dd')), word.term) = 0
            )
            ORDER BY submitted_at DESC, id
            LIMIT {pageSize + 1} OFFSET {(page - 1) * pageSize}
            """).ToListAsync(ct));
    }
}

