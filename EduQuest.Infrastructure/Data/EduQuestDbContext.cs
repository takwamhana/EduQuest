using EduQuest.Domain.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data;

public class EduQuestDbContext : IdentityDbContext<ApplicationUser>
{
    public EduQuestDbContext(
        DbContextOptions<EduQuestDbContext> options)
        : base(options)
    {
    }

    // Database tables

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Level> Levels => Set<Level>();

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<AnswerOption> AnswerOptions => Set<AnswerOption>();

    public DbSet<GameSession> GameSessions => Set<GameSession>();

    public DbSet<SessionAnswer> SessionAnswers => Set<SessionAnswer>();

    public DbSet<Badge> Badges => Set<Badge>();

    public DbSet<UserBadge> UserBadges => Set<UserBadge>();

    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<SessionQuestion> SessionQuestions => Set<SessionQuestion>();

    public DbSet<QuestionReview> QuestionReviews => Set<QuestionReview>();

    public DbSet<PlayerProgress> PlayerProgresses => Set<PlayerProgress>();

    public DbSet<RevisionAttempt> RevisionAttempts => Set<RevisionAttempt>();

    public DbSet<XpTransaction> XpTransactions => Set<XpTransaction>();

    public DbSet<SeedHistory> SeedHistory => Set<SeedHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.DisplayName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(user => user.ProfileImageUrl)
                .HasMaxLength(500);

