using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduQuest.Infrastructure.Data.Seed;

/// <summary>
/// Seeds the adventure layer on top of the existing categories and topics: world and zone
/// presentation, the skill tree, bosses and fox accessories.
/// Presentation fields are only filled while empty, and the skill tree, bosses and accessories are
/// seeded once (recorded in SeedHistory), so administrators' changes are never overwritten.
/// </summary>
public static class AdventureSeeder
{
    public const string SeedKey = "adventure-v1";

    private sealed record WorldDef(string Category, string WorldName, string Theme, string Color, int Order);

    private sealed record ZoneDef(string Category, string Topic, string ZoneName, string Landmark, int Order, int RequiredLevel = 1);

    private sealed record SkillDef(string Category, string Topic, int Level, string Name, string Description);

    private static readonly WorldDef[] Worlds =
    {
        new("Math", "Math Kingdom", "kingdom", "#7c5cff", 1),
        new("Science", "Science Galaxy", "galaxy", "#2f9bea", 2),
        new("Vocabulary", "Word Forest", "forest", "#1fae9b", 3),
        new("Memory", "Memory Island", "island", "#ff7a59", 4)
    };

    private static readonly ZoneDef[] Zones =
    {
        new("Math", "Addition", "Addition Village", "village", 1),
        new("Math", "Subtraction", "Subtraction Harbor", "harbor", 2),
        new("Math", "Multiplication", "Multiplication Castle", "castle", 3),
        new("Math", "Division", "Division Valley", "valley", 4),
        new("Math", "Fractions", "Fraction Cave", "cave", 5),
        new("Math", "Geometry", "Geometry Mountain", "mountain", 6),

        new("Science", "Human Body", "Human Body Lab", "lab", 1),
        new("Science", "Animals", "Animal Planet", "planet", 2),
        new("Science", "Plants", "Greenhouse Moon", "greenhouse", 3),
        new("Science", "Nature", "Nature Valley", "volcano", 4),
        new("Science", "Physics", "Physics Station", "station", 5),

        new("Vocabulary", "Definitions", "Definition Garden", "garden", 1),
        new("Vocabulary", "Synonyms", "Synonym River", "river", 2),
        new("Vocabulary", "Antonyms", "Antonym Falls", "falls", 3),
        new("Vocabulary", "Spelling", "Spelling Castle", "castle", 4),
        new("Vocabulary", "Word Associations", "Vocabulary Village", "tree", 5),

        new("Memory", "Number Sequences", "Sequence Bridge", "bridge", 1),
        new("Memory", "Patterns", "Pattern Temple", "temple", 2),
        new("Memory", "Visual Patterns", "Memory Garden", "garden", 3),
        new("Memory", "Logical Reasoning", "Logic Cave", "maze", 4, RequiredLevel: 2)
    };

