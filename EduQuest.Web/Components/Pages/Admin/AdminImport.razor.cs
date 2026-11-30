namespace EduQuest.Web.Components.Pages.Admin;

public partial class AdminImport
{
    private const string Sample = """
        {
          "categories": [
            {
              "name": "Science",
              "description": "Explore the world around us.",
              "icon": "🔬",
              "topics": [
                {
                  "name": "Plants",
                  "description": "How plants grow.",
                  "questions": [
                    {
                      "level": 1,
                      "text": "What do plants need from the Sun?",
                      "options": ["Light", "Rain", "Soil", "Wind"],
                      "correctIndex": 0,
                      "explanation": "Plants use sunlight as energy to make food.",
                      "points": 10
                    }
                  ]
                }
              ]
            }
          ]
        }
        """;
}
