using EduQuest.Application.Models;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Tests;

public class AdventureIntegrationTests
{
    private const string Alice = "player-alice";
    private const string Bob = "player-bob";

    private sealed record World(Category Category, Topic Addition, Topic Subtraction, Level[] Levels, Skill A1, Skill A2, Skill S1, Boss Dragon);

    /// <summary>
    /// Math world: Addition (open) and Subtraction (needs "First Sums"), 12 questions per topic and level.
    /// Skills: A1 = Addition L1, A2 = Addition L2 (needs A1), S1 = Subtraction L1 (needs A1). The dragon tests A1.
    /// </summary>
    private static World SeedWorld(TestDatabase db)
    {
        var levels = new[] { new Level { Name = "Easy", LevelNumber = 1 }, new Level { Name = "Medium", LevelNumber = 2 }, new Level { Name = "Hard", LevelNumber = 3 } };
        var category = new Category { Name = "Math", WorldName = "Math Kingdom", Icon = "🔢", Description = "Numbers" };
        var addition = new Topic { Name = "Addition", ZoneName = "Addition Village", Category = category, DisplayOrder = 1 };
        var subtraction = new Topic { Name = "Subtraction", ZoneName = "Subtraction Harbor", Category = category, DisplayOrder = 2 };
        db.Context.Levels.AddRange(levels);
        db.Context.AddRange(category, addition, subtraction);

        foreach (var topic in new[] { addition, subtraction })
        {
            foreach (var level in levels)
            {
                for (var i = 1; i <= 12; i++)
                {
                    db.Context.Questions.Add(new Question
                    {
                        Text = $"{topic.Name} {level.Name} #{i}",
                        Explanation = "Because.",
                        Category = category,
                        Topic = topic,
                        Level = level,
                        Options =
                        {
                            new AnswerOption { Text = "right", IsCorrect = true },
                            new AnswerOption { Text = "wrong 1" },
                            new AnswerOption { Text = "wrong 2" },
                            new AnswerOption { Text = "wrong 3" }
                        }
                    });
                }
            }
        }

        var a1 = new Skill { Name = "First Sums", Description = "d", Topic = addition, Level = levels[0] };
        var a2 = new Skill { Name = "Two-Digit Addition", Description = "d", Topic = addition, Level = levels[1] };
        var s1 = new Skill { Name = "Taking Away", Description = "d", Topic = subtraction, Level = levels[0] };
        db.Context.Skills.AddRange(a1, a2, s1);
        db.Context.SaveChanges();
        db.Context.SkillPrerequisites.AddRange(
            new SkillPrerequisite { SkillId = a2.Id, PrerequisiteSkillId = a1.Id },
            new SkillPrerequisite { SkillId = s1.Id, PrerequisiteSkillId = a1.Id });

        var dragon = new Boss { Name = "Number Dragon", Description = "d", Illustration = "dragon", Category = category, MaxHealth = 120, HitsToDefeat = 6, PlayerHearts = 3, RequiredMasteryPercent = 50, XpReward = 120 };
        dragon.Skills.Add(new BossSkill { Skill = a1 });
        db.Context.Bosses.Add(dragon);
        db.Context.SaveChanges();

        return new World(category, addition, subtraction, levels, a1, a2, s1, dragon);
    }

    private static async Task<RewardSummary> PlayMissionAsync(TestDatabase db, string player, World world, Topic? topic, Level level, bool allCorrect = true)
    {
        var game = db.Game();
        var start = await game.StartOrResumeAsync(player, world.Category.Id, level.Id, topic?.Id, forceNew: true);
        Assert.True(start.SessionId.HasValue, start.ErrorMessage);
        var state = await game.GetGameStateAsync(start.SessionId!.Value, player);
        foreach (var question in state!.Questions)
        {
            var option = allCorrect ? db.CorrectOptionId(question.QuestionId) : db.WrongOptionId(question.QuestionId);
            await game.SubmitAnswerAsync(start.SessionId.Value, question.QuestionId, option, player);
        }

        return await game.CompleteSessionAsync(start.SessionId.Value, player);
    }

