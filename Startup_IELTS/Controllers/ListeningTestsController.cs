using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Startup_IELTS.Models;
using System.Reflection.Metadata.Ecma335;

namespace Startup_IELTS.Controllers
{
    [ApiController]
    [AllowAnonymous]
    [Route("api/listeningtests")]
    public class ListeningTestsController : Controller
    {
        private readonly StartupIeltsContext _db;
        private readonly IHttpClientFactory _httpClientFactory;
        public ListeningTestsController(StartupIeltsContext db, IHttpClientFactory httpClientFactory)
        {
            _db = db;
            _httpClientFactory = httpClientFactory;
        }
        [HttpGet("getlisteningtests")]
        public IActionResult getlisteningtests()
        {
            var listening_tests = _db.ListeningTests.ToList();

            return Ok(listening_tests);
        }

        [HttpGet("getListeningParts")]
        public IActionResult getListeningParts()
        {
            var listening_parts = _db.ListeningQuizzes
                .OrderBy(part => part.TestId).ThenBy(part => part.Sort).ThenBy(part => part.Id)
                .Select(part => new
                {
                    part.Id,
                    part.Title,

                    part.TestId,
                    TestTitle = part.Test.Title,
                    Section = part.Passage ?? part.Sort,
                    Source = part.Test.Source ?? part.Test.BookCode,
                    Duration = part.Time,
                    part.QuestionCount,
                    QuestionTypes = _db.ListeningQuestionSets
                        .Where(set => set.QuizId == part.Id && set.QuestionType != null && set.QuestionType != "")
                        .Select(set => set.QuestionType)
                        .Distinct()
                        .OrderBy(type => type)
                        .ToList()
                })
                .ToList();

            return Ok(listening_parts);
        }
        [HttpGet("getListeningPartsbyId")]
        public IActionResult getListeningPartById(long id)
        {
            var part = _db.ListeningQuizzes
                .Where(quiz => quiz.Id == id)
                .Select(quiz => new { quiz.Id, quiz.Title, quiz.AudioSrc, quiz.Time, quiz.Passage })
                .FirstOrDefault();

            if (part == null)
                return NotFound();

            var questionSets = _db.ListeningQuestionSets
                .Where(set => set.QuizId == id)
                .OrderBy(set => set.SortOrder).ThenBy(set => set.Id)
                .Select(set => new
                {
                    set.Id,
                    set.Title,
                    set.Description,
                    set.Content,
                    set.QuestionType,
                    set.MaxSelections,
                    Questions = set.ListeningQuestions
                        .OrderBy(question => question.SortOrder).ThenBy(question => question.Id)
                        .Select(question => new
                        {
                            question.Id,
                            question.Title,
                            question.Text,
                            question.QuestionType,
                            Options = question.ListeningQuestionOptions
                                .OrderBy(option => option.SortOrder).ThenBy(option => option.Id)
                                .Select(option => new { option.Id, option.Option, option.Text })
                                .ToList()
                        }).ToList()
                }).ToList();

            return Ok(new { part, questionSets });
        }


        [HttpGet("{id:long}/review")]
        public IActionResult GetListeningReview(long id)
        {
            var part = _db.ListeningQuizzes
                .Where(quiz => quiz.Id == id)
                .Select(quiz => new { quiz.Id, quiz.Title, quiz.AudioSrc })
                .FirstOrDefault();

            if (part == null)
                return NotFound();

            var questionSets = _db.ListeningQuestionSets
                .Where(set => set.QuizId == id)
                .OrderBy(set => set.SortOrder).ThenBy(set => set.Id)
                .Select(set => new
                {
                    set.Id,
                    set.Description,
                    set.Content,
                    set.QuestionType,
                    set.Title,
                    Questions = set.ListeningQuestions
                        .OrderBy(question => question.SortOrder).ThenBy(question => question.Id)
                        .Select(question => new
                        {
                            question.Id,
                            question.Title,
                            question.Text,
                            question.LocateInfo,
                            question.ListenFrom,
                            question.CorrectAnswer,
                            question.CorrectAnswers,
                            Options = question.ListeningQuestionOptions
                                .OrderBy(option => option.SortOrder).ThenBy(option => option.Id)
                                .Select(option => new { option.Id, option.Option, option.Text, option.IsCorrect })
                                .ToList()
                        }).ToList()
                }).ToList();

            var transcript = _db.ListeningVocabSegments
                .Where(segment => segment.VocabGroup.QuizId == id &&
                    segment.Value != null && segment.Value != "")
                .OrderBy(segment => segment.VocabGroup.SortOrder)
                .ThenBy(segment => segment.VocabGroupId)
                .ThenBy(segment => segment.SortOrder).ThenBy(segment => segment.Id)
                .Select(segment => new
                {
                    segment.Id, segment.Value, segment.Speaker, segment.TimeFrom, segment.TimeTo,
                    Paragraph = segment.VocabGroup.SortOrder + 1,
                    Sentence = segment.SortOrder + 1
                })
                .ToList();

            return Ok(new { part, questionSets, transcript });
        }
    }
}
