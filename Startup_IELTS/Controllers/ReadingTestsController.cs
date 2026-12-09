using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/reading/tests")]
public class ReadingTestsController(StartupIeltsContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Ok(await db.ReadingTests.AsNoTracking()
            .OrderBy(test => test.Source).ThenByDescending(test => test.Book).ThenBy(test => test.Id)
            .Select(test => new
            {
                test.Id, test.Title, test.Source, test.Book, test.Minutes,
                parts = test.Parts.OrderBy(part => part.Section)
                    .Select(part => new { part.Id, part.Section, part.Title, part.Minutes, part.QuestionCount }).ToList()
            }).ToListAsync(cancellationToken));

    [HttpGet("{id:long}")]
    public Task<IActionResult> Get(long id, CancellationToken cancellationToken) =>
        GetTest(id, false, cancellationToken);

    [HttpGet("{id:long}/review")]
    public Task<IActionResult> Review(long id, CancellationToken cancellationToken) =>
        GetTest(id, true, cancellationToken);

    private async Task<IActionResult> GetTest(long id, bool review, CancellationToken cancellationToken)
    {
        var test = await db.ReadingTests.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new
            {
                item.Id, item.Title, item.Source, item.Book, item.Minutes,
                Parts = item.Parts.OrderBy(part => part.Section).Select(part => new
                {
                    part.Id, part.Section, part.Title, part.Minutes, part.QuestionCount, part.Content,
                    Sets = part.QuestionSets.OrderBy(set => set.SortOrder).Select(set => new
                    {
                        set.Id, set.Title, set.Type, set.Description, set.Content, set.MaxSelections, set.Options,
                        Explanation = review ? set.Explanation : null,
                        Questions = set.Questions.OrderBy(question => question.SortOrder).Select(question => new
                        {
                            question.Id, question.Number, question.Title, question.Text, question.Type, question.Options,
                            CorrectAnswer = review ? question.CorrectAnswer : null,
                            question.CorrectAnswers,
                            question.LocateInfo,
                            Explanation = review ? question.Explanation : null
                        }).ToList()
                    }).ToList()
                }).ToList()
            }).SingleOrDefaultAsync(cancellationToken);

        if (test is null) return NotFound();

        return Ok(new
        {
            test.Id, test.Title, test.Source, test.Book, test.Minutes,
            parts = test.Parts.Select(part => new
            {
                part.Id, part.Section, part.Title, part.Minutes, part.QuestionCount, part.Content,
                questionSets = part.Sets.Select(set =>
                {
                    var fields = new Dictionary<string, object?>
                    {
                        ["id"] = set.Id, ["title"] = set.Title, ["type"] = set.Type,
                        ["description"] = set.Description, ["content"] = set.Content,
                        ["maxSelections"] = set.MaxSelections,
                        ["options"] = PublicOptions(set.Options, review),
                        ["questions"] = set.Questions.Select(question =>
                        {
                            var response = new Dictionary<string, object?>
                            {
                                ["id"] = question.Id, ["number"] = question.Number, ["title"] = question.Title,
                                ["text"] = question.Text, ["type"] = question.Type,
                                ["options"] = PublicOptions(question.Options, review)
                            };
                            if (review)
                            {
                                response["correctAnswer"] = question.CorrectAnswer;
                                response["correctAnswers"] = question.CorrectAnswers;
                                response["locateInfo"] = question.LocateInfo;
                                response["explanation"] = question.Explanation;
                            }
                            return response;
                        })
                    };
                    if (review) fields["explanation"] = set.Explanation;
                    return fields;
                })
            })
        });
    }

    private static IEnumerable<JsonElement> PublicOptions(JsonElement options, bool review) =>
        options.EnumerateArray().Select(option => !review && option.ValueKind == JsonValueKind.Object
            ? JsonSerializer.SerializeToElement(option.EnumerateObject()
                .Where(field => !field.NameEquals("correct")).ToDictionary(field => field.Name, field => field.Value))
            : option);
}