    private static readonly SkillDef[] Skills =
    {
        new("Math", "Addition", 1, "First Sums", "Add small numbers up to 20."),
        new("Math", "Addition", 2, "Two-Digit Addition", "Add two-digit numbers and carry over the tens."),
        new("Math", "Addition", 3, "Addition Problems", "Solve word problems with three-digit sums."),
        new("Math", "Subtraction", 1, "Taking Away", "Subtract numbers up to 20."),
        new("Math", "Subtraction", 2, "Two-Digit Subtraction", "Subtract two-digit numbers, borrowing when needed."),
        new("Math", "Subtraction", 3, "Subtraction Problems", "Solve word problems with three-digit differences."),
        new("Math", "Multiplication", 1, "Times Tables Basics", "Multiply with the 1, 2, 5 and 10 times tables."),
        new("Math", "Multiplication", 2, "Times Tables Pro", "Know every times table up to 12 × 12."),
        new("Math", "Multiplication", 3, "Big Multiplications", "Multiply two two-digit numbers."),
        new("Math", "Division", 1, "Sharing Equally", "Divide by 2, 5 and 10."),
        new("Math", "Division", 2, "Division Facts", "Use the times tables to divide numbers up to 144."),
        new("Math", "Division", 3, "Long Division", "Divide three-digit numbers and find remainders."),
        new("Math", "Fractions", 1, "Parts of a Whole", "Recognise halves, quarters and simple fractions."),
        new("Math", "Fractions", 2, "Simplifying Fractions", "Simplify fractions and add fractions with the same denominator."),
        new("Math", "Fractions", 3, "Adding Fractions", "Add fractions with different denominators."),
        new("Math", "Geometry", 1, "Shapes & Sides", "Name 2D shapes and count their sides."),
        new("Math", "Geometry", 2, "Perimeter & Area", "Measure the perimeter and area of rectangles."),
        new("Math", "Geometry", 3, "Angles", "Find missing angles: a triangle's angles add up to 180°."),

        new("Science", "Human Body", 1, "Body Basics", "Know the main organs and the five senses."),
        new("Science", "Human Body", 2, "Bones & Organs", "Learn about the skeleton, the brain and the skin."),
        new("Science", "Human Body", 3, "Body Systems", "Understand blood cells, kidneys and breathing."),
        new("Science", "Animals", 1, "Animal Families", "Recognise mammals, insects and spiders."),
        new("Science", "Animals", 2, "Animal Groups", "Classify vertebrates, amphibians and reptiles."),
        new("Science", "Animals", 3, "Food Chains", "Understand diets, food chains and marsupials."),
        new("Science", "Plants", 1, "Plant Needs", "Know what plants need and what their parts do."),
        new("Science", "Plants", 2, "Photosynthesis", "Explain how plants make their own food."),
        new("Science", "Plants", 3, "Plant Cells", "Explore chlorophyll, chloroplasts and stomata."),
        new("Science", "Nature", 1, "Our Planet", "Weather, seasons and life on Earth."),
        new("Science", "Nature", 2, "Water Cycle", "Evaporation, the water cycle and the atmosphere."),
        new("Science", "Nature", 3, "Earth Science", "Continents, the air we breathe and the causes of the seasons."),
        new("Science", "Physics", 1, "Forces & Light", "Gravity, magnets and how we see."),
        new("Science", "Physics", 2, "Heat & Friction", "Boiling points, friction and electrical conductors."),
        new("Science", "Physics", 3, "Laws of Physics", "Units of force and the speed of light and sound."),

        new("Vocabulary", "Definitions", 1, "Everyday Words", "Know the meaning of common words."),
        new("Vocabulary", "Definitions", 2, "Explorer Words", "Understand richer words such as 'curious' or 'predict'."),
        new("Vocabulary", "Definitions", 3, "Scholar Words", "Master advanced words such as 'ephemeral'."),
        new("Vocabulary", "Synonyms", 1, "Same Meaning", "Find simple synonyms."),
        new("Vocabulary", "Synonyms", 2, "Synonym Seeker", "Find synonyms of descriptive words."),
        new("Vocabulary", "Synonyms", 3, "Synonym Sage", "Find synonyms of advanced words."),
        new("Vocabulary", "Antonyms", 1, "Opposites", "Find simple opposites."),
        new("Vocabulary", "Antonyms", 2, "Opposite Explorer", "Find opposites of descriptive words."),
        new("Vocabulary", "Antonyms", 3, "Opposite Master", "Find opposites of advanced words."),
        new("Vocabulary", "Spelling", 1, "Spelling Basics", "Spell everyday words correctly."),
        new("Vocabulary", "Spelling", 2, "Tricky Spellings", "Spell words with double letters and silent sounds."),
        new("Vocabulary", "Spelling", 3, "Spelling Champion", "Spell the most commonly misspelled words."),
        new("Vocabulary", "Word Associations", 1, "Word Links", "Complete simple word analogies."),
        new("Vocabulary", "Word Associations", 2, "Word Relations", "Link words by job, place and purpose."),
        new("Vocabulary", "Word Associations", 3, "Analogy Expert", "Solve advanced analogies."),

        new("Memory", "Number Sequences", 1, "Counting Steps", "Continue sequences that grow by the same step."),
        new("Memory", "Number Sequences", 2, "Growing Sequences", "Spot sequences that multiply or grow faster and faster."),
        new("Memory", "Number Sequences", 3, "Sequence Puzzles", "Crack sequences that combine two rules."),
        new("Memory", "Patterns", 1, "Letter Rhythms", "Continue repeating and skipping letter patterns."),
        new("Memory", "Patterns", 2, "Letter Leaps", "Follow letter patterns that move backwards or in pairs."),
        new("Memory", "Patterns", 3, "Code Patterns", "Decode patterns that mix letters and numbers."),
        new("Memory", "Visual Patterns", 1, "Picture Rhythms", "Remember and continue simple picture patterns."),
        new("Memory", "Visual Patterns", 2, "Picture Cycles", "Continue longer repeating picture cycles."),
        new("Memory", "Visual Patterns", 3, "Growing Pictures", "Predict how a picture pattern grows."),
        new("Memory", "Logical Reasoning", 1, "Logic Basics", "Compare, sort and spot the odd one out."),
        new("Memory", "Logical Reasoning", 2, "Logic Steps", "Reason in several steps about order and time."),
        new("Memory", "Logical Reasoning", 3, "Brain Teasers", "Solve tricky puzzles that need careful thinking.")
    };

