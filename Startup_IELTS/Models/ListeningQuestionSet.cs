using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class ListeningQuestionSet
{
    public long Id { get; set; }

    public long QuizId { get; set; }

    public string? Title { get; set; }

    public string? Description { get; set; }

    public string? QuestionType { get; set; }

    public int? QuestionCount { get; set; }

    public int? MaxSelections { get; set; }

    public int? SortOrder { get; set; }

    public string? Content { get; set; }

    public string? Explain { get; set; }

    public virtual ICollection<ListeningQuestion> ListeningQuestions { get; set; } = new List<ListeningQuestion>();

    public virtual ListeningQuiz Quiz { get; set; } = null!;
}
