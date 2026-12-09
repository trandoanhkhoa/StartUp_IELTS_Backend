using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using System.ComponentModel.DataAnnotations;

namespace Startup_IELTS.Models;

[Table("writing_practice_attempts")]
public sealed class WritingPracticeAttempt
{
    [Column("id")] public Guid Id { get; set; }
    [Column("user_id")] public Guid UserId { get; set; }
    [Column("writing_id")] public int? WritingId { get; set; }
    [Column("task_type")] public string TaskType { get; set; } = null!;
    [Column("title")] public string Title { get; set; } = null!;
    [Column("prompt")] public string Prompt { get; set; } = null!;
    [Column("image_url")] public string? ImageUrl { get; set; }
    [Column("essay")] public string Essay { get; set; } = null!;
    [Column("word_count")] public int WordCount { get; set; }
    [Column("status")] public string Status { get; set; } = null!;
    [Column("result", TypeName = "jsonb")] public JsonElement? Result { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; }
    [Column("updated_at")] public DateTime UpdatedAt { get; set; }
}

[Table("writing_prompt_sources")]
public sealed class WritingPromptSource
{
    [Key, Column("writing_id")] public int WritingId { get; set; }
    [Column("visual_notes")] public string? VisualNotes { get; set; }
}
