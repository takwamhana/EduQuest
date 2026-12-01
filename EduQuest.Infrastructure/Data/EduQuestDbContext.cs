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

    public DbSet<Skill> Skills => Set<Skill>();

    public DbSet<SkillPrerequisite> SkillPrerequisites => Set<SkillPrerequisite>();

    public DbSet<Boss> Bosses => Set<Boss>();

    public DbSet<BossSkill> BossSkills => Set<BossSkill>();

    public DbSet<BossBattle> BossBattles => Set<BossBattle>();

    public DbSet<PlayerCompanion> PlayerCompanions => Set<PlayerCompanion>();

    public DbSet<CompanionAccessory> CompanionAccessories => Set<CompanionAccessory>();

    public DbSet<PlayerReward> PlayerRewards => Set<PlayerReward>();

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

            entity.Property(c => c.WorldName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(c => c.Theme)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(c => c.Color)
                .IsRequired()
                .HasMaxLength(9);

            entity.Ignore(c => c.DisplayWorldName);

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

            entity.Property(g => g.Mode)
                .HasConversion<int>();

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

            entity.Property(t => t.ZoneName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(t => t.Landmark)
                .IsRequired()
                .HasMaxLength(20);

            entity.Ignore(t => t.DisplayZoneName);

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

        ConfigureAdventure(modelBuilder);
    }

    private static void ConfigureAdventure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Skill>(entity =>
        {
            entity.HasKey(skill => skill.Id);

            entity.Property(skill => skill.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(skill => skill.Description)
                .IsRequired()
                .HasMaxLength(500);

            // A topic's questions at a level train exactly one skill.
            entity.HasIndex(skill => new { skill.TopicId, skill.LevelId })
                .IsUnique();

            entity.HasOne(skill => skill.Topic)
                .WithMany(topic => topic.Skills)
                .HasForeignKey(skill => skill.TopicId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(skill => skill.Level)
                .WithMany()
                .HasForeignKey(skill => skill.LevelId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SkillPrerequisite>(entity =>
        {
            entity.HasKey(link => new { link.SkillId, link.PrerequisiteSkillId });

            entity.HasOne(link => link.Skill)
                .WithMany(skill => skill.Prerequisites)
                .HasForeignKey(link => link.SkillId)
                .OnDelete(DeleteBehavior.Cascade);

            // A skill that others depend on cannot be deleted until the dependency is removed.
            entity.HasOne(link => link.PrerequisiteSkill)
                .WithMany(skill => skill.RequiredBy)
                .HasForeignKey(link => link.PrerequisiteSkillId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Boss>(entity =>
        {
            entity.HasKey(boss => boss.Id);

            entity.Property(boss => boss.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(boss => boss.Description)
                .IsRequired()
                .HasMaxLength(500);

            entity.Property(boss => boss.Illustration)
                .IsRequired()
                .HasMaxLength(20);

            entity.HasIndex(boss => boss.Name)
                .IsUnique();

            entity.HasOne(boss => boss.Category)
                .WithMany()
                .HasForeignKey(boss => boss.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BossSkill>(entity =>
        {
            entity.HasKey(link => new { link.BossId, link.SkillId });

            entity.HasOne(link => link.Boss)
                .WithMany(boss => boss.Skills)
                .HasForeignKey(link => link.BossId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(link => link.Skill)
                .WithMany()
                .HasForeignKey(link => link.SkillId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BossBattle>(entity =>
        {
            entity.HasKey(battle => battle.Id);

            entity.Property(battle => battle.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(battle => battle.Outcome)
                .HasConversion<int>();

            entity.HasOne(battle => battle.Boss)
                .WithMany()
                .HasForeignKey(battle => battle.BossId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(battle => battle.GameSession)
                .WithOne()
                .HasForeignKey<BossBattle>(battle => battle.GameSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(battle => battle.GameSessionId)
                .IsUnique();

            entity.HasIndex(battle => new { battle.PlayerId, battle.BossId, battle.Outcome });
        });

        modelBuilder.Entity<CompanionAccessory>(entity =>
        {
            entity.HasKey(item => item.Id);

            entity.Property(item => item.Code)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(item => item.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(item => item.Description)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(item => item.Art)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(item => item.Slot)
                .HasConversion<int>();

            entity.Property(item => item.UnlockCriteria)
                .HasConversion<int>();

            entity.HasIndex(item => item.Code)
                .IsUnique();

            entity.HasOne(item => item.Boss)
                .WithMany()
                .HasForeignKey(item => item.BossId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PlayerCompanion>(entity =>
        {
            entity.HasKey(companion => companion.Id);

            entity.Property(companion => companion.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(companion => companion.Name)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(companion => companion.Stage)
                .HasConversion<int>();

            entity.HasIndex(companion => companion.PlayerId)
                .IsUnique();

            entity.HasOne(companion => companion.Hat).WithMany().HasForeignKey(companion => companion.HatId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(companion => companion.Scarf).WithMany().HasForeignKey(companion => companion.ScarfId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(companion => companion.Effect).WithMany().HasForeignKey(companion => companion.EffectId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(companion => companion.Fur).WithMany().HasForeignKey(companion => companion.FurId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PlayerReward>(entity =>
        {
            entity.HasKey(reward => reward.Id);

            entity.Property(reward => reward.PlayerId)
                .IsRequired()
                .HasMaxLength(450);

            entity.Property(reward => reward.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(reward => reward.Kind)
                .HasConversion<int>();

            entity.HasIndex(reward => new { reward.PlayerId, reward.Kind, reward.ReferenceId })
                .IsUnique();

            entity.HasIndex(reward => new { reward.PlayerId, reward.CreatedAt });
        });
    }
}