    /// <summary>Cross-topic prerequisites ("Topic:level" requires "Topic:level"). Each topic's level n also requires level n-1.</summary>
    private static readonly (string Category, string Skill, string Requires)[] CrossPrerequisites =
    {
        ("Math", "Subtraction:1", "Addition:1"),
        ("Math", "Multiplication:1", "Addition:2"),
        ("Math", "Division:1", "Multiplication:1"),
        ("Math", "Fractions:1", "Division:1"),
        ("Math", "Geometry:2", "Multiplication:1"),
        ("Science", "Plants:1", "Animals:1"),
        ("Science", "Nature:1", "Plants:1"),
        ("Science", "Physics:1", "Human Body:1"),
        ("Vocabulary", "Synonyms:1", "Definitions:1"),
        ("Vocabulary", "Antonyms:1", "Synonyms:1"),
        ("Vocabulary", "Word Associations:1", "Antonyms:1"),
        ("Memory", "Visual Patterns:1", "Patterns:1"),
        ("Memory", "Logical Reasoning:1", "Number Sequences:1"),
        ("Memory", "Logical Reasoning:1", "Patterns:1")
    };

    private sealed record BossDef(string Name, string Category, string Art, string Description, string[] Skills, int MaxHealth, int Hits, int Hearts, int Xp, int Order);

    private static readonly BossDef[] BossDefs =
    {
        new("Number Dragon", "Math", "dragon",
            "A dragon who hoards numbers in Addition Village. Every correct sum chips away at its scales.",
            new[] { "Addition:1", "Subtraction:1" }, 120, 6, 3, 120, 1),
        new("Geometry Guardian", "Math", "golem",
            "A stone guardian made of triangles and squares that blocks the road to Geometry Mountain.",
            new[] { "Geometry:1", "Geometry:2" }, 100, 6, 3, 120, 2),
        new("Gravity Bot", "Science", "robot",
            "A runaway robot from the Physics Station who mixed up the laws of the body and of forces.",
            new[] { "Human Body:1", "Physics:1" }, 100, 6, 3, 120, 3),
        new("Word Monster", "Vocabulary", "monster",
            "A shaggy monster that eats the meanings of words. Feed it the right definitions and synonyms!",
            new[] { "Definitions:1", "Synonyms:1" }, 100, 6, 3, 120, 4),
        new("Memory Keeper", "Memory", "keeper",
            "An ancient owl who guards the secrets of Memory Island and only respects sharp pattern spotters.",
            new[] { "Number Sequences:1", "Patterns:1" }, 100, 6, 3, 120, 5)
    };

    public static async Task SeedAsync(EduQuestDbContext context, ILogger? logger = null)
    {
        await EnsureWorldPresentationAsync(context);

        if (await context.SeedHistory.AnyAsync(item => item.Key == SeedKey))
        {
            return;
        }

        var topics = await context.Topics.Include(topic => topic.Category).ToListAsync();
        var levels = await context.Levels.ToDictionaryAsync(level => level.LevelNumber);
        Topic? FindTopic(string category, string name) => topics.FirstOrDefault(topic =>
            string.Equals(topic.Category.Name, category, StringComparison.OrdinalIgnoreCase)
            && string.Equals(topic.Name, name, StringComparison.OrdinalIgnoreCase));

        // Skills
        var existingSkills = await context.Skills.ToListAsync();
        var skillsByKey = new Dictionary<string, Skill>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in Skills)
        {
            var topic = FindTopic(def.Category, def.Topic);
            if (topic is null || !levels.TryGetValue(def.Level, out var level))
            {
                continue;
            }

            var skill = existingSkills.FirstOrDefault(item => item.TopicId == topic.Id && item.LevelId == level.Id);
            if (skill is null)
            {
                skill = new Skill { Name = def.Name, Description = def.Description, Topic = topic, Level = level, MasteryThreshold = 80 };
                context.Skills.Add(skill);
            }

            skillsByKey[$"{def.Category}|{def.Topic}:{def.Level}"] = skill;
        }

