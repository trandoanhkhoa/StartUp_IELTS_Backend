using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class DetailLesson
{
    public int DetailLessonId { get; set; }

    public int ListeningId { get; set; }

    public int Position { get; set; }

    public string? Content { get; set; }

    public string? DefaultInput { get; set; }

    public string? Solution { get; set; }

    public decimal? TimeStart { get; set; }

    public decimal? TimeEnd { get; set; }

    public string? Hint { get; set; }

    public string? Explanation { get; set; }

    public string? RawData { get; set; }

    public virtual Listening Listening { get; set; } = null!;
}
