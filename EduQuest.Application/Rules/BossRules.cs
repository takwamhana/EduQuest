using EduQuest.Domain.Entities;

namespace EduQuest.Application.Rules;

public sealed record BossTurn(int QuestionId, bool IsCorrect, int Damage, bool Critical, int BossHealthAfter, int HeartsAfter);

public sealed record BossFightState(
    int MaxHealth,
    int BossHealth,
    int MaxHearts,
    int HeartsLeft,
    int Combo,
    BossBattleOutcome Outcome,
    IReadOnlyList<BossTurn> Turns)
{
    public bool IsOver => Outcome != BossBattleOutcome.InProgress;
}

/// <summary>
/// Boss battle rules. The fight is never stored as client state: the server replays the persisted
/// answers, in question order, through these rules after every validation.
/// <list type="bullet">
/// <item>Base damage = ⌈max health ÷ hits to defeat⌉.</item>
/// <item>Combo: the 2nd correct answer in a row deals +25 %, the 3rd and following +50 % (critical hit).</item>
/// <item>A wrong answer deals no damage, costs one heart and resets the combo.</item>
/// <item>Victory when the boss reaches 0 health; defeat when the hearts run out or the questions run out.</item>
/// <item>Stars on victory: 3 without losing a heart, 2 after losing one, 1 otherwise.</item>
/// </list>
/// </summary>
public static class BossRules
{
    /// <summary>Questions drawn for a battle: enough to land every hit and lose every heart but one.</summary>
    public static int QuestionsNeeded(int hitsToDefeat, int hearts) => Math.Max(1, hitsToDefeat) + Math.Max(1, hearts) - 1;

    public static int BaseDamage(int maxHealth, int hitsToDefeat) =>
        (int)Math.Ceiling(Math.Max(1, maxHealth) / (double)Math.Max(1, hitsToDefeat));

    /// <param name="combo">Correct answers in a row, including this one.</param>
    public static int Damage(int baseDamage, int combo) => combo switch
    {
        <= 1 => baseDamage,
        2 => (int)Math.Round(baseDamage * 1.25, MidpointRounding.AwayFromZero),
        _ => (int)Math.Round(baseDamage * 1.5, MidpointRounding.AwayFromZero)
    };

    public static BossFightState Replay(int maxHealth, int hitsToDefeat, int hearts, int questionCount, IEnumerable<(int QuestionId, bool IsCorrect)> answersInOrder)
    {
        maxHealth = Math.Max(1, maxHealth);
        hearts = Math.Max(1, hearts);
        var baseDamage = BaseDamage(maxHealth, hitsToDefeat);
        int health = maxHealth, heartsLeft = hearts, combo = 0, answered = 0;
        var turns = new List<BossTurn>();
        var outcome = BossBattleOutcome.InProgress;

        foreach (var (questionId, isCorrect) in answersInOrder)
        {
            if (outcome != BossBattleOutcome.InProgress)
            {
                break; // Answers after the end of the fight are ignored.
            }

            answered++;
            if (isCorrect)
            {
                combo++;
                var damage = Damage(baseDamage, combo);
                health = Math.Max(0, health - damage);
                turns.Add(new BossTurn(questionId, true, damage, combo >= 3, health, heartsLeft));
            }
            else
            {
                combo = 0;
                heartsLeft--;
                turns.Add(new BossTurn(questionId, false, 0, false, health, heartsLeft));
            }

            if (health == 0)
            {
                outcome = BossBattleOutcome.Victory;
            }
            else if (heartsLeft == 0 || answered >= questionCount)
            {
                outcome = BossBattleOutcome.Defeat;
            }
        }

        return new BossFightState(maxHealth, health, hearts, heartsLeft, combo, outcome, turns);
    }

    public static int Stars(BossFightState state)
    {
        if (state.Outcome != BossBattleOutcome.Victory)
        {
            return 0;
        }

        var lost = state.MaxHearts - state.HeartsLeft;
        return lost == 0 ? 3 : lost == 1 ? 2 : 1;
    }
}