        await context.SaveChangesAsync();

        // Prerequisites: the previous level of the same topic, plus the cross-topic links.
        var links = new HashSet<(int, int)>((await context.SkillPrerequisites.ToListAsync()).Select(link => (link.SkillId, link.PrerequisiteSkillId)));
        void Link(Skill skill, Skill prerequisite)
        {
            if (skill.Id != prerequisite.Id && links.Add((skill.Id, prerequisite.Id)))
            {
                context.SkillPrerequisites.Add(new SkillPrerequisite { SkillId = skill.Id, PrerequisiteSkillId = prerequisite.Id });
            }
        }

        foreach (var def in Skills.Where(def => def.Level > 1))
        {
            if (skillsByKey.TryGetValue($"{def.Category}|{def.Topic}:{def.Level}", out var skill)
                && skillsByKey.TryGetValue($"{def.Category}|{def.Topic}:{def.Level - 1}", out var previous))
            {
                Link(skill, previous);
            }
        }

        foreach (var (category, skillKey, requires) in CrossPrerequisites)
        {
            if (skillsByKey.TryGetValue($"{category}|{skillKey}", out var skill)
                && skillsByKey.TryGetValue($"{category}|{requires}", out var prerequisite))
            {
                Link(skill, prerequisite);
            }
        }

        await context.SaveChangesAsync();

        // Bosses
        var categories = await context.Categories.ToDictionaryAsync(category => category.Name, StringComparer.OrdinalIgnoreCase);
        var bossNames = (await context.Bosses.Select(boss => boss.Name).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bosses = new Dictionary<string, Boss>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in BossDefs)
        {
            if (bossNames.Contains(def.Name) || !categories.TryGetValue(def.Category, out var category))
            {
                continue;
            }

            var linked = def.Skills
                .Select(key => skillsByKey.GetValueOrDefault($"{def.Category}|{key}"))
                .OfType<Skill>()
                .ToList();
            if (linked.Count == 0)
            {
                continue;
            }

            var boss = new Boss
            {
                Name = def.Name,
                Description = def.Description,
                Illustration = def.Art,
                Category = category,
                MaxHealth = def.MaxHealth,
                HitsToDefeat = def.Hits,
                PlayerHearts = def.Hearts,
                RequiredMasteryPercent = 50,
                RequiredPlayerLevel = 1,
                XpReward = def.Xp,
                DisplayOrder = def.Order,
                IsActive = true
            };
            foreach (var skill in linked)
            {
                boss.Skills.Add(new BossSkill { Skill = skill });
            }

            context.Bosses.Add(boss);
            bosses[def.Name] = boss;
        }

        await context.SaveChangesAsync();

