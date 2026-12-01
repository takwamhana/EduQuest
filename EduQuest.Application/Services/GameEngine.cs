using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Services;

/// <summary>
/// The quiz mechanics shared by missions (<see cref="GameService"/>) and boss battles: persisted
/// selection with shuffled options, answer recording with double-submission protection, feedback
/// and server-side scoring.
/// </summary>
public static class GameEngine
{
    /// <summary>Builds the persisted selection: question order as given, options shuffled once.</summary>
    public static List<SessionQuestion> BuildSelection(IReadOnlyList<int> selectedIds, IReadOnlyDictionary<int, Question> questions, Random random) =>
        selectedIds
            .Where(questions.ContainsKey)
            .Select((id, index) => new SessionQuestion
            {
                QuestionId = id,
                QuestionOrder = index,
                OptionOrder = QuestionSelector.SerializeOrder(
                    QuestionSelector.Shuffle(questions[id].Options.Select(option => option.Id), random))
            })
            .ToList();

    /// <summary>
    /// Validates and stores an answer. Returns the stored answer and whether it was new; an answer
    /// that already exists (double click, second tab, replay) is returned unchanged.
    /// </summary>
    public static async Task<(SessionAnswer Answer, bool IsNew)> RecordAnswerAsync(
        IGameRepository repository,
        IRevisionService revision,
        GameSession session,
        SessionQuestion selection,
        int selectedOptionId,
        string playerId)
    {
        var question = selection.Question;
        var existing = session.Answers.FirstOrDefault(answer => answer.QuestionId == question.Id);
        if (existing is not null)
        {
            return (existing, false);
        }

        var option = question.Options.FirstOrDefault(item => item.Id == selectedOptionId && item.Id != selection.HintRemovedOptionId)
            ?? throw new ArgumentException("Invalid answer option.");

        var answer = new SessionAnswer
        {
            GameSessionId = session.Id,
            QuestionId = question.Id,
            SelectedOptionId = option.Id,
            IsCorrect = option.IsCorrect,
            AnsweredAt = DateTime.UtcNow
        };

        if (!await repository.TryAddAnswerAsync(answer))
        {
            var stored = (await repository.GetSessionAsync(session.Id))?.Answers.FirstOrDefault(item => item.QuestionId == question.Id);
            return stored is null
                ? throw new InvalidOperationException("The answer could not be saved. Please try again.")
                : (stored, false);
        }

        await revision.RecordGameAttemptAsync(playerId, question.Id, answer.IsCorrect);
        return (answer, true);
    }

    public static void ApplyScore(GameSession session, IReadOnlyList<SessionQuestion> selections, IReadOnlyCollection<SessionAnswer> answers)
    {
        var points = selections.ToDictionary(selection => selection.QuestionId, selection => selection.Question.Points);
        var correct = answers.Where(answer => answer.IsCorrect).ToList();
        session.CorrectAnswers = correct.Count;
        session.Score = correct.Sum(answer => points.TryGetValue(answer.QuestionId, out var value) ? value : 0);
    }

    /// <summary>The question as the student sees it: persisted option order, no correct flag, hinted option removed.</summary>
    public static GameQuestionView ToView(SessionQuestion selection)
    {
        var question = selection.Question;
        var order = QuestionSelector.ParseOrder(selection.OptionOrder);
        var byId = question.Options.ToDictionary(option => option.Id);

        // Persisted order first; options added after the session started (or legacy sessions) follow by id.
        var ordered = order.Where(byId.ContainsKey).Select(id => byId[id])
            .Concat(question.Options.Where(option => !order.Contains(option.Id)).OrderBy(option => option.Id))
            .Where(option => option.Id != selection.HintRemovedOptionId)
            .Select(option => new GameOptionView(option.Id, option.Text))
            .ToList();

        return new GameQuestionView(question.Id, question.Text, question.ImageUrl, question.Points, question.Topic?.Name, ordered,
            selection.HintRemovedOptionId.HasValue);
    }

    public static AnswerFeedback BuildFeedback(Question question, SessionAnswer answer)
    {
        var correct = question.Options.FirstOrDefault(option => option.IsCorrect);
        return new AnswerFeedback(
            question.Id,
            answer.SelectedOptionId,
            answer.IsCorrect,
            correct?.Id ?? 0,
            correct?.Text ?? string.Empty,
            question.Explanation,
            answer.IsCorrect ? question.Points : 0);
    }
}
