using System.Text;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Reports;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class PDFExportServiceTests
{
    [Fact]
    public void ExportToPdf_ReturnsAPdfDocument()
    {
        var day = new DateTime(2026, 12, 1);
        var summary = new TripSummary(
            150m,
            30m,
            10m,
            new List<CategoryBudgetResult>
            {
                new(Category.Food, 100m, 30m, BudgetStatus.Ok)
            },
            day);

        var bytes = new PDFExportService().ExportToPdf(summary);

        Assert.True(bytes.Length > 0);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void ExportToPdf_WithEmptySummary_StillReturnsAPdfDocument()
    {
        var summary = new TripSummary(
            0m,
            0m,
            0m,
            new List<CategoryBudgetResult>(),
            DateTime.Now);

        var bytes = new PDFExportService().ExportToPdf(summary);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void ExportToPdf_WithScheduleActivitiesExpensesAndBalances_StillReturnsAPdfDocument()
    {
        var day = new DateTime(2026, 12, 1);
        var summary = new TripSummary(
            150m,
            100m,
            50m,
            new List<CategoryBudgetResult>(),
            day,
            Schedule: new List<SummaryScheduledItem>
            {
                new(day.AddHours(10), day.AddHours(12), "Museum", "Activities", "Walking")
            },
            Activities: new List<SummaryActivity>
            {
                new("Museum", "Activities", TimeSpan.FromHours(2), 15m)
            },
            Expenses: new List<SummaryExpense> { new(day, "Food", "Alice", 100m) },
            Settlements: new List<SettlementResponse> { new("Bob", "Alice", 50m) });

        var bytes = new PDFExportService().ExportToPdf(summary);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }
}
