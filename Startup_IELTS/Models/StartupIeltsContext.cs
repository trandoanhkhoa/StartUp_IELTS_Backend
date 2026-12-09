using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace Startup_IELTS.Models;

public partial class StartupIeltsContext : DbContext
{
    public StartupIeltsContext()
    {
    }

    public StartupIeltsContext(DbContextOptions<StartupIeltsContext> options)
        : base(options)
    {
    }

    public virtual DbSet<DetailLesson> DetailLessons { get; set; }

    public virtual DbSet<Listening> Listenings { get; set; }

    public virtual DbSet<ListeningQuestion> ListeningQuestions { get; set; }

    public virtual DbSet<ListeningQuestionOption> ListeningQuestionOptions { get; set; }

    public virtual DbSet<ListeningQuestionSet> ListeningQuestionSets { get; set; }

    public virtual DbSet<ListeningQuiz> ListeningQuizzes { get; set; }

    public virtual DbSet<ListeningTest> ListeningTests { get; set; }

    public virtual DbSet<ListeningVocabGroup> ListeningVocabGroups { get; set; }

    public virtual DbSet<ListeningVocabSegment> ListeningVocabSegments { get; set; }

    public virtual DbSet<Role> Roles { get; set; }

    public virtual DbSet<User> Users { get; set; }

    public virtual DbSet<Writing> Writings { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DetailLesson>(entity =>
        {
            entity.HasKey(e => e.DetailLessonId).HasName("detail_lesson_pkey");

            entity.ToTable("detail_lesson");

            entity.HasIndex(e => e.ListeningId, "idx_detail_listening_id");

            entity.HasIndex(e => new { e.ListeningId, e.Position }, "uq_listening_position").IsUnique();

            entity.Property(e => e.DetailLessonId).HasColumnName("detail_lesson_id");
            entity.Property(e => e.Content).HasColumnName("content");
            entity.Property(e => e.DefaultInput).HasColumnName("default_input");
            entity.Property(e => e.Explanation).HasColumnName("explanation");
            entity.Property(e => e.Hint)
                .HasColumnType("jsonb")
                .HasColumnName("hint");
            entity.Property(e => e.ListeningId).HasColumnName("listening_id");
            entity.Property(e => e.Position).HasColumnName("position");
            entity.Property(e => e.RawData)
                .HasColumnType("jsonb")
                .HasColumnName("raw_data");
            entity.Property(e => e.Solution).HasColumnName("solution");
            entity.Property(e => e.TimeEnd)
                .HasPrecision(10, 2)
                .HasColumnName("time_end");
            entity.Property(e => e.TimeStart)
                .HasPrecision(10, 2)
                .HasColumnName("time_start");

            entity.HasOne(d => d.Listening).WithMany(p => p.DetailLessons)
                .HasForeignKey(d => d.ListeningId)
                .HasConstraintName("fk_detail_listening");
        });

        modelBuilder.Entity<Listening>(entity =>
        {
            entity.HasKey(e => e.ListeningId).HasName("listening_pkey");

            entity.ToTable("listening");

            entity.Property(e => e.ListeningId).HasColumnName("listening_id");
            entity.Property(e => e.AudioSrc).HasColumnName("audio_src");
            entity.Property(e => e.BookName)
                .HasMaxLength(255)
                .HasColumnName("book_name");
            entity.Property(e => e.CompleteProgress).HasColumnName("complete_progress");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.LanguageCode)
                .HasMaxLength(20)
                .HasColumnName("language_code");
            entity.Property(e => e.LessonName)
                .HasMaxLength(255)
                .HasColumnName("lesson_name");
            entity.Property(e => e.TotalQuestion).HasColumnName("total_question");
        });

        modelBuilder.Entity<ListeningQuestion>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("listening_questions_pkey");

            entity.ToTable("listening_questions");

            entity.HasIndex(e => e.QuestionSetId, "idx_questions_question_set_id");