        // Fox accessories
        var accessoryCodes = (await context.CompanionAccessories.Select(item => item.Code).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var dragonId = bosses.TryGetValue("Number Dragon", out var dragon)
            ? dragon.Id
            : await context.Bosses.Where(boss => boss.Name == "Number Dragon").Select(boss => (int?)boss.Id).FirstOrDefaultAsync();

        var accessories = new List<CompanionAccessory>
        {
            new() { Code = "EXPLORER_HAT", Name = "Explorer Hat", Slot = AccessorySlot.Hat, Art = "explorer-hat", UnlockCriteria = AccessoryUnlock.PlayerLevel, Threshold = 2, DisplayOrder = 1, Description = "A trusty hat for every new adventurer. Reach level 2." },
            new() { Code = "RED_SCARF", Name = "Cosy Red Scarf", Slot = AccessorySlot.Scarf, Art = "red-scarf", UnlockCriteria = AccessoryUnlock.TotalStars, Threshold = 5, DisplayOrder = 2, Description = "Knitted from your first stars. Collect 5 stars." },
            new() { Code = "SPARKLES", Name = "Spark Trail", Slot = AccessorySlot.Effect, Art = "sparkles", UnlockCriteria = AccessoryUnlock.SkillsMastered, Threshold = 1, DisplayOrder = 3, Description = "Tiny sparks follow your fox. Master your first skill." },
            new() { Code = "ARCTIC_FUR", Name = "Arctic Coat", Slot = AccessorySlot.Fur, Art = "arctic-fur", UnlockCriteria = AccessoryUnlock.StreakDays, Threshold = 5, DisplayOrder = 4, Description = "A snowy coat for loyal learners. Learn 5 days in a row." },
            new() { Code = "WIZARD_HAT", Name = "Wizard Hat", Slot = AccessorySlot.Hat, Art = "wizard-hat", UnlockCriteria = AccessoryUnlock.SkillsMastered, Threshold = 5, DisplayOrder = 5, Description = "Full of clever spells. Master 5 skills." },
            new() { Code = "STAR_SCARF", Name = "Starry Scarf", Slot = AccessorySlot.Scarf, Art = "star-scarf", UnlockCriteria = AccessoryUnlock.TotalStars, Threshold = 25, DisplayOrder = 6, Description = "Woven from starlight. Collect 25 stars." },
            new() { Code = "GOLDEN_AURA", Name = "Golden Aura", Slot = AccessorySlot.Effect, Art = "golden-aura", UnlockCriteria = AccessoryUnlock.BossesDefeated, Threshold = 3, DisplayOrder = 8, Description = "The glow of a true champion. Defeat 3 bosses." },
            new() { Code = "MIDNIGHT_FUR", Name = "Midnight Coat", Slot = AccessorySlot.Fur, Art = "midnight-fur", UnlockCriteria = AccessoryUnlock.PlayerLevel, Threshold = 6, DisplayOrder = 9, Description = "A coat as deep as the night sky. Reach level 6." },
            new() { Code = "GUARDIAN_CROWN", Name = "Guardian Crown", Slot = AccessorySlot.Hat, Art = "crown", UnlockCriteria = AccessoryUnlock.CompanionStage, Threshold = (int)CompanionStage.LegendaryGuardian, DisplayOrder = 10, Description = "Only for a Legendary Guardian." }
        };
        if (dragonId is { } id)
        {
            accessories.Add(new CompanionAccessory { Code = "DRAGON_SCARF", Name = "Dragon-Scale Scarf", Slot = AccessorySlot.Scarf, Art = "dragon-scarf", UnlockCriteria = AccessoryUnlock.SpecificBoss, Threshold = 1, BossId = id, DisplayOrder = 7, Description = "Made from a scale the Number Dragon dropped. Defeat the Number Dragon." });
        }

        context.CompanionAccessories.AddRange(accessories.Where(item => !accessoryCodes.Contains(item.Code)));
        context.SeedHistory.Add(new SeedHistory { Key = SeedKey, AppliedAt = DateTime.UtcNow });
        await context.SaveChangesAsync();

        logger?.LogInformation("Adventure content seeded: {Skills} skills, {Bosses} bosses, {Accessories} accessories.",
            skillsByKey.Count, bosses.Count, accessories.Count);
    }

    /// <summary>Fills empty world and zone presentation fields. Runs on every start and never overwrites a value.</summary>
    private static async Task EnsureWorldPresentationAsync(EduQuestDbContext context)
    {
        var categories = await context.Categories.Include(category => category.Topics).ToListAsync();
        foreach (var category in categories)
        {
            var world = Worlds.FirstOrDefault(item => string.Equals(item.Category, category.Name, StringComparison.OrdinalIgnoreCase));
            if (world is not null && string.IsNullOrWhiteSpace(category.WorldName))
            {
                category.WorldName = world.WorldName;
                category.Theme = world.Theme;
                category.Color = world.Color;
                category.DisplayOrder = world.Order;
            }

            foreach (var topic in category.Topics)
            {
                var zone = Zones.FirstOrDefault(item =>
                    string.Equals(item.Category, category.Name, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(item.Topic, topic.Name, StringComparison.OrdinalIgnoreCase));
                if (zone is not null && string.IsNullOrWhiteSpace(topic.ZoneName))
                {
                    topic.ZoneName = zone.ZoneName;
                    topic.Landmark = zone.Landmark;
                    topic.DisplayOrder = zone.Order;
                    topic.RequiredPlayerLevel = zone.RequiredLevel;
                }
            }
        }

        await context.SaveChangesAsync();
    }
}