            entity.Property(user => user.CreatedAt)
                .IsRequired();
        });

        // Category configuration

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(c => c.Description)
                .HasMaxLength(500);

            entity.Property(c => c.Icon)
                .IsRequired()
                .HasMaxLength(16);

            entity.HasIndex(c => c.Name)
                .IsUnique();
        });

        // Level configuration

        modelBuilder.Entity<Level>(entity =>
        {
            entity.HasKey(l => l.Id);

            entity.Property(l => l.Name)
                .IsRequired()
                .HasMaxLength(50);

            entity.HasIndex(l => l.LevelNumber)
                .IsUnique();
        });

        // Question configuration

        modelBuilder.Entity<Question>(entity =>
        {
            entity.HasKey(q => q.Id);

            entity.Property(q => q.Text)
                .IsRequired()
                .HasMaxLength(1000);

            entity.Property(q => q.Explanation)
                .HasMaxLength(2000);

            entity.Property(q => q.ImageUrl)
                .HasMaxLength(500);

            // Game selection filters on these columns.
            entity.HasIndex(q => new { q.CategoryId, q.LevelId, q.IsActive });
            entity.HasIndex(q => new { q.TopicId, q.LevelId });

            entity.HasOne(q => q.Category)
                .WithMany(c => c.Questions)
                .HasForeignKey(q => q.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.Level)
                .WithMany(l => l.Questions)
                .HasForeignKey(q => q.LevelId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.Topic)
                .WithMany(t => t.Questions)
                .HasForeignKey(q => q.TopicId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // AnswerOption configuration

        modelBuilder.Entity<AnswerOption>(entity =>
        {
            entity.HasKey(a => a.Id);

            entity.Property(a => a.Text)
                .IsRequired()
                .HasMaxLength(300);

            entity.HasOne(a => a.Question)
                .WithMany(q => q.Options)
                .HasForeignKey(a => a.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // GameSession configuration

        modelBuilder.Entity<GameSession>(entity =>
        {
            entity.HasKey(g => g.Id);

            entity.Property(g => g.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.HasOne(g => g.Level)
                .WithMany()
                .HasForeignKey(g => g.LevelId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(g => g.Category)
                .WithMany()
                .HasForeignKey(g => g.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(g => g.Topic)
                .WithMany()
                .HasForeignKey(g => g.TopicId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(g => new { g.PlayerId, g.StartedAt });
            entity.HasIndex(g => new { g.PlayerId, g.CompletedAt });
        });

        // SessionAnswer configuration

        modelBuilder.Entity<SessionAnswer>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.HasOne(s => s.GameSession)
                .WithMany(g => g.Answers)
                .HasForeignKey(s => s.GameSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.Question)
                .WithMany(q => q.SessionAnswers)
                .HasForeignKey(s => s.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.SelectedOption)
                .WithMany(a => a.SessionAnswers)
                .HasForeignKey(s => s.SelectedOptionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(s => new
            {
                s.GameSessionId,
                s.QuestionId
            }).IsUnique();
        });

        // Badge configuration

        modelBuilder.Entity<Badge>(entity =>
        {
            entity.HasKey(b => b.Id);

            entity.Property(b => b.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(b => b.Description)
                .HasMaxLength(500);

            entity.Property(b => b.Code)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(b => b.Icon)
                .HasMaxLength(16);

            entity.Property(b => b.Criteria)
                .HasConversion<int>();

            entity.HasOne(b => b.Category)
                .WithMany()
                .HasForeignKey(b => b.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(b => b.Name)
                .IsUnique();

            entity.HasIndex(b => b.Code)
                .IsUnique();
        });

        // UserBadge configuration

        modelBuilder.Entity<UserBadge>(entity =>
        {
            entity.HasKey(ub => ub.Id);

            entity.Property(ub => ub.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.HasOne(ub => ub.Badge)
                .WithMany(b => b.UserBadges)
                .HasForeignKey(ub => ub.BadgeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(ub => new
            {
                ub.PlayerId,
                ub.BadgeId
            }).IsUnique();
        });

        // Topic configuration

        modelBuilder.Entity<Topic>(entity =>
        {
            entity.HasKey(t => t.Id);

            entity.Property(t => t.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(t => t.Description)
                .HasMaxLength(500);

            entity.HasOne(t => t.Category)
                .WithMany(c => c.Topics)
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(t => new { t.CategoryId, t.Name }).IsUnique();
        });

        // SessionQuestion configuration

        modelBuilder.Entity<SessionQuestion>(entity =>
        {
            entity.HasKey(sq => sq.Id);

            entity.HasOne(sq => sq.GameSession)
                .WithMany(session => session.SelectedQuestions)
                .HasForeignKey(sq => sq.GameSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(sq => sq.Question)
                .WithMany()
                .HasForeignKey(sq => sq.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.Property(sq => sq.OptionOrder)
                .IsRequired()
                .HasMaxLength(200);

            entity.HasIndex(sq => new { sq.GameSessionId, sq.QuestionId }).IsUnique();

            entity.HasIndex(sq => new { sq.GameSessionId, sq.QuestionOrder }).IsUnique();
        });

        // QuestionReview configuration

        modelBuilder.Entity<QuestionReview>(entity =>
        {
            entity.HasKey(review => review.Id);

            entity.Property(review => review.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.HasOne(review => review.Question)
                .WithMany()
                .HasForeignKey(review => review.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(review => new { review.PlayerId, review.QuestionId }).IsUnique();

            entity.HasIndex(review => review.NextReviewDate);
        });

        modelBuilder.Entity<PlayerProgress>(entity =>
        {
            entity.HasKey(progress => progress.Id);

            entity.Property(progress => progress.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.HasIndex(progress => progress.PlayerId)
                .IsUnique();
        });

        modelBuilder.Entity<RevisionAttempt>(entity =>
        {
            entity.HasKey(attempt => attempt.Id);

            entity.Property(attempt => attempt.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.HasOne(attempt => attempt.Question)
                .WithMany()
                .HasForeignKey(attempt => attempt.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(attempt => new { attempt.PlayerId, attempt.AttemptedAt });
            entity.HasIndex(attempt => new { attempt.PlayerId, attempt.QuestionId });
        });

        modelBuilder.Entity<XpTransaction>(entity =>
        {
            entity.HasKey(transaction => transaction.Id);

            entity.Property(transaction => transaction.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(transaction => transaction.Reason)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(transaction => transaction.SourceKey)
                .IsRequired()
                .HasMaxLength(100);

            // One reward per source: makes awarding idempotent and prevents XP manipulation.
            entity.HasIndex(transaction => new { transaction.PlayerId, transaction.SourceKey })
                .IsUnique();

            entity.HasIndex(transaction => new { transaction.PlayerId, transaction.CreatedAt });
        });

        modelBuilder.Entity<SeedHistory>(entity =>
        {
            entity.HasKey(seed => seed.Id);

            entity.Property(seed => seed.Key)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(seed => seed.Key)
                .IsUnique();
        });
    }
}