    // ---------------------------------------------------------------- Missions, skills and zones

    [Fact]
    public async Task Locked_missions_cannot_be_started_until_their_prerequisite_is_mastered()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        var game = db.Game();

        var lockedZone = await game.StartOrResumeAsync(Alice, world.Category.Id, world.Levels[0].Id, world.Subtraction.Id);
        var lockedLevel = await game.StartOrResumeAsync(Alice, world.Category.Id, world.Levels[1].Id, world.Addition.Id);
        Assert.Null(lockedZone.SessionId);
        Assert.Contains("Subtraction Harbor is still locked", lockedZone.ErrorMessage);
        Assert.Contains("First Sums", lockedZone.ErrorMessage);
        Assert.Null(lockedLevel.SessionId);

        var rewards = await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);

        Assert.Contains("First Sums", rewards.MasteredSkills);
        Assert.Contains("Subtraction Harbor", rewards.UnlockedZones);
        Assert.NotNull((await game.StartOrResumeAsync(Alice, world.Category.Id, world.Levels[0].Id, world.Subtraction.Id)).SessionId);
        Assert.NotNull((await game.StartOrResumeAsync(Alice, world.Category.Id, world.Levels[1].Id, world.Addition.Id)).SessionId);

        // Bob's progress is separate: the zone is still locked for him.
        Assert.Null((await game.StartOrResumeAsync(Bob, world.Category.Id, world.Levels[0].Id, world.Subtraction.Id)).SessionId);
    }

    [Fact]
    public async Task Skill_mastery_rewards_are_granted_once_and_the_snapshot_reflects_progress()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);

        var before = await db.Progression().GetSnapshotAsync(Alice);
        Assert.Equal(Application.Rules.SkillStatus.NotStarted, before.Skill(world.A1.Id)!.Status);
        Assert.Equal(Application.Rules.SkillStatus.Locked, before.Skill(world.S1.Id)!.Status);
        Assert.Equal(Application.Rules.ZoneStatus.Locked, before.Zone(world.Subtraction.Id)!.Status);

        await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);
        await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);
        await db.Gamification().SyncProgressAsync(Alice);

        var after = await db.Progression().GetSnapshotAsync(Alice);
        Assert.Equal(Application.Rules.SkillStatus.Mastered, after.Skill(world.A1.Id)!.Status);
        Assert.Equal(3, after.Skill(world.A1.Id)!.Stars);
        Assert.Equal(Application.Rules.SkillStatus.NotStarted, after.Skill(world.S1.Id)!.Status);
        Assert.Equal(Application.Rules.ZoneStatus.Available, after.Zone(world.Subtraction.Id)!.Status);
        Assert.Equal(1, await db.Context.XpTransactions.CountAsync(x => x.PlayerId == Alice && x.SourceKey == $"skill:{world.A1.Id}"));
        Assert.Equal(1, await db.Context.PlayerRewards.CountAsync(r => r.PlayerId == Alice && r.Kind == RewardKind.SkillMastered));
    }

    [Fact]
    public async Task A_mixed_game_only_uses_questions_from_unlocked_zones()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        var game = db.Game();

        var start = await game.StartOrResumeAsync(Alice, world.Category.Id, world.Levels[0].Id, topicId: null);
        var state = await game.GetGameStateAsync(start.SessionId!.Value, Alice);

        Assert.All(state!.Questions, question => Assert.Equal("Addition", question.TopicName));

        // Level 2: the Addition skill needs "First Sums" and the Subtraction zone is locked.
        var locked = await game.StartOrResumeAsync(Alice, world.Category.Id, world.Levels[1].Id, topicId: null);
        Assert.Null(locked.SessionId);
    }

    [Fact]
    public async Task Skill_changes_show_the_mastery_before_and_after_a_game()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);

        await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);
        var sessionId = await db.Context.GameSessions.Where(s => s.PlayerId == Alice).Select(s => s.Id).SingleAsync();

        var changes = await db.Progression().GetSkillChangesAsync(Alice, sessionId);
        var change = Assert.Single(changes);
        Assert.Equal(0, change.MasteryBefore);
        Assert.Equal(100, change.Skill.MasteryPercent);
        Assert.Empty(await db.Progression().GetSkillChangesAsync(Bob, sessionId));
    }

    // ---------------------------------------------------------------- Fox hints

    [Fact]
    public async Task The_fox_hint_needs_a_mistake_removes_a_wrong_option_and_is_limited()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        var game = db.Game();
        var sessionId = (await game.StartOrResumeAsync(Alice, world.Category.Id, world.Levels[0].Id, world.Addition.Id)).SessionId!.Value;
        var questions = (await game.GetGameStateAsync(sessionId, Alice))!.Questions;

        await Assert.ThrowsAsync<InvalidOperationException>(() => game.UseHintAsync(sessionId, questions[0].QuestionId, Alice));

        await game.SubmitAnswerAsync(sessionId, questions[0].QuestionId, db.WrongOptionId(questions[0].QuestionId), Alice);
        var hinted = await game.UseHintAsync(sessionId, questions[1].QuestionId, Alice);

        Assert.True(hinted.HintUsed);
        Assert.Equal(3, hinted.Options.Count);
        Assert.Contains(hinted.Options, option => option.Id == db.CorrectOptionId(questions[1].QuestionId));
        var refreshed = (await db.Game(seed: 1).GetGameStateAsync(sessionId, Alice))!;
        Assert.Equal(hinted.Options.Select(o => o.Id), refreshed.Questions[1].Options.Select(o => o.Id));
        Assert.Equal(1, refreshed.HintsRemaining);

        var removed = db.Context.SessionQuestions.AsNoTracking().Single(s => s.GameSessionId == sessionId && s.QuestionId == questions[1].QuestionId).HintRemovedOptionId!.Value;
        await Assert.ThrowsAsync<ArgumentException>(() => game.SubmitAnswerAsync(sessionId, questions[1].QuestionId, removed, Alice));

        await game.UseHintAsync(sessionId, questions[2].QuestionId, Alice);
        await Assert.ThrowsAsync<InvalidOperationException>(() => game.UseHintAsync(sessionId, questions[3].QuestionId, Alice));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => game.UseHintAsync(sessionId, questions[4].QuestionId, Bob));
    }

    // ---------------------------------------------------------------- Boss battles

    [Fact]
    public async Task A_boss_is_locked_until_its_skills_are_trained_then_can_be_defeated_once()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        var bosses = db.Bosses();

        var locked = await bosses.StartOrResumeAsync(Alice, world.Dragon.Id);
        Assert.Null(locked.BattleId);
        Assert.Contains("First Sums", locked.ErrorMessage);

        await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);

        var start = await bosses.StartOrResumeAsync(Alice, world.Dragon.Id);
        Assert.NotNull(start.BattleId);
        Assert.True((await bosses.StartOrResumeAsync(Alice, world.Dragon.Id)).Resumed);

        var battleId = start.BattleId!.Value;
        var state = (await bosses.GetBattleAsync(battleId, Alice))!;
        Assert.Equal(8, state.Questions.Count);
        Assert.Equal(120, state.Fight.BossHealth);

        // No skipping ahead, and no access for other players.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            bosses.SubmitAnswerAsync(battleId, state.Questions[1].QuestionId, db.CorrectOptionId(state.Questions[1].QuestionId), Alice));
        Assert.Null(await bosses.GetBattleAsync(battleId, Bob));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            bosses.SubmitAnswerAsync(battleId, state.Questions[0].QuestionId, db.CorrectOptionId(state.Questions[0].QuestionId), Bob));

        BossAnswerResult? last = null;
        foreach (var question in state.Questions)
        {
            last = await bosses.SubmitAnswerAsync(battleId, question.QuestionId, db.CorrectOptionId(question.QuestionId), Alice);
            if (last.Fight.IsOver) break;
        }

        Assert.Equal(BossBattleOutcome.Victory, last!.Fight.Outcome);
        Assert.Equal("Number Dragon", last.Rewards!.DefeatedBoss);
        Assert.True(last.Rewards.XpGained >= 120);

        // The battle is over: no more answers, and a refresh replays the same final state.
        var unanswered = state.Questions.Last();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            bosses.SubmitAnswerAsync(battleId, unanswered.QuestionId, db.CorrectOptionId(unanswered.QuestionId), Alice));
        var replayed = (await db.Bosses().GetBattleAsync(battleId, Alice))!;
        Assert.Equal(BossBattleOutcome.Victory, replayed.Fight.Outcome);
        Assert.Equal(3, replayed.Stars);

        // A second victory is allowed but rewarded only once.
        var again = await bosses.StartOrResumeAsync(Alice, world.Dragon.Id);
        Assert.NotEqual(battleId, again.BattleId);
        var second = (await bosses.GetBattleAsync(again.BattleId!.Value, Alice))!;
        foreach (var question in second.Questions)
        {
            var result = await bosses.SubmitAnswerAsync(second.BattleId, question.QuestionId, db.CorrectOptionId(question.QuestionId), Alice);
            if (result.Fight.IsOver)
            {
                Assert.Null(result.Rewards!.DefeatedBoss);
                break;
            }
        }

        Assert.Equal(1, await db.Context.PlayerRewards.CountAsync(r => r.PlayerId == Alice && r.Kind == RewardKind.BossDefeated));
        Assert.Equal(1, await db.Context.XpTransactions.CountAsync(x => x.PlayerId == Alice && x.SourceKey == $"boss:{world.Dragon.Id}"));
        Assert.True((await db.Progression().GetSnapshotAsync(Alice)).Boss(world.Dragon.Id)!.Defeated);
    }

    [Fact]
    public async Task Losing_every_heart_ends_the_battle_without_a_reward()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);
        var bosses = db.Bosses();
        var battleId = (await bosses.StartOrResumeAsync(Alice, world.Dragon.Id)).BattleId!.Value;
        var questions = (await bosses.GetBattleAsync(battleId, Alice))!.Questions;

        BossAnswerResult? result = null;
        for (var i = 0; i < 3; i++)
        {
            result = await bosses.SubmitAnswerAsync(battleId, questions[i].QuestionId, db.WrongOptionId(questions[i].QuestionId), Alice);
        }

        Assert.Equal(BossBattleOutcome.Defeat, result!.Fight.Outcome);
        Assert.Equal(120, result.Fight.BossHealth);
        Assert.Null(result.Rewards!.DefeatedBoss);
        Assert.Equal(0, await db.Context.PlayerRewards.CountAsync(r => r.Kind == RewardKind.BossDefeated));
        var battle = await db.Context.BossBattles.AsNoTracking().SingleAsync();
        Assert.Equal(BossBattleOutcome.Defeat, battle.Outcome);
        Assert.Equal(0, battle.HeartsLeft);
    }

    [Fact]
    public async Task Boss_sessions_cannot_be_answered_or_completed_through_the_mission_engine()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);
        var battleId = (await db.Bosses().StartOrResumeAsync(Alice, world.Dragon.Id)).BattleId!.Value;
        var sessionId = (await db.Context.BossBattles.AsNoTracking().SingleAsync(b => b.Id == battleId)).GameSessionId;
        var question = await db.Context.SessionQuestions.Where(s => s.GameSessionId == sessionId).Select(s => s.QuestionId).FirstAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Game().SubmitAnswerAsync(sessionId, question, db.CorrectOptionId(question), Alice));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.Game().CompleteSessionAsync(sessionId, Alice));
        Assert.Null(await db.Game().GetGameStateAsync(sessionId, Alice));
    }

    // ---------------------------------------------------------------- Fox companion

    [Fact]
    public async Task The_fox_evolves_and_earns_accessories_from_real_progress()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        db.ProgressionSettings.BraveAdventurer = new Application.Settings.StageRequirement { MinXp = 10, MinMissions = 1, MinSkillsMastered = 1 };
        db.Context.CompanionAccessories.AddRange(
            new CompanionAccessory { Code = "SPARKLES", Name = "Spark Trail", Description = "d", Slot = AccessorySlot.Effect, Art = "sparkles", UnlockCriteria = AccessoryUnlock.SkillsMastered, Threshold = 1 },
            new CompanionAccessory { Code = "CROWN", Name = "Crown", Description = "d", Slot = AccessorySlot.Hat, Art = "crown", UnlockCriteria = AccessoryUnlock.BossesDefeated, Threshold = 5 });
        db.Context.SaveChanges();

        var companion = db.Companion();
        var start = await companion.GetCompanionAsync(Alice);
        Assert.Equal(CompanionStage.LittleExplorer, start.Stage);
        Assert.All(start.Accessories, item => Assert.False(item.Unlocked));

        var rewards = await PlayMissionAsync(db, Alice, world, world.Addition, world.Levels[0]);

        Assert.Equal(CompanionStage.BraveAdventurer, rewards.EvolvedTo);
        Assert.Contains(rewards.NewAccessories, item => item.Code == "SPARKLES" && item.Equipped);
        var fox = await companion.GetCompanionAsync(Alice);
        Assert.Equal(CompanionStage.BraveAdventurer, fox.Stage);
        Assert.Equal("sparkles", fox.EffectArt);

        var crown = fox.Accessories.Single(item => item.Code == "CROWN");
        await Assert.ThrowsAsync<InvalidOperationException>(() => companion.EquipAsync(Alice, crown.Id));
        await Assert.ThrowsAsync<ArgumentException>(() => companion.RenameAsync(Alice, "<script>"));
        await companion.RenameAsync(Alice, "Ember");
        Assert.Equal("Ember", (await companion.GetCompanionAsync(Alice)).Name);

        // Evolution is recorded once.
        await db.Gamification().SyncProgressAsync(Alice);
        Assert.Equal(1, await db.Context.PlayerRewards.CountAsync(r => r.Kind == RewardKind.CompanionEvolved));
    }

    // ---------------------------------------------------------------- Administration

    [Fact]
    public async Task Adventure_administration_requires_the_admin_role_and_keeps_the_tree_consistent()
    {
        using var db = new TestDatabase();
        var world = SeedWorld(db);
        var admin = db.AdventureAdmin();

        db.CurrentUser.SignInAs(Alice, Roles.Student);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.GetSkillsAsync(null));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => admin.DeleteBossAsync(world.Dragon.Id));

        db.CurrentUser.SignInAs("admin", Roles.Admin);
        var cycle = await admin.GetSkillAsync(world.A1.Id);
        cycle!.PrerequisiteIds = new List<int> { world.S1.Id };
        await Assert.ThrowsAsync<ArgumentException>(() => admin.SaveSkillAsync(cycle));

        var duplicate = new SkillEditModel { Name = "Copy", Description = "d", TopicId = world.Addition.Id, LevelId = world.Levels[0].Id };
        await Assert.ThrowsAsync<ArgumentException>(() => admin.SaveSkillAsync(duplicate));

        var blocked = await admin.DeleteSkillAsync(world.A1.Id);
        Assert.Equal(DeleteOutcome.Blocked, blocked.Outcome);

        var hard = new SkillEditModel { Name = "Big Sums", Description = "d", TopicId = world.Addition.Id, LevelId = world.Levels[2].Id, PrerequisiteIds = { world.A2.Id } };
        var id = await admin.SaveSkillAsync(hard);
        var listed = (await admin.GetSkillsAsync(world.Category.Id)).Single(skill => skill.Id == id);
        Assert.Equal(12, listed.QuestionCount);
        Assert.Equal(new[] { "Two-Digit Addition" }, listed.PrerequisiteNames);

        var bossModel = (await admin.GetBossAsync(world.Dragon.Id))!;
        bossModel.SkillIds = new List<int>();
        await Assert.ThrowsAsync<ArgumentException>(() => admin.SaveBossAsync(bossModel));
    }
}
