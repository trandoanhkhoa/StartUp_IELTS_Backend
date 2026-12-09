using Microsoft.EntityFrameworkCore;
using Startup_IELTS.Models;

namespace Startup_IELTS.Controllers;

internal static class PracticeExercises
{
    internal static bool Valid(string? kind, long id, int section) => id > 0 &&
        (kind switch
        {
            "reading" => section is >= 0 and <= 3,
            "listening" or "listening-full" or "dictation" => section == 0,
            _ => false
        });

    internal static Task<string?> Title(StartupIeltsContext db, string kind, long id, int section, CancellationToken ct)
    {
        IQueryable<string?> titles = kind switch
        {
            "reading" when section > 0 => db.ReadingParts.Where(item => item.TestId == id && item.Section == section).Select(item => item.Title),
            "reading" => db.ReadingTests.Where(item => item.Id == id).Select(item => item.Title),
            "listening" => db.ListeningQuizzes.Where(item => item.Id == id).Select(item => item.Title),
            "listening-full" => db.ListeningTests.Where(item => item.Id == id).Select(item => item.Title),
            "dictation" => db.Listenings.Where(item => item.ListeningId == id).Select(item => item.LessonName),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return titles.SingleOrDefaultAsync(ct);
    }

}
