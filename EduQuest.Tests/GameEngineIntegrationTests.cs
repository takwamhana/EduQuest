using System.ComponentModel.DataAnnotations;
using EduQuest.Application.Models;
using EduQuest.Domain.Constants;
using EduQuest.Infrastructure.Data.Seed;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Tests;

public class GameEngineIntegrationTests
{
    private const string Alice = "player-alice";
    private const string Bob = "player-bob";

    [Fact]
    public async Task Starting_a_game_persists_a_selection_and_a_refresh_returns_the_same_questions_and_option_order()
    {
        using var db = new TestDatabase();
        var content = db.Seed(questionsPerLevel: 25);
        var game = db.Game();

        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        Assert.NotNull(start.SessionId);
        Assert.False(start.Resumed);

        var first = await game.GetGameStateAsync(start.SessionId!.Value, Alice);
        var refresh = await db.Game(seed: 999).GetGameStateAsync(start.SessionId.Value, Alice);

        Assert.NotNull(first);
        Assert.Equal(10, first!.Questions.Count);
        Assert.Equal(10, first.Questions.Select(q => q.QuestionId).Distinct().Count());
        Assert.Equal(first.Questions.Select(q => q.QuestionId), refresh!.Questions.Select(q => q.QuestionId));
        Assert.Equal(
            first.Questions.SelectMany(q => q.Options.Select(o => o.Id)),
            refresh.Questions.SelectMany(q => q.Options.Select(o => o.Id)));
    }

    [Fact]
    public async Task Starting_again_resumes_the_unfinished_session_instead_of_creating_a_new_selection()
    {
        using var db = new TestDatabase();
        var content = db.Seed(25);
        var game = db.Game();

        var first = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var second = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);

