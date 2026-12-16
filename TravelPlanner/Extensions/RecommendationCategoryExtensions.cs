using TravelPlanner.Enums;

namespace TravelPlanner.Extensions;

public static class RecommendationCategoryExtensions
{
    public static string ToSearchText(this RecommendationCategory category)
    {
        return category switch
        {
            RecommendationCategory.Food => "restaurants",
            RecommendationCategory.Accommodation => "hotels",
            RecommendationCategory.Activities => "tourist attractions",
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown recommendation category.")
        };
    }
}