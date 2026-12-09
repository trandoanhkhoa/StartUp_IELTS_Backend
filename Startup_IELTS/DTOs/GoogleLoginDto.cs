using System.ComponentModel.DataAnnotations;

namespace Startup_IELTS.DTOs;

public sealed record GoogleLoginDto(
    [Required, MaxLength(8192)] string IdToken,
    [MaxLength(256)] string? Password);