        Assert.Equal(first.SessionId, second.SessionId);
        Assert.True(second.Resumed);
        Assert.Equal(1, await db.Context.GameSessions.CountAsync());
    }

    [Fact]
    public async Task A_new_game_avoids_the_questions_of_the_previous_game_when_enough_alternatives_exist()
    {
        using var db = new TestDatabase();
        var content = db.Seed(25);
        var game = db.Game();

        var first = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var second = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null, forceNew: true);

        Assert.NotEqual(first.SessionId, second.SessionId);
        var firstIds = (await game.GetGameStateAsync(first.SessionId!.Value, Alice))!.Questions.Select(q => q.QuestionId);
        var secondIds = (await game.GetGameStateAsync(second.SessionId!.Value, Alice))!.Questions.Select(q => q.QuestionId);
        Assert.Empty(firstIds.Intersect(secondIds));
    }

    [Fact]
    public async Task A_small_bank_allows_controlled_repetition_and_an_empty_bank_returns_a_message()
    {
        using var db = new TestDatabase();
        var content = db.Seed(3);
        var game = db.Game();

        var small = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        Assert.Equal(3, (await game.GetGameStateAsync(small.SessionId!.Value, Alice))!.Questions.Count);

        var again = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null, forceNew: true);
        Assert.Equal(3, (await game.GetGameStateAsync(again.SessionId!.Value, Alice))!.Questions.Count);

        await db.Context.Questions.Where(q => q.LevelId == content.Levels[1].Id).ExecuteUpdateAsync(s => s.SetProperty(q => q.IsActive, false));
        var empty = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[1].Id, null);
        Assert.Null(empty.SessionId);
        Assert.False(string.IsNullOrWhiteSpace(empty.ErrorMessage));
    }

    [Fact]
    public async Task Inactive_questions_are_never_selected()
    {
        using var db = new TestDatabase();
        var content = db.Seed(12);
        var inactive = await db.Context.Questions.Where(q => q.LevelId == content.Levels[0].Id).Take(6).Select(q => q.Id).ToListAsync();
        await db.Context.Questions.Where(q => inactive.Contains(q.Id)).ExecuteUpdateAsync(s => s.SetProperty(q => q.IsActive, false));

        var game = db.Game();
        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var state = await game.GetGameStateAsync(start.SessionId!.Value, Alice);

        Assert.Equal(6, state!.Questions.Count);
        Assert.Empty(state.Questions.Select(q => q.QuestionId).Intersect(inactive));
    }

    [Fact]
    public async Task Another_student_cannot_read_or_answer_a_session()
    {
        using var db = new TestDatabase();
        var content = db.Seed(12);
        var game = db.Game();
        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var question = (await game.GetGameStateAsync(start.SessionId!.Value, Alice))!.Questions[0];

        Assert.Null(await game.GetGameStateAsync(start.SessionId.Value, Bob));
        Assert.Null(await game.GetResultAsync(start.SessionId.Value, Bob));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            game.SubmitAnswerAsync(start.SessionId.Value, question.QuestionId, question.Options[0].Id, Bob));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => game.CompleteSessionAsync(start.SessionId.Value, Bob));
    }

    [Fact]
    public async Task A_wrong_answer_returns_the_correct_answer_and_explanation_and_is_scheduled_for_revision()
    {
        using var db = new TestDatabase();
        var content = db.Seed(12);
        var game = db.Game();
        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var question = (await game.GetGameStateAsync(start.SessionId!.Value, Alice))!.Questions[0];

        var feedback = await game.SubmitAnswerAsync(start.SessionId.Value, question.QuestionId, db.WrongOptionId(question.QuestionId), Alice);

        Assert.False(feedback.IsCorrect);
        Assert.Equal(db.CorrectOptionId(question.QuestionId), feedback.CorrectOptionId);
        Assert.False(string.IsNullOrWhiteSpace(feedback.Explanation));
        Assert.Equal(0, feedback.PointsEarned);

        var review = await db.Context.QuestionReviews.SingleAsync();
        Assert.Equal(Alice, review.PlayerId);
        Assert.Equal(question.QuestionId, review.QuestionId);
        Assert.True(review.NextReviewDate > DateTime.UtcNow.AddHours(23));
    }

    [Fact]
    public async Task Submitting_the_same_question_twice_keeps_the_first_answer()
    {
        using var db = new TestDatabase();
        var content = db.Seed(12);
        var game = db.Game();
        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var question = (await game.GetGameStateAsync(start.SessionId!.Value, Alice))!.Questions[0];

        var first = await game.SubmitAnswerAsync(start.SessionId.Value, question.QuestionId, db.WrongOptionId(question.QuestionId), Alice);
        var second = await game.SubmitAnswerAsync(start.SessionId.Value, question.QuestionId, db.CorrectOptionId(question.QuestionId), Alice);

        Assert.False(first.IsCorrect);
        Assert.False(second.IsCorrect);
        Assert.Equal(1, await db.Context.SessionAnswers.CountAsync());
    }

    [Fact]
    public async Task Questions_outside_the_session_and_foreign_options_are_rejected()
    {
        using var db = new TestDatabase();
        var content = db.Seed(25);
        var game = db.Game();
        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var state = (await game.GetGameStateAsync(start.SessionId!.Value, Alice))!;
        var selected = state.Questions.Select(q => q.QuestionId).ToHashSet();
        var outsider = await db.Context.Questions.Where(q => !selected.Contains(q.Id)).Select(q => q.Id).FirstAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            game.SubmitAnswerAsync(start.SessionId.Value, outsider, db.CorrectOptionId(outsider), Alice));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            game.SubmitAnswerAsync(start.SessionId.Value, state.Questions[0].QuestionId, db.CorrectOptionId(outsider), Alice));
    }

    [Fact]
    public async Task Completion_requires_every_answer_computes_the_score_server_side_and_rewards_only_once()
    {
        using var db = new TestDatabase();
        var content = db.Seed(12);
        var game = db.Game();
        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[1].Id, null);
        var sessionId = start.SessionId!.Value;
        var questions = (await game.GetGameStateAsync(sessionId, Alice))!.Questions;

        await Assert.ThrowsAsync<InvalidOperationException>(() => game.CompleteSessionAsync(sessionId, Alice));

        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            var option = i < 7 ? db.CorrectOptionId(q.QuestionId) : db.WrongOptionId(q.QuestionId);
            await game.SubmitAnswerAsync(sessionId, q.QuestionId, option, Alice);
        }

        var rewards = await game.CompleteSessionAsync(sessionId, Alice);
        var again = await game.CompleteSessionAsync(sessionId, Alice);

        var session = await db.Context.GameSessions.AsNoTracking().SingleAsync(s => s.Id == sessionId);
        Assert.NotNull(session.CompletedAt);
        Assert.Equal(7, session.CorrectAnswers);
        Assert.Equal(10, session.TotalQuestions);
        Assert.Equal(7 * 20, session.Score); // Medium questions are worth 20 points.

        // 10 for completion + 7 correct × 2 XP × level 2, plus the First Game badge reward.
        Assert.Equal(10 + 7 * 2 * 2 + 10, rewards.XpGained);
        Assert.Contains(rewards.NewBadges, badge => badge.Code == "FIRST_GAME");
        Assert.Equal(0, again.XpGained);

        var progress = await db.Context.PlayerProgresses.AsNoTracking().SingleAsync(p => p.PlayerId == Alice);
        Assert.Equal(await db.Context.XpTransactions.Where(t => t.PlayerId == Alice).SumAsync(t => t.Amount), progress.XpPoints);
        Assert.Equal(1, progress.DailyStreak);

        var result = await game.GetResultAsync(sessionId, Alice);
        Assert.Equal(70, result!.SuccessPercent);
        Assert.Equal(3, result.Answers.Count(a => !a.IsCorrect));
        Assert.All(result.Answers, a => Assert.False(string.IsNullOrWhiteSpace(a.Explanation)));
    }

    [Fact]
    public async Task Replaying_the_same_questions_within_a_day_does_not_earn_answer_xp_again()
    {
        using var db = new TestDatabase();
        var content = db.Seed(3);
        var game = db.Game();

        async Task<int> PlayPerfectGame(bool forceNew)
        {
            var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null, forceNew);
            foreach (var q in (await game.GetGameStateAsync(start.SessionId!.Value, Alice))!.Questions)
            {
                await game.SubmitAnswerAsync(start.SessionId.Value, q.QuestionId, db.CorrectOptionId(q.QuestionId), Alice);
            }
            await game.CompleteSessionAsync(start.SessionId.Value, Alice);
            return await db.Gamification().GetXpForSessionAsync(Alice, start.SessionId.Value);
        }

        var first = await PlayPerfectGame(false);
        var second = await PlayPerfectGame(true);

        Assert.Equal(10 + 3 * 2 + 15, first);  // completion + answers + perfect bonus
        Assert.Equal(10 + 15, second);         // answers already rewarded today
    }

    [Fact]
    public async Task Revision_answers_update_the_schedule_and_are_restricted_to_the_owner()
    {
        using var db = new TestDatabase();
        var content = db.Seed(12);
        var game = db.Game();
        var start = await game.StartOrResumeAsync(Alice, content.Category.Id, content.Levels[0].Id, null);
        var q = (await game.GetGameStateAsync(start.SessionId!.Value, Alice))!.Questions[0];
        await game.SubmitAnswerAsync(start.SessionId.Value, q.QuestionId, db.WrongOptionId(q.QuestionId), Alice);

        var review = await db.Context.QuestionReviews.SingleAsync();
        review.NextReviewDate = DateTime.UtcNow.AddMinutes(-1); // make it due
        await db.Context.SaveChangesAsync();

        var revision = db.Revision();
        Assert.Equal(1, await revision.CountDueAsync(Alice));
        Assert.Null(await revision.GetPracticeQuestionAsync(Bob, review.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => revision.SubmitRevisionAnswerAsync(Bob, review.Id, db.CorrectOptionId(q.QuestionId)));

        var practice = await revision.GetNextDueQuestionAsync(Alice);
        Assert.Equal(review.Id, practice!.ReviewId);

        var result = await revision.SubmitRevisionAnswerAsync(Alice, review.Id, db.CorrectOptionId(q.QuestionId));
        Assert.True(result.Feedback.IsCorrect);
        Assert.Equal(5, result.XpEarned);
        Assert.Equal(0, await revision.CountDueAsync(Alice));

        var room = await revision.GetRevisionRoomAsync(Alice);
        var item = Assert.Single(room.Items);
        Assert.Equal(3, item.IntervalDays);
        Assert.Equal(2, item.Attempts.Count); // the game mistake and the revision answer
    }
}

