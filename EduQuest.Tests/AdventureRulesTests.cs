using EduQuest.Application.Rules;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;

namespace EduQuest.Tests;

public class AdventureRulesTests
{
    private static readonly ProgressionSettings Settings = new();
    private static readonly DateTime T0 = new(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);

    private static IEnumerable<SkillAttempt> Attempts(params bool[] results) =>
        results.Select((correct, index) => new SkillAttempt(index + 1, correct, T0.AddMinutes(index)));

    // ---------------------------------------------------------------- Skill mastery

    [Fact]
    public void One_correct_answer_never_masters_a_skill()
    {
        var mastery = SkillMasteryRules.Compute(Attempts(true), questionsInSkill: 12, Settings);

        Assert.Equal(13, mastery.Percent); // 100 % accuracy × 1/8 coverage
        Assert.False(SkillMasteryRules.ReachesMastery(mastery, 80));
    }

    [Fact]
    public void Eight_different_questions_answered_correctly_master_a_skill()
    {
        var mastery = SkillMasteryRules.Compute(Attempts(true, true, true, true, true, true, true, true), 12, Settings);

        Assert.Equal(100, mastery.Percent);
        Assert.True(SkillMasteryRules.ReachesMastery(mastery, 80));
    }

    [Fact]
    public void Repeating_the_same_question_does_not_count_as_coverage()
    {
        var same = Enumerable.Range(0, 10).Select(i => new SkillAttempt(1, true, T0.AddMinutes(i)));
        var mastery = SkillMasteryRules.Compute(same, 12, Settings);

        Assert.Equal(1, mastery.DistinctQuestions);
        Assert.Equal(13, mastery.Percent);
    }

    [Fact]
    public void Recent_answers_weigh_more_than_old_ones()
    {
        var improving = SkillMasteryRules.Compute(Attempts(false, false, false, false, true, true, true, true, true, true, true, true), 12, Settings);
        var declining = SkillMasteryRules.Compute(Attempts(true, true, true, true, true, true, true, true, false, false, false, false), 12, Settings);

        Assert.Equal(improving.Attempts, declining.Attempts);
        Assert.Equal(improving.CorrectAttempts, declining.CorrectAttempts);
        Assert.True(improving.Percent > declining.Percent);
    }

    [Fact]
    public void A_small_skill_needs_only_as_many_questions_as_it_has()
    {
        var mastery = SkillMasteryRules.Compute(Attempts(true, true, true, true, true), questionsInSkill: 5, Settings);

        Assert.Equal(5, mastery.RequiredQuestions);
        Assert.Equal(100, mastery.Percent);
    }

    [Theory]
    [InlineData(false, false, 0, SkillStatus.Locked)]
    [InlineData(true, false, 0, SkillStatus.NotStarted)]
    [InlineData(true, false, 30, SkillStatus.Learning)]
    [InlineData(true, false, 60, SkillStatus.Practicing)]
    [InlineData(true, true, 60, SkillStatus.Mastered)]
    public void Skill_status_follows_unlocking_and_mastery(bool unlocked, bool mastered, int percent, SkillStatus expected)
    {
        var mastery = percent == 0 && !mastered ? MasteryResult.Empty : new MasteryResult(percent, 10, 6, 8, 8, 0.6);

        Assert.Equal(expected, SkillMasteryRules.Status(unlocked, mastered, mastery, Settings));
    }

    // ---------------------------------------------------------------- Zones and stars

    [Fact]
    public void Zone_status_is_derived_from_its_skills()
    {
        Assert.Equal(ZoneStatus.Locked, ZoneRules.Status(new[] { SkillStatus.NotStarted }, playerLevelReached: false, hasAttempts: false));
        Assert.Equal(ZoneStatus.Locked, ZoneRules.Status(new[] { SkillStatus.Locked, SkillStatus.Locked }, true, false));
        Assert.Equal(ZoneStatus.Available, ZoneRules.Status(new[] { SkillStatus.NotStarted, SkillStatus.Locked }, true, false));
        Assert.Equal(ZoneStatus.InProgress, ZoneRules.Status(new[] { SkillStatus.Learning, SkillStatus.Locked }, true, true));
        Assert.Equal(ZoneStatus.Completed, ZoneRules.Status(new[] { SkillStatus.Mastered, SkillStatus.Practicing }, true, true));
        Assert.Equal(ZoneStatus.Mastered, ZoneRules.Status(new[] { SkillStatus.Mastered, SkillStatus.Mastered }, true, true));
    }

