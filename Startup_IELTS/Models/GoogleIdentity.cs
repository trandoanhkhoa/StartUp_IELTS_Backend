using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Startup_IELTS.Models;

[Table("google_identities")]
public sealed class GoogleIdentity
{
    [Key, Column("subject"), MaxLength(255)]
    public string Subject { get; set; } = null!;

    [Column("user_id")]
    public Guid UserId { get; set; }

    public User User { get; set; } = null!;
}
