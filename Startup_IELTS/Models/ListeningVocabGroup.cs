using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class ListeningVocabGroup
{
    public long Id { get; set; }

    public long QuizId { get; set; }

    public string? Value { get; set; }

    public string? Skill { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int? LearningStatus { get; set; }

    public int? SortOrder { get; set; }

    public virtual ICollection<ListeningVocabSegment> ListeningVocabSegments { get; set; } = new List<ListeningVocabSegment>();

    public virtual ListeningQuiz Quiz { get; set; } = null!;
}