    [Theory]
    [InlineData(100, 3)]
    [InlineData(90, 3)]
    [InlineData(89, 2)]
    [InlineData(70, 2)]
    [InlineData(50, 1)]
    [InlineData(49, 0)]
    public void Stars_use_the_learning_thresholds(int percent, int stars)
    {
        Assert.Equal(stars, StarRules.ForPercent(percent, new LearningSettings()));
    }

    // ---------------------------------------------------------------- Boss battles

    [Fact]
    public void Damage_grows_with_the_combo()
    {
        var baseDamage = BossRules.BaseDamage(maxHealth: 120, hitsToDefeat: 6);

        Assert.Equal(20, baseDamage);
        Assert.Equal(20, BossRules.Damage(baseDamage, 1));
        Assert.Equal(25, BossRules.Damage(baseDamage, 2));
        Assert.Equal(30, BossRules.Damage(baseDamage, 3));
        Assert.Equal(30, BossRules.Damage(baseDamage, 7));
    }

    [Fact]
    public void A_perfect_battle_defeats_the_boss_with_three_stars_and_ignores_later_answers()
    {
        var answers = Enumerable.Range(1, 8).Select(id => (id, true));
        var fight = BossRules.Replay(maxHealth: 120, hitsToDefeat: 6, hearts: 3, questionCount: 8, answers);

        Assert.Equal(BossBattleOutcome.Victory, fight.Outcome);
        Assert.Equal(0, fight.BossHealth);
        Assert.Equal(5, fight.Turns.Count); // 20 + 25 + 30 + 30 + 30 >= 120: answers after the victory are ignored
        Assert.Equal(3, BossRules.Stars(fight));
    }

    [Fact]
    public void A_mistake_costs_a_heart_resets_the_combo_and_lowers_the_stars()
    {
        var answers = new[] { (1, true), (2, true), (3, false), (4, true), (5, true), (6, true), (7, true) };
        var fight = BossRules.Replay(120, 6, 3, 8, answers);

        Assert.Equal(0, fight.Turns[2].Damage);
        Assert.Equal(2, fight.Turns[2].HeartsAfter);
        Assert.Equal(20, fight.Turns[3].Damage); // combo restarted
        Assert.Equal(BossBattleOutcome.Victory, fight.Outcome);
        Assert.Equal(2, BossRules.Stars(fight));
    }

    [Fact]
    public void Losing_every_heart_or_running_out_of_questions_is_a_defeat()
    {
        var hearts = BossRules.Replay(120, 6, 3, 8, new[] { (1, false), (2, true), (3, false), (4, false) });
        Assert.Equal(BossBattleOutcome.Defeat, hearts.Outcome);
        Assert.Equal(0, hearts.HeartsLeft);
        Assert.Equal(0, BossRules.Stars(hearts));

        var exhausted = BossRules.Replay(1000, 6, 3, questionCount: 3, new[] { (1, true), (2, true), (3, true) });
        Assert.Equal(BossBattleOutcome.Defeat, exhausted.Outcome);
    }

    [Fact]
    public void A_battle_always_has_enough_questions_to_win_without_combos()
    {
        var needed = BossRules.QuestionsNeeded(hitsToDefeat: 6, hearts: 3);
        // Worst winnable case: two mistakes, each breaking the combo before the last hit.
        var answers = new[] { (1, false), (2, true), (3, false), (4, true), (5, true), (6, true), (7, true), (8, true) };
        var fight = BossRules.Replay(600, 6, 3, needed, answers);

        Assert.Equal(8, needed);
        Assert.Equal(BossBattleOutcome.Victory, fight.Outcome);
    }

    // ---------------------------------------------------------------- Fox companion

    private static ProgressMetrics Metrics(int xp = 0, int missions = 0, int mastered = 0, int bosses = 0, int stars = 0, int level = 1, int streak = 0, CompanionStage stage = CompanionStage.LittleExplorer) =>
        new(xp, level, missions, mastered, bosses, stars, streak, new HashSet<int>(), stage);

