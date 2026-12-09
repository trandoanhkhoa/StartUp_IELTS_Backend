using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class ListeningQuestionOption
{
    public long Id { get; set; }

    public long QuestionId { get; set; }

    public string? Option { get; set; }

    public string? Text { get; set; }

    public bool? IsCorrect { get; set; }

    public int? SortOrder { get; set; }

    public virtual ListeningQuestion Question { get; set; } = null!;
}
