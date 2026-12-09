using System;
using System.Collections.Generic;

namespace Startup_IELTS.Models;

public partial class ListeningTest
{
    public long Id { get; set; }

    public string? Title { get; set; }

    public string? Thumbnail { get; set; }

    public string? BookCode { get; set; }

    public int? Status { get; set; }

    public string? Source { get; set; }

    public virtual ICollection<ListeningQuiz> ListeningQuizzes { get; set; } = new List<ListeningQuiz>();
}
