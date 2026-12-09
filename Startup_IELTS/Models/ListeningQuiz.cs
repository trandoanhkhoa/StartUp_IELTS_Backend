using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class ListeningQuiz
{
    public long Id { get; set; }

    public long TestId { get; set; }

    public string QuizType { get; set; } = null!;

    public int? Type { get; set; }

    public int? MockTestType { get; set; }

    public int? Time { get; set; }

    public int? QuestionCount { get; set; }

    public int? Sort { get; set; }

    public int? Passage { get; set; }

    public string? Title { get; set; }

    public string? Thumbnail { get; set; }

    public string? AudioSrc { get; set; }

    public virtual ICollection<ListeningQuestionSet> ListeningQuestionSets { get; set; } = new List<ListeningQuestionSet>();

    public virtual ICollection<ListeningVocabGroup> ListeningVocabGroups { get; set; } = new List<ListeningVocabGroup>();

    public virtual ListeningTest Test { get; set; } = null!;
}
