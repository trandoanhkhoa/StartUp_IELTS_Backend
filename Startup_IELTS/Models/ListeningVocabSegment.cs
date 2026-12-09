using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class ListeningVocabSegment
{
    public long Id { get; set; }

    public long VocabGroupId { get; set; }

    public string? Value { get; set; }

    public string? Skill { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int? LearningStatus { get; set; }

    public string? Speaker { get; set; }

    public decimal? TimeFrom { get; set; }

    public decimal? TimeTo { get; set; }

    public int? SortOrder { get; set; }

    public virtual ListeningVocabGroup VocabGroup { get; set; } = null!;
}