public class ContentAdministrationTests
{
    [Fact]
    public async Task Content_services_refuse_non_administrators()
    {
        using var db = new TestDatabase();
        var content = db.Seed(2);
        db.CurrentUser.SignInAs("student-1", Roles.Student);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.Questions().SearchAsync(new QuestionFilter()));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.Questions().DeleteOrDeactivateAsync(1));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => db.Categories().AddCategoryAsync(new() { Name = "Hack" }));
        Assert.Equal(1, await db.Context.Categories.CountAsync());
        _ = content;
    }

    [Fact]
    public async Task Question_validation_rejects_bad_answer_keys_and_duplicates()
    {
        using var db = new TestDatabase();
        var content = db.Seed(1);
        db.CurrentUser.SignInAs("admin-1", Roles.Admin);
        var service = db.Questions();

        QuestionEditModel Model(params string[] options) => new()
        {
            Text = "Which number is even?",
            CategoryId = content.Category.Id,
            TopicId = content.Topic.Id,
            LevelId = content.Levels[0].Id,
            Points = 10,
            Explanation = "Even numbers divide by 2.",
            Options = options.Select(text => new OptionEditModel { Text = text }).ToList(),
            CorrectOptionIndex = 0
        };

        await Assert.ThrowsAsync<ValidationException>(() => service.SaveAsync(Model("4")));
        await Assert.ThrowsAsync<ValidationException>(() => service.SaveAsync(Model("4", "4", "7")));
        var badIndex = Model("4", "7");
        badIndex.CorrectOptionIndex = 5;
        await Assert.ThrowsAsync<ValidationException>(() => service.SaveAsync(badIndex));

        var id = await service.SaveAsync(Model("4", "7", "9"));
        Assert.True(id > 0);
        Assert.Single(await db.Context.AnswerOptions.Where(o => o.QuestionId == id && o.IsCorrect).ToListAsync());
        await Assert.ThrowsAsync<ValidationException>(() => service.SaveAsync(Model("4", "7", "9")));
    }

    [Fact]
    public async Task Questions_with_game_history_are_deactivated_instead_of_deleted()
    {
        using var db = new TestDatabase();
        var content = db.Seed(2);
        db.CurrentUser.SignInAs("admin-1", Roles.Admin);
        await db.Game().StartOrResumeAsync("player", content.Category.Id, content.Levels[0].Id, null);
        var played = await db.Context.SessionQuestions.Select(sq => sq.QuestionId).FirstAsync();
        var unplayed = await db.Context.Questions.Where(q => q.LevelId == content.Levels[2].Id).Select(q => q.Id).FirstAsync();

        var deactivated = await db.Questions().DeleteOrDeactivateAsync(played);
        var deleted = await db.Questions().DeleteOrDeactivateAsync(unplayed);

        Assert.Equal(DeleteOutcome.Deactivated, deactivated.Outcome);
        Assert.False((await db.Context.Questions.AsNoTracking().SingleAsync(q => q.Id == played)).IsActive);
        Assert.Equal(DeleteOutcome.Deleted, deleted.Outcome);
        Assert.False(await db.Context.Questions.AnyAsync(q => q.Id == unplayed));
    }

    [Fact]
    public async Task The_embedded_question_bank_imports_cleanly_and_a_second_import_adds_nothing()
    {
        using var db = new TestDatabase();
        db.Context.Levels.AddRange(
            new Domain.Entities.Level { Name = "Easy", LevelNumber = 1 },
            new Domain.Entities.Level { Name = "Medium", LevelNumber = 2 },
            new Domain.Entities.Level { Name = "Hard", LevelNumber = 3 });
        await db.Context.SaveChangesAsync();

        await EduQuestSeeder.SeedAsync(db.Context);
        var questions = await db.Context.Questions.CountAsync();
        var badQuestions = await db.Context.Questions.CountAsync(q => q.Options.Count(o => o.IsCorrect) != 1 || q.Options.Count < 2 || q.Explanation == "");

        Assert.True(questions >= 600, $"Expected at least 600 seeded questions, found {questions}.");
        Assert.Equal(0, badQuestions);
        Assert.Equal(4, await db.Context.Categories.CountAsync());
        Assert.True(await db.Context.Topics.CountAsync() >= 18);
        Assert.True(await db.Context.Badges.CountAsync() >= 9);

        // Re-running the seeder (application restart) must not duplicate content.
        await EduQuestSeeder.SeedAsync(db.Context);
        Assert.Equal(questions, await db.Context.Questions.CountAsync());

        // Re-importing the same file through the importer skips every question.
        var assembly = typeof(EduQuestSeeder).Assembly;
        var resource = assembly.GetManifestResourceNames().First(name => name.EndsWith("math.json", StringComparison.Ordinal));
        await using var stream = assembly.GetManifestResourceStream(resource)!;
        var report = await QuestionBankImporter.ImportAsync(db.Context, await QuestionBankImporter.ParseAsync(stream));
        Assert.Equal(0, report.QuestionsImported);
        Assert.True(report.QuestionsSkipped > 0);
    }
}
