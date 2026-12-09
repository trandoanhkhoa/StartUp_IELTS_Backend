using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class ListeningQuestion
{
    public long Id { get; set; }

    public long QuestionSetId { get; set; }

    public string? QuestionType { get; set; }

    public string? Title { get; set; }

    public string? Status { get; set; }

    public decimal? ListenFrom { get; set; }

    public string? CorrectAnswer { get; set; }

    public string? CorrectAnswers { get; set; }

    public string? Text { get; set; }

    public string? LocateInfo { get; set; }

    public int? SortOrder { get; set; }

    public virtual ICollection<ListeningQuestionOption> ListeningQuestionOptions { get; set; } = new List<ListeningQuestionOption>();

    public virtual ListeningQuestionSet QuestionSet { get; set; } = null!;
}
