using Microsoft.EntityFrameworkCore;

namespace Startup_IELTS.Models;

public partial class StartupIeltsContext
{
    public DbSet<Classroom> Classrooms => Set<Classroom>();
    public DbSet<ClassroomMember> ClassroomMembers => Set<ClassroomMember>();
    public DbSet<PracticeAttempt> PracticeAttempts => Set<PracticeAttempt>();
    public DbSet<StudentVocabulary> StudentVocabulary => Set<StudentVocabulary>();
    public DbSet<WritingPracticeAttempt> WritingPracticeAttempts => Set<WritingPracticeAttempt>();
    public DbSet<WritingPromptSource> WritingPromptSources => Set<WritingPromptSource>();
    public DbSet<ReadingTest> ReadingTests => Set<ReadingTest>();
    public DbSet<ReadingPart> ReadingParts => Set<ReadingPart>();

    public DbSet<ClassAssignment> ClassAssignments => Set<ClassAssignment>();
    public DbSet<AssignmentRecipient> AssignmentRecipients => Set<AssignmentRecipient>();
    public DbSet<ClassResource> ClassResources => Set<ClassResource>();

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Classroom>().HasIndex(item => item.JoinCode).IsUnique();
        modelBuilder.Entity<StudentVocabulary>().HasIndex(item => new { item.UserId, item.NormalizedTerm }).IsUnique();
        modelBuilder.Entity<AssignmentRecipient>().HasOne(item => item.Attempt).WithOne(item => item.AssignmentRecipient)
            .HasForeignKey<PracticeAttempt>(item => item.AssignmentRecipientId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<AssignmentRecipient>().HasIndex(item => new { item.AssignmentId, item.StudentId }).IsUnique();
        modelBuilder.Entity<PracticeAttempt>().Property(item => item.Id).ValueGeneratedNever();
        modelBuilder.Entity<WritingPracticeAttempt>().Property(item => item.Id).ValueGeneratedNever();
    }
}
