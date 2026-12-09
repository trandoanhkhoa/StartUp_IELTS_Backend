using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

namespace Startup_IELTS.Models;

[Table("reading_tests")]
public sealed class ReadingTest
{
    [Column("id")] public long Id { get; set; }
    [Column("title")] public string Title { get; set; } = null!;
    [Column("source")] public string Source { get; set; } = null!;
    [Column("book")] public string Book { get; set; } = null!;
    [Column("minutes")] public int Minutes { get; set; }
    public ICollection<ReadingPart> Parts { get; } = new List<ReadingPart>();
}

[Table("reading_parts")]
public sealed class ReadingPart
{
    [Column("id")] public long Id { get; set; }
    [Column("test_id")] public long TestId { get; set; }
    [Column("section")] public int Section { get; set; }
    [Column("title")] public string Title { get; set; } = null!;
    [Column("minutes")] public int Minutes { get; set; }
    [Column("question_count")] public int QuestionCount { get; set; }
    [Column("content")] public string Content { get; set; } = null!;
    public ReadingTest Test { get; set; } = null!;
    public ICollection<ReadingQuestionSet> QuestionSets { get; } = new List<ReadingQuestionSet>();
}

[Table("reading_question_sets")]
public sealed class ReadingQuestionSet
{
    [Column("id")] public long Id { get; set; }
    [Column("part_id")] public long PartId { get; set; }
    [Column("sort_order")] public int SortOrder { get; set; }
    [Column("title")] public string? Title { get; set; }
    [Column("question_type")] public string? Type { get; set; }
    [Column("description")] public string? Description { get; set; }
    [Column("content")] public string? Content { get; set; }
    [Column("explanation")] public string? Explanation { get; set; }
    [Column("max_selections")] public int? MaxSelections { get; set; }
    [Column("options", TypeName = "jsonb")] public JsonElement Options { get; set; }
    public ReadingPart Part { get; set; } = null!;
    public ICollection<ReadingQuestion> Questions { get; } = new List<ReadingQuestion>();
}

[Table("reading_questions")]
public sealed class ReadingQuestion
{
    [Column("id")] public long Id { get; set; }
    [Column("question_set_id")] public long QuestionSetId { get; set; }
    [Column("sort_order")] public int SortOrder { get; set; }
    [Column("number")] public int? Number { get; set; }
    [Column("title")] public string? Title { get; set; }
    [Column("text")] public string? Text { get; set; }
    [Column("question_type")] public string? Type { get; set; }
    [Column("correct_answer")] public string? CorrectAnswer { get; set; }
    [Column("correct_answers", TypeName = "jsonb")] public JsonElement CorrectAnswers { get; set; }
    [Column("locate_info", TypeName = "jsonb")] public JsonElement? LocateInfo { get; set; }
    [Column("explanation")] public string? Explanation { get; set; }
    [Column("options", TypeName = "jsonb")] public JsonElement Options { get; set; }
    public ReadingQuestionSet QuestionSet { get; set; } = null!;
}
