using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class Listening
{
    public int ListeningId { get; set; }

    public string LessonName { get; set; } = null!;

    public string? AudioSrc { get; set; }

    public string? LanguageCode { get; set; }

    public string? Description { get; set; }

    public int? CompleteProgress { get; set; }

    public DateTime? CreatedAt { get; set; }

    public int? TotalQuestion { get; set; }

    public string? BookName { get; set; }

    public virtual ICollection<DetailLesson> DetailLessons { get; set; } = new List<DetailLesson>();
}
