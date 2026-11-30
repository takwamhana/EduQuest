using System.Text.Json;
using EduQuest.Application.Models;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Seed;

/// <summary>JSON format shared by the seed files and the admin import page.</summary>
public sealed class QuestionBankFile
{
    public List<QuestionBankCategory> Categories { get; set; } = new();
}

public sealed class QuestionBankCategory
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public List<QuestionBankTopic> Topics { get; set; } = new();
}

public sealed class QuestionBankTopic
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<QuestionBankQuestion> Questions { get; set; } = new();
}

public sealed class QuestionBankQuestion
{
    /// <summary>Level number (1 = Easy, 2 = Medium, 3 = Hard by default).</summary>
    public int Level { get; set; }
    public string Text { get; set; } = string.Empty;
    public List<string> Options { get; set; } = new();
    public int CorrectIndex { get; set; }
    public string? Explanation { get; set; }
    public int? Points { get; set; }
    public string? ImageUrl { get; set; }
}

/// <summary>
/// Imports a question bank. Missing categories and topics are created; questions that already
/// exist (same category, level and text) are skipped, so importing the same file twice is safe.
/// </summary>
public static class QuestionBankImporter
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static async Task<QuestionBankFile> ParseAsync(Stream json)
    {
        return await JsonSerializer.DeserializeAsync<QuestionBankFile>(json, JsonOptions)
               ?? throw new JsonException("The file is empty.");
    }

    public static async Task<ImportReport> ImportAsync(EduQuestDbContext context, QuestionBankFile file)
    {
        var errors = new List<string>();
        int categoriesCreated = 0, topicsCreated = 0, imported = 0, skipped = 0;

        var levels = await context.Levels.ToDictionaryAsync(level => level.LevelNumber);
        var categories = await context.Categories.Include(category => category.Topics).ToListAsync();

        foreach (var inputCategory in file.Categories)
        {
            var categoryName = inputCategory.Name?.Trim() ?? string.Empty;
            if (categoryName.Length is 0 or > 100)
            {
                errors.Add("A category without a valid name (1–100 characters) was skipped.");
                continue;
            }

            var category = categories.FirstOrDefault(item => string.Equals(item.Name, categoryName, StringComparison.OrdinalIgnoreCase));
            if (category is null)
            {
                category = new Category
                {
                    Name = categoryName,
                    Description = Truncate(inputCategory.Description, 500),
                    Icon = string.IsNullOrWhiteSpace(inputCategory.Icon) ? "🎮" : Truncate(inputCategory.Icon, 16),
                    IsActive = true
                };
                context.Categories.Add(category);
                categories.Add(category);
                categoriesCreated++;
            }

            var existingTexts = category.Id == 0
                ? new HashSet<(int, string)>()
                : (await context.Questions.Where(question => question.CategoryId == category.Id)
                    .Select(question => new { question.LevelId, question.Text })
                    .ToListAsync())
                    .Select(row => (row.LevelId, row.Text.ToLowerInvariant()))
                    .ToHashSet();

            foreach (var inputTopic in inputCategory.Topics)
            {
                var topicName = inputTopic.Name?.Trim() ?? string.Empty;
                if (topicName.Length is 0 or > 100)
                {
                    errors.Add($"{categoryName}: a topic without a valid name was skipped.");
                    continue;
                }

                var topic = category.Topics.FirstOrDefault(item => string.Equals(item.Name, topicName, StringComparison.OrdinalIgnoreCase));
                if (topic is null)
                {
                    topic = new Topic
                    {
                        Name = topicName,
                        Description = Truncate(inputTopic.Description, 500),
                        Category = category,
                        IsActive = true
                    };
                    category.Topics.Add(topic);
                    topicsCreated++;
                }

                foreach (var input in inputTopic.Questions)
                {
                    var text = input.Text?.Trim() ?? string.Empty;
                    var problem = Validate(input, text, levels);
                    if (problem is not null)
                    {
                        errors.Add($"{categoryName} / {topicName}: {problem}");
                        skipped++;
                        continue;
                    }

                    var level = levels[input.Level];
                    if (!existingTexts.Add((level.Id, text.ToLowerInvariant())))
                    {
                        skipped++;
                        continue;
                    }

                    var question = new Question
                    {
                        Text = text,
                        Explanation = Truncate(input.Explanation, 2000),
                        ImageUrl = string.IsNullOrWhiteSpace(input.ImageUrl) ? null : Truncate(input.ImageUrl, 500),
                        Points = input.Points is > 0 and <= 100 ? input.Points.Value : Math.Max(1, level.LevelNumber) * 10,
                        Category = category,
                        Topic = topic,
                        LevelId = level.Id,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        Options = input.Options.Select((option, index) => new AnswerOption
                        {
                            Text = option.Trim(),
                            IsCorrect = index == input.CorrectIndex
                        }).ToList()
                    };

                    context.Questions.Add(question);
                    imported++;
                }
            }
        }

        await context.SaveChangesAsync();
        return new ImportReport(categoriesCreated, topicsCreated, imported, skipped, errors.Take(50).ToList());
    }

    private static string? Validate(QuestionBankQuestion input, string text, IReadOnlyDictionary<int, Level> levels)
    {
        if (text.Length is < 5 or > 1000) return $"question '{Short(text)}' must be 5–1000 characters.";
        if (!levels.ContainsKey(input.Level)) return $"question '{Short(text)}' uses unknown level number {input.Level}.";
        if (input.Options.Count is < 2 or > 6) return $"question '{Short(text)}' needs 2–6 options.";
        if (input.Options.Any(string.IsNullOrWhiteSpace) || input.Options.Any(option => option.Trim().Length > 300))
            return $"question '{Short(text)}' has an empty or too long option.";
        if (input.Options.Select(option => option.Trim().ToLowerInvariant()).Distinct().Count() != input.Options.Count)
            return $"question '{Short(text)}' has duplicate options.";
        if (input.CorrectIndex < 0 || input.CorrectIndex >= input.Options.Count)
            return $"question '{Short(text)}' has an invalid correctIndex.";
        return null;
    }

    private static string Truncate(string? value, int max)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }

    private static string Short(string text) => text.Length > 40 ? text[..40] + "…" : text;
}