    [Fact]
    public void The_fox_evolves_only_when_every_requirement_of_a_stage_is_met()
    {
        Assert.Equal(CompanionStage.LittleExplorer, CompanionRules.StageFor(Metrics(xp: 5000, missions: 50, mastered: 1), Settings));
        Assert.Equal(CompanionStage.BraveAdventurer, CompanionRules.StageFor(Metrics(xp: 250, missions: 5, mastered: 2), Settings));
        Assert.Equal(CompanionStage.BraveAdventurer, CompanionRules.StageFor(Metrics(xp: 5000, missions: 50, mastered: 20, bosses: 1), Settings));
        Assert.Equal(CompanionStage.LegendaryGuardian, CompanionRules.StageFor(Metrics(xp: 1200, missions: 20, mastered: 8, bosses: 2), Settings));
    }

    [Fact]
    public void Accessories_unlock_from_real_achievements()
    {
        var hat = new CompanionAccessory { UnlockCriteria = AccessoryUnlock.PlayerLevel, Threshold = 2 };
        var dragonScarf = new CompanionAccessory { UnlockCriteria = AccessoryUnlock.SpecificBoss, BossId = 5, Threshold = 1 };

        Assert.False(CompanionRules.IsAccessoryEarned(hat, Metrics(level: 1)));
        Assert.True(CompanionRules.IsAccessoryEarned(hat, Metrics(level: 2)));
        Assert.False(CompanionRules.IsAccessoryEarned(dragonScarf, Metrics(bosses: 3)));
        Assert.True(CompanionRules.IsAccessoryEarned(dragonScarf, Metrics() with { DefeatedBossIds = new HashSet<int> { 5 } }));
    }

    [Fact]
    public void The_guide_suggests_finishing_a_skill_then_the_boss_then_weak_and_new_skills()
    {
        static Application.Models.SkillView Skill(int id, SkillStatus status, int percent, int attempts) => new()
        {
            Id = id, Name = $"Skill {id}", CategoryId = 1, TopicId = id, LevelId = 1, Status = status, QuestionsAvailable = 12, MasteryThreshold = 80,
            Mastery = attempts == 0 ? MasteryResult.Empty : new MasteryResult(percent, attempts, attempts / 2, attempts, 8, percent / 100.0)
        };

        var snapshot = new Application.Models.AdventureSnapshot
        {
            Worlds = new[]
            {
                new Application.Models.WorldView
                {
                    CategoryId = 1,
                    Zones = new[]
                    {
                        new Application.Models.ZoneView { TopicId = 1, Skills = new[] { Skill(1, SkillStatus.Learning, 20, 6) } },
                        new Application.Models.ZoneView { TopicId = 2, Skills = new[] { Skill(2, SkillStatus.Practicing, 65, 10) } },
                        new Application.Models.ZoneView { TopicId = 3, Skills = new[] { Skill(3, SkillStatus.NotStarted, 0, 0) } },
                        new Application.Models.ZoneView { TopicId = 4, Skills = new[] { Skill(4, SkillStatus.Locked, 0, 0) } }
                    },
                    Bosses = new[] { new Application.Models.BossView { Id = 9, Name = "Dragon", Unlocked = true } }
                }
            }
        };

        var suggestions = AdventureGuide.Suggest(snapshot, 5);

        Assert.Equal(new[] { SuggestionKind.FinishSkill, SuggestionKind.Boss, SuggestionKind.TrainWeakSkill, SuggestionKind.NewSkill }, suggestions.Select(s => s.Kind));
        Assert.Equal(2, suggestions[0].Skill!.Id);
        Assert.Equal(1, suggestions[2].Skill!.Id);
        Assert.DoesNotContain(suggestions, s => s.Skill?.Id == 4); // locked skills are never suggested
    }

    [Fact]
    public void Fox_messages_vary_and_fill_in_the_context()
    {
        var context = new FoxContext("Lina", "Pip", Skill: "First Sums", Boss: "Number Dragon");
        var greetings = Enumerable.Range(0, 5).Select(seed => FoxMessages.Say(FoxMoment.Greeting, context, seed)).Distinct().ToList();

        Assert.True(greetings.Count > 1);
        Assert.All(greetings, line => Assert.DoesNotContain("{", line));
        Assert.Contains("Number Dragon", FoxMessages.Say(FoxMoment.BossVictory, context, 1));
        Assert.Contains("First Sums", FoxMessages.Say(FoxMoment.Review, context, 2));
    }
}