            entity.HasIndex(e => e.QuestionType, "idx_questions_type");

            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.CorrectAnswer).HasColumnName("correct_answer");
            entity.Property(e => e.CorrectAnswers)
                .HasColumnType("jsonb")
                .HasColumnName("correct_answers");
            entity.Property(e => e.ListenFrom)
                .HasPrecision(12, 3)
                .HasColumnName("listen_from");
            entity.Property(e => e.LocateInfo)
                .HasColumnType("jsonb")
                .HasColumnName("locate_info");
            entity.Property(e => e.QuestionSetId).HasColumnName("question_set_id");
            entity.Property(e => e.QuestionType).HasColumnName("question_type");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.Text).HasColumnName("text");
            entity.Property(e => e.Title).HasColumnName("title");

            entity.HasOne(d => d.QuestionSet).WithMany(p => p.ListeningQuestions)
                .HasForeignKey(d => d.QuestionSetId)
                .HasConstraintName("listening_questions_question_set_id_fkey");
        });

        modelBuilder.Entity<ListeningQuestionOption>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("listening_question_options_pkey");

            entity.ToTable("listening_question_options");

            entity.HasIndex(e => e.QuestionId, "idx_question_options_question_id");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.IsCorrect)
                .HasDefaultValue(false)
                .HasColumnName("is_correct");
            entity.Property(e => e.Option).HasColumnName("option");
            entity.Property(e => e.QuestionId).HasColumnName("question_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.Text).HasColumnName("text");

            entity.HasOne(d => d.Question).WithMany(p => p.ListeningQuestionOptions)
                .HasForeignKey(d => d.QuestionId)
                .HasConstraintName("listening_question_options_question_id_fkey");
        });

        modelBuilder.Entity<ListeningQuestionSet>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("listening_question_sets_pkey");

            entity.ToTable("listening_question_sets");

            entity.HasIndex(e => e.QuizId, "idx_question_sets_quiz_id");

            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.Content).HasColumnName("content");
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Explain).HasColumnName("explain");
            entity.Property(e => e.MaxSelections).HasColumnName("max_selections");
            entity.Property(e => e.QuestionCount).HasColumnName("question_count");
            entity.Property(e => e.QuestionType).HasColumnName("question_type");
            entity.Property(e => e.QuizId).HasColumnName("quiz_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.Title).HasColumnName("title");

            entity.HasOne(d => d.Quiz).WithMany(p => p.ListeningQuestionSets)
                .HasForeignKey(d => d.QuizId)
                .HasConstraintName("listening_question_sets_quiz_id_fkey");
        });

        modelBuilder.Entity<ListeningQuiz>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("listening_quizzes_pkey");

            entity.ToTable("listening_quizzes");

            entity.HasIndex(e => e.TestId, "idx_listening_quizzes_test_id");

            entity.HasIndex(e => new { e.TestId, e.QuizType }, "uq_listening_quiz_type").IsUnique();

            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.AudioSrc).HasColumnName("audio_src");
            entity.Property(e => e.MockTestType).HasColumnName("mock_test_type");
            entity.Property(e => e.Passage).HasColumnName("passage");
            entity.Property(e => e.QuestionCount).HasColumnName("question_count");
            entity.Property(e => e.QuizType)
                .HasMaxLength(10)
                .HasColumnName("quiz_type");
            entity.Property(e => e.Sort).HasColumnName("sort");
            entity.Property(e => e.TestId).HasColumnName("test_id");
            entity.Property(e => e.Thumbnail).HasColumnName("thumbnail");
            entity.Property(e => e.Time).HasColumnName("time");
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.Type).HasColumnName("type");

            entity.HasOne(d => d.Test).WithMany(p => p.ListeningQuizzes)
                .HasForeignKey(d => d.TestId)
                .HasConstraintName("fk_listening_quizzes_test");
        });

        modelBuilder.Entity<ListeningTest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("listening_tests_pkey");

            entity.ToTable("listening_tests");

            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.BookCode).HasColumnName("book_code");
            entity.Property(e => e.Source).HasColumnName("source");
            entity.Property(e => e.Status).HasColumnName("status");
            entity.Property(e => e.Thumbnail).HasColumnName("thumbnail");
            entity.Property(e => e.Title).HasColumnName("title");
        });

        modelBuilder.Entity<ListeningVocabGroup>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("listening_vocab_groups_pkey");

            entity.ToTable("listening_vocab_groups");

            entity.HasIndex(e => e.QuizId, "idx_vocab_groups_quiz_id");

            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.LearningStatus).HasColumnName("learning_status");
            entity.Property(e => e.QuizId).HasColumnName("quiz_id");
            entity.Property(e => e.Skill).HasColumnName("skill");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.Value).HasColumnName("value");

            entity.HasOne(d => d.Quiz).WithMany(p => p.ListeningVocabGroups)
                .HasForeignKey(d => d.QuizId)
                .HasConstraintName("listening_vocab_groups_quiz_id_fkey");
        });

        modelBuilder.Entity<ListeningVocabSegment>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("listening_vocab_segments_pkey");

            entity.ToTable("listening_vocab_segments");

            entity.HasIndex(e => e.VocabGroupId, "idx_vocab_segments_group_id");

            entity.Property(e => e.Id)
                .ValueGeneratedNever()
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");
            entity.Property(e => e.LearningStatus).HasColumnName("learning_status");
            entity.Property(e => e.Skill).HasColumnName("skill");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.Speaker).HasColumnName("speaker");
            entity.Property(e => e.TimeFrom)
                .HasPrecision(12, 3)
                .HasColumnName("time_from");
            entity.Property(e => e.TimeTo)
                .HasPrecision(12, 3)
                .HasColumnName("time_to");
            entity.Property(e => e.Value).HasColumnName("value");
            entity.Property(e => e.VocabGroupId).HasColumnName("vocab_group_id");

            entity.HasOne(d => d.VocabGroup).WithMany(p => p.ListeningVocabSegments)
                .HasForeignKey(d => d.VocabGroupId)
                .HasConstraintName("listening_vocab_segments_vocab_group_id_fkey");
        });

        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("roles_pkey");

            entity.ToTable("roles");

            entity.HasIndex(e => e.Name, "roles_name_key").IsUnique();

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name)
                .HasMaxLength(20)
                .HasColumnName("name");
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("users_pkey");

            entity.ToTable("users");

            entity.HasIndex(e => e.Email, "users_email_key").IsUnique();

            entity.Property(e => e.Id)
                .HasDefaultValueSql("gen_random_uuid()")
                .HasColumnName("id");
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("created_at");
            entity.Property(e => e.Email)
                .HasMaxLength(100)
                .HasColumnName("email");
            entity.Property(e => e.FullName)
                .HasMaxLength(100)
                .HasColumnName("full_name");
            entity.Property(e => e.IsActive)
                .HasDefaultValue(true)
                .HasColumnName("is_active");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.RoleId).HasColumnName("role_id");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("CURRENT_TIMESTAMP")
                .HasColumnType("timestamp without time zone")
                .HasColumnName("updated_at");

            entity.HasOne(d => d.Role).WithMany(p => p.Users)
                .HasForeignKey(d => d.RoleId)
                .HasConstraintName("users_role_id_fkey");
        });

        modelBuilder.Entity<Writing>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("writings_pkey");

            entity.ToTable("writings");

            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Category).HasColumnName("category");
            entity.Property(e => e.GradedAt)
                .HasColumnType("timestamp without time zone")
                .HasColumnName("graded_at");
            entity.Property(e => e.Hide)
                .HasDefaultValue(false)
                .HasColumnName("hide");
            entity.Property(e => e.ImageUrl).HasColumnName("image_url");
            entity.Property(e => e.Question).HasColumnName("question");
            entity.Property(e => e.Source).HasColumnName("source");
            entity.Property(e => e.SubmittedAt)
                .HasColumnType("timestamp without time zone")
                .HasColumnName("submitted_at");
            entity.Property(e => e.TaskType)
                .HasMaxLength(20)
                .HasColumnName("task_type");
            entity.Property(e => e.Title).HasColumnName("title");
            entity.Property(e => e.Type).HasColumnName("type");
        });

        modelBuilder.Entity<GoogleIdentity>().HasIndex(link => link.UserId).IsUnique();
        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
